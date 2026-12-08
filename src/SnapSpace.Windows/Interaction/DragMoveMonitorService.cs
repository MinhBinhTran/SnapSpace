using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Interaction;

public sealed record MonitorPlacementContext(
    LayoutDefinition Layout,
    GapSettings Gaps,
    bool EnableAnimations = true,
    int AnimationDurationMs = 150);

public sealed record DragOverlayUpdate(
    long SequenceId,
    bool ShowOverlay,
    MonitorInfo? Monitor,
    ComputedLayout? Layout,
    int? HoveredZoneIndex);

public interface IDragInputProvider
{
    bool TryGetCursorPos(out int x, out int y);
    bool IsKeyDown(int virtualKey);
}

public sealed class Win32DragInputProvider : IDragInputProvider
{
    public bool TryGetCursorPos(out int x, out int y)
    {
        if (NativeMethods.GetCursorPos(out POINT pt))
        {
            x = pt.X;
            y = pt.Y;
            return true;
        }

        x = 0;
        y = 0;
        return false;
    }

    public bool IsKeyDown(int virtualKey) => (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
}

public sealed class DragMoveMonitorService : IDisposable
{
    private readonly IWindowPlatform platform;
    private readonly WindowDiscoveryService discoveryService;
    private readonly WindowPlacementService placementService;
    private readonly IDragInputProvider inputProvider;
    private readonly DragSessionStateMachine stateMachine = new();
    private readonly Func<MonitorInfo, MonitorPlacementContext> contextProvider;
    private readonly Action<DragOverlayUpdate> overlayCallback;
    private readonly object stateLock = new();

    private NativeMethods.WinEventDelegate? winEventDelegate;
    private IntPtr moveSizeStartHook;
    private IntPtr moveSizeEndHook;
    private IntPtr destroyHook;
    private Timer? dragPollTimer;
    private long generation;
    private long sequenceCounter;
    private bool isStarted;
    private bool disposed;
    private (bool ShowOverlay, string? MonitorId, string? LayoutId, int? HoveredZoneIndex)? lastEmittedOverlay;
    private IReadOnlyList<MonitorInfo>? cachedSessionMonitors;
    private readonly Dictionary<(string MonitorId, string LayoutId, int OuterGap, int InnerGap), ComputedLayout> cachedSessionLayouts = new();

