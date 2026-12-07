using System.Runtime.InteropServices;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Interaction;

public sealed record DragOverlayUpdate(
    bool ShowOverlay,
    MonitorInfo? Monitor,
    ComputedLayout? Layout,
    int? HoveredZoneIndex);

public sealed class DragMoveMonitorService : IDisposable
{
    private readonly IWindowPlatform platform;
    private readonly WindowDiscoveryService discoveryService;
    private readonly WindowPlacementService placementService;
    private readonly DragSessionStateMachine stateMachine = new();
    private readonly Func<(LayoutDefinition Layout, GapSettings Gaps)> settingsProvider;
    private readonly Action<DragOverlayUpdate> overlayCallback;

    private NativeMethods.WinEventDelegate? winEventDelegate;
    private IntPtr moveSizeStartHook;
    private IntPtr moveSizeEndHook;
    private IntPtr destroyHook;
    private Timer? dragPollTimer;
    private bool isStarted;
    private bool disposed;

    public DragMoveMonitorService(
        IWindowPlatform platform,
        WindowDiscoveryService discoveryService,
        WindowPlacementService placementService,
        Func<(LayoutDefinition Layout, GapSettings Gaps)> settingsProvider,
        Action<DragOverlayUpdate> overlayCallback)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
        this.placementService = placementService ?? throw new ArgumentNullException(nameof(placementService));
        this.settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
        this.overlayCallback = overlayCallback ?? throw new ArgumentNullException(nameof(overlayCallback));
    }

    public bool IsRunning => isStarted && !disposed;

    public bool Start()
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
            Stop();
            return false;
        }

        isStarted = true;
        return true;
    }

    public void Stop()
    {
        StopDragTimer();
        stateMachine.Reset();
        overlayCallback(new DragOverlayUpdate(false, null, null, null));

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
    }

    public void Dispose()
    {
        if (disposed)
            return;

        Stop();
        disposed = true;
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

        if (eventType == NativeConstants.EventObjectDestroy)
        {
            if (stateMachine.IsActive && stateMachine.ActiveWindow.Handle == handle)
            {
                stateMachine.OnWindowDestroyed(handle);
                StopDragTimer();
                overlayCallback(new DragOverlayUpdate(false, null, null, null));
            }
            return;
        }

        if (eventType == NativeConstants.EventSystemMoveSizeStart)
        {
            RawWindowRecord? raw = platform.InspectWindow(handle);
            if (raw is null || !raw.IsValidHandle)
                return;

            WindowCandidate candidate = discoveryService.Evaluate(raw);
            if (!candidate.IsEligible)
                return;

            stateMachine.Start(candidate.Identity, raw.NativeBounds);
            StartDragTimer();
            TickDragState();
            return;
        }

        if (eventType == NativeConstants.EventSystemMoveSizeEnd)
        {
            StopDragTimer();
            bool shiftDown = IsKeyDown(NativeConstants.VkShift);
            DragEndResult endResult = stateMachine.End(shiftDown);
            overlayCallback(new DragOverlayUpdate(false, null, null, null));

            if (endResult.ShouldPlace
                && endResult.TargetWindow is WindowIdentity targetWindow
                && endResult.TargetMonitor is MonitorInfo targetMonitor
                && endResult.TargetZone is LayoutZone targetZone)
            {
                _ = placementService.ApplyBatchAsync(
                    [new WindowPlacementRequest(targetWindow, targetZone.Bounds, targetMonitor.Id)]);
            }
        }
    }

    private void StartDragTimer()
    {
        StopDragTimer();
        dragPollTimer = new Timer(_ => TickDragState(), null, 0, 25);
    }

    private void StopDragTimer()
    {
        dragPollTimer?.Dispose();
        dragPollTimer = null;
    }

    private void TickDragState()
    {
        if (disposed || !stateMachine.IsActive)
            return;

        bool shiftDown = IsKeyDown(NativeConstants.VkShift);
        bool escDown = IsKeyDown(NativeConstants.VkEscape);

        PhysicalRect currentNative = default;
        if (platform.TryGetWindowBounds(stateMachine.ActiveWindow.Handle, out PhysicalRect bounds, out _, out _, out _))
            currentNative = bounds;

        MonitorInfo? cursorMonitor = null;
        ComputedLayout? monitorLayout = null;
        int cursorX = 0;
        int cursorY = 0;

        if (NativeMethods.GetCursorPos(out POINT pt))
        {
            cursorX = pt.X;
            cursorY = pt.Y;
            if (shiftDown && !escDown)
            {
                IntPtr hMon = NativeMethods.MonitorFromPoint(pt, NativeConstants.MonitorDefaultToNull);
                if (hMon != IntPtr.Zero)
                {
                    cursorMonitor = platform.EnumerateMonitors()
                        .FirstOrDefault(m => m.MonitorBounds.Left <= pt.X && pt.X < m.MonitorBounds.Right
                                          && m.MonitorBounds.Top <= pt.Y && pt.Y < m.MonitorBounds.Bottom);
                }

                if (cursorMonitor is not null)
                {
                    (LayoutDefinition layoutDef, GapSettings gaps) = settingsProvider();
                    LayoutComputationResult computed = LayoutEngine.Compute(
                        layoutDef,
                        gaps,
                        cursorMonitor.WorkArea,
                        cursorMonitor.Dpi);
                    if (computed.IsSuccess)
                        monitorLayout = computed.Layout;
                }
            }
        }

        DragTickResult tick = stateMachine.Tick(
            cursorX,
            cursorY,
            currentNative,
            shiftDown,
            escDown,
            cursorMonitor,
            monitorLayout);

        if (tick.Cancelled)
            StopDragTimer();

        overlayCallback(new DragOverlayUpdate(
            tick.ShowOverlay,
            tick.OverlayMonitor,
            tick.OverlayLayout,
            tick.HoveredZoneIndex));
    }

    private static bool IsKeyDown(int vKey) => (NativeMethods.GetAsyncKeyState(vKey) & 0x8000) != 0;
}