    public DragMoveMonitorService(
        IWindowPlatform platform,
        WindowDiscoveryService discoveryService,
        WindowPlacementService placementService,
        Func<(LayoutDefinition Layout, GapSettings Gaps)> settingsProvider,
        Action<DragOverlayUpdate> overlayCallback,
        IDragInputProvider? inputProvider = null)
        : this(
            platform,
            discoveryService,
            placementService,
            _ =>
            {
                (LayoutDefinition layout, GapSettings gaps) = (settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider)))();
                return new MonitorPlacementContext(layout, gaps);
            },
            overlayCallback,
            inputProvider)
    {
    }

    public DragMoveMonitorService(
        IWindowPlatform platform,
        WindowDiscoveryService discoveryService,
        WindowPlacementService placementService,
        Func<MonitorInfo, MonitorPlacementContext> contextProvider,
        Action<DragOverlayUpdate> overlayCallback,
        IDragInputProvider? inputProvider = null)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
        this.placementService = placementService ?? throw new ArgumentNullException(nameof(placementService));
        this.contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
        this.overlayCallback = overlayCallback ?? throw new ArgumentNullException(nameof(overlayCallback));
        this.inputProvider = inputProvider ?? new Win32DragInputProvider();
    }

    public bool IsRunning
    {
        get
        {
            lock (stateLock)
                return isStarted && !disposed;
        }
    }

    public bool Start()
    {
        lock (stateLock)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (isStarted)
                return true;

            winEventDelegate = OnWinEvent;
            uint flags = NativeConstants.WinEventOutOfContext | NativeConstants.WinEventSkipOwnProcess;

            moveSizeStartHook = NativeMethods.SetWinEventHook(
                NativeConstants.EventSystemMoveSizeStart,
                NativeConstants.EventSystemMoveSizeStart,
                IntPtr.Zero,
                winEventDelegate,
                0,
                0,
                flags);

            moveSizeEndHook = NativeMethods.SetWinEventHook(
                NativeConstants.EventSystemMoveSizeEnd,
                NativeConstants.EventSystemMoveSizeEnd,
                IntPtr.Zero,
                winEventDelegate,
                0,
                0,
                flags);

            destroyHook = NativeMethods.SetWinEventHook(
                NativeConstants.EventObjectDestroy,
                NativeConstants.EventObjectDestroy,
                IntPtr.Zero,
                winEventDelegate,
                0,
                0,
                flags);

            if (moveSizeStartHook == IntPtr.Zero || moveSizeEndHook == IntPtr.Zero)
            {
                StopInternal();
                return false;
            }

            isStarted = true;
            return true;
        }
    }

    public void Stop()
    {
        DragOverlayUpdate hideUpdate;
        lock (stateLock)
        {
            hideUpdate = StopInternal();
        }

        overlayCallback(hideUpdate);
    }

    public void NotifyDisplayTopologyChanged()
    {
        DragOverlayUpdate? hideUpdate = null;
        lock (stateLock)
        {
            if (disposed)
                return;

            if (stateMachine.IsActive)
            {
                generation++;
                stateMachine.OnTopologyChanged();
                StopDragTimerLocked();
                cachedSessionMonitors = null;
                cachedSessionLayouts.Clear();
                lastEmittedOverlay = null;
                hideUpdate = CreateHideUpdateLocked();
            }
            else
            {
                cachedSessionMonitors = null;
                cachedSessionLayouts.Clear();
            }
        }

        if (hideUpdate is not null)
            overlayCallback(hideUpdate);
    }

    public void InvalidateLayoutCache()
    {
        lock (stateLock)
            cachedSessionLayouts.Clear();
    }

    public void Dispose()
    {
        DragOverlayUpdate? hideUpdate = null;
        lock (stateLock)
        {
            if (disposed)
                return;

            hideUpdate = StopInternal();
            disposed = true;
        }

        if (hideUpdate is not null)
            overlayCallback(hideUpdate);
    }

    internal void HandleMoveSizeStart(long handle)
    {
        RawWindowRecord? raw = platform.InspectWindow(handle);
        if (raw is null || !raw.IsValidHandle)
            return;

        WindowCandidate candidate = discoveryService.Evaluate(raw);
        if (!candidate.IsEligible)
            return;

        MonitorInfo? startMonitor = platform.GetMonitorForWindow(handle);
        long activeGen;
        lock (stateLock)
        {
            if (disposed)
                return;

            generation++;
            activeGen = generation;
            cachedSessionMonitors = null;
            cachedSessionLayouts.Clear();
            lastEmittedOverlay = null;
            stateMachine.Start(candidate.Identity, raw.NativeBounds, startMonitor?.Dpi);
            StartDragTimerLocked(activeGen);
        }

        RunTick(activeGen);
    }

    internal void HandleMoveSizeEnd(long handle)
    {
        DragEndResult endResult;
        DragOverlayUpdate hideUpdate;
        WindowIdentity activeWindow;

        lock (stateLock)
        {
            if (disposed || !stateMachine.IsActive || stateMachine.ActiveWindow.Handle != handle)
                return;

            activeWindow = stateMachine.ActiveWindow;
            generation++;
            StopDragTimerLocked();
            lastEmittedOverlay = null;

            (int cursorX, int cursorY, PhysicalRect currentNative, bool shiftDown, bool escDown, MonitorInfo? cursorMonitor, ComputedLayout? monitorLayout, DpiScale? windowDpi) =
                SampleCurrentDragState(activeWindow.Handle);

            endResult = stateMachine.EndWithFinalSample(
                cursorX,
                cursorY,
                currentNative,
                shiftDown,
                escDown,
                cursorMonitor,
                monitorLayout,
                windowDpi);

            cachedSessionMonitors = null;
            cachedSessionLayouts.Clear();
            hideUpdate = CreateHideUpdateLocked();
        }

        overlayCallback(hideUpdate);

        if (endResult.ShouldPlace
            && endResult.TargetWindow is WindowIdentity targetWindow
            && endResult.TargetMonitor is MonitorInfo targetMonitor
            && endResult.TargetZone is LayoutZone targetZone)
        {
            _ = Task.Run(() => ApplyDropSafelyAsync(targetWindow, targetMonitor, targetZone));
        }
    }

    internal void HandleWindowDestroyed(long handle)
    {
        DragOverlayUpdate? hideUpdate = null;
        lock (stateLock)
        {
            if (disposed || !stateMachine.IsActive || stateMachine.ActiveWindow.Handle != handle)
                return;

            generation++;
            stateMachine.OnWindowDestroyed(handle);
            StopDragTimerLocked();
            hideUpdate = CreateHideUpdateLocked();
        }

        overlayCallback(hideUpdate);
    }

    internal void RunSingleTickForTest()
    {
        long gen;
        lock (stateLock)
        {
            if (disposed || !stateMachine.IsActive)
                return;
            gen = generation;
        }

        RunTick(gen);
    }

    private DragOverlayUpdate StopInternal()
    {
        generation++;
        StopDragTimerLocked();
        stateMachine.Reset();
        cachedSessionMonitors = null;
        cachedSessionLayouts.Clear();
        lastEmittedOverlay = null;

        if (moveSizeStartHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(moveSizeStartHook);
            moveSizeStartHook = IntPtr.Zero;
        }

        if (moveSizeEndHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(moveSizeEndHook);
            moveSizeEndHook = IntPtr.Zero;
        }

        if (destroyHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(destroyHook);
            destroyHook = IntPtr.Zero;
        }

        winEventDelegate = null;
        isStarted = false;
        return CreateHideUpdateLocked();
    }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (disposed || idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero)
            return;

        long handle = hwnd.ToInt64();
        switch (eventType)
        {
            case NativeConstants.EventObjectDestroy:
                HandleWindowDestroyed(handle);
                break;
            case NativeConstants.EventSystemMoveSizeStart:
                HandleMoveSizeStart(handle);
                break;
            case NativeConstants.EventSystemMoveSizeEnd:
                HandleMoveSizeEnd(handle);
                break;
        }
    }

    private void StartDragTimerLocked(long expectedGen)
    {
        StopDragTimerLocked();
        dragPollTimer = new Timer(_ => RunTick(expectedGen), null, 16, 16);
    }

    private void StopDragTimerLocked()
    {
        dragPollTimer?.Dispose();
        dragPollTimer = null;
    }

    private void RunTick(long expectedGen)
    {
        DragOverlayUpdate? update = null;
        long activeHandle;

        lock (stateLock)
        {
            if (disposed || !stateMachine.IsActive || stateMachine.IsCancelled || generation != expectedGen)
                return;

            activeHandle = stateMachine.ActiveWindow.Handle;
        }

        (int cursorX, int cursorY, PhysicalRect currentNative, bool shiftDown, bool escDown, MonitorInfo? cursorMonitor, ComputedLayout? monitorLayout, DpiScale? windowDpi) =
            SampleCurrentDragState(activeHandle);

        lock (stateLock)
        {
            if (disposed || !stateMachine.IsActive || stateMachine.IsCancelled || generation != expectedGen)
                return;

            DragTickResult tick = stateMachine.Tick(
                cursorX,
                cursorY,
                currentNative,
                shiftDown,
                escDown,
                cursorMonitor,
                monitorLayout,
                windowDpi);

            if (tick.Cancelled)
                StopDragTimerLocked();

            var overlayKey = (
                tick.ShowOverlay,
                tick.OverlayMonitor?.Id,
                tick.OverlayLayout?.LayoutId,
                tick.HoveredZoneIndex);

            if (lastEmittedOverlay == overlayKey)
                return;

            lastEmittedOverlay = overlayKey;

            update = new DragOverlayUpdate(
                ++sequenceCounter,
                tick.ShowOverlay,
                tick.OverlayMonitor,
                tick.OverlayLayout,
                tick.HoveredZoneIndex);
        }

        overlayCallback(update);
    }

    private (
        int CursorX,
        int CursorY,
        PhysicalRect CurrentNative,
        bool ShiftDown,
        bool EscDown,
        MonitorInfo? CursorMonitor,
        ComputedLayout? MonitorLayout,
        DpiScale? WindowDpi) SampleCurrentDragState(long activeHandle)
    {
        bool shiftDown = inputProvider.IsKeyDown(NativeConstants.VkShift);
        bool escDown = inputProvider.IsKeyDown(NativeConstants.VkEscape);

        PhysicalRect currentNative = default;
        _ = platform.TryGetWindowBounds(activeHandle, out currentNative, out _, out _, out _);

        MonitorInfo? windowMonitor = platform.GetMonitorForWindow(activeHandle);
        DpiScale? windowDpi = windowMonitor?.Dpi;

        MonitorInfo? cursorMonitor = null;
        ComputedLayout? monitorLayout = null;
        int cursorX = 0;
        int cursorY = 0;

        if (inputProvider.TryGetCursorPos(out cursorX, out cursorY) && shiftDown && !escDown)
        {
            int cx = cursorX;
            int cy = cursorY;
            IReadOnlyList<MonitorInfo> monitors;
            lock (stateLock)
                monitors = cachedSessionMonitors ??= platform.EnumerateMonitors();

            cursorMonitor = monitors
                .FirstOrDefault(m => m.MonitorBounds.Left <= cx && cx < m.MonitorBounds.Right
                                  && m.MonitorBounds.Top <= cy && cy < m.MonitorBounds.Bottom);

            if (cursorMonitor is not null)
            {
                MonitorPlacementContext ctx = contextProvider(cursorMonitor);
                LayoutDefinition layoutDef = ctx.Layout;
                GapSettings gaps = ctx.Gaps;
                var cacheKey = (cursorMonitor.Id, layoutDef.Id, gaps.OuterGapDip, gaps.InnerGapDip);
                lock (stateLock)
                {
                    if (!cachedSessionLayouts.TryGetValue(cacheKey, out monitorLayout))
                    {
                        LayoutComputationResult computed = LayoutEngine.Compute(
                            layoutDef,
                            gaps,
                            cursorMonitor.WorkArea,
                            cursorMonitor.Dpi);
                        if (computed.IsSuccess && computed.Layout is not null)
                        {
                            monitorLayout = computed.Layout;
                            cachedSessionLayouts[cacheKey] = monitorLayout;
                        }
                    }
                }
            }
        }

        return (cursorX, cursorY, currentNative, shiftDown, escDown, cursorMonitor, monitorLayout, windowDpi);
    }

    private async Task ApplyDropSafelyAsync(WindowIdentity targetWindow, MonitorInfo targetMonitor, LayoutZone targetZone)
    {
        try
        {
            MonitorPlacementContext ctx = contextProvider(targetMonitor);
            await placementService.ApplyBatchAsync(
                [new WindowPlacementRequest(
                    targetWindow,
                    targetZone.Bounds,
                    targetMonitor.Id,
                    EnableAnimationOverride: ctx.EnableAnimations,
                    AnimationDurationMsOverride: ctx.AnimationDurationMs)])
                .ConfigureAwait(false);
        }
        catch
        {
            // Keep hook callback path resilient even if window closes concurrently.
        }
    }

    private DragOverlayUpdate CreateHideUpdateLocked() =>
        new(++sequenceCounter, false, null, null, null);
}
