using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SnapSpace.App;
using SnapSpace.App.Controls;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class S091PerformanceAndScrollTests
{
    private sealed class VirtualAnimationPacer : IAnimationPacer
    {
        private double elapsedMs;
        public List<double> WaitsMs { get; } = new();
        public Func<double, double>? OnWaitAdvanceMs { get; set; }

        public long GetTimestamp() => (long)Math.Round(elapsedMs * 1000.0);

        public double GetElapsedMs(long startTimestamp) => elapsedMs - (startTimestamp / 1000.0);

        public Task WaitAsync(double delayMs, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WaitsMs.Add(delayMs);
            double advance = OnWaitAdvanceMs is not null ? OnWaitAdvanceMs(delayMs) : delayMs;
            elapsedMs += advance;
            return Task.CompletedTask;
        }

        public void AdvanceBy(double ms) => elapsedMs += ms;
    }

    private sealed class AnimRecorderPlatform : IWindowPlatform
    {
        private readonly FakeWindowPlatform inner;
        private readonly Action<long, PhysicalRect>? onSetPos;
        public List<(long Handle, PhysicalRect Rect)> SetPosHistory { get; } = new();
        public HashSet<long> FailNextAnimationHandle { get; } = new();
        public int SetWindowPosDelayMs { get; set; }

        public AnimRecorderPlatform(FakeWindowPlatform inner, Action<long, PhysicalRect>? onSetPos = null)
        {
            this.inner = inner;
            this.onSetPos = onSetPos;
        }

        public uint CurrentProcessId => inner.CurrentProcessId;
        public IReadOnlyList<MonitorInfo> EnumerateMonitors() => inner.EnumerateMonitors();
        public MonitorInfo? GetMonitorForWindow(long handle) => inner.GetMonitorForWindow(handle);
        public MonitorInfo? GetMonitorForRect(PhysicalRect rect) => inner.GetMonitorForRect(rect);
        public IReadOnlyList<RawWindowRecord> EnumerateTopLevelWindows() => inner.EnumerateTopLevelWindows();
        public RawWindowRecord? InspectWindow(long handle) => inner.InspectWindow(handle);
        public bool IsWindowAlive(long handle, int timeoutMs) => inner.IsWindowAlive(handle, timeoutMs);
        public bool TryGetWindowPlacement(long handle, out RawWindowPlacement placement, out int nativeError) => inner.TryGetWindowPlacement(handle, out placement, out nativeError);
        public bool TrySetWindowPlacement(long handle, in RawWindowPlacement placement, out int nativeError) => inner.TrySetWindowPlacement(handle, placement, out nativeError);
        public bool TryRestoreWindow(long handle, out int nativeError) => inner.TryRestoreWindow(handle, out nativeError);
        public bool TryGetWindowBounds(long handle, out PhysicalRect nativeRect, out PhysicalRect? visibleRect, out bool dwmSucceeded, out int nativeError) => inner.TryGetWindowBounds(handle, out nativeRect, out visibleRect, out dwmSucceeded, out nativeError);
        public long GetForegroundWindowHandle() => inner.GetForegroundWindowHandle();
        public bool IsSystemAnimationEnabled() => inner.IsSystemAnimationEnabled();
        public bool VerifyWindowIdentity(WindowIdentity expected) => inner.VerifyWindowIdentity(expected);
        public void InvalidateMonitorCache() => inner.InvalidateMonitorCache();

        public bool TrySetWindowPos(long handle, PhysicalRect nativeRect, SetWindowPosFlags flags, out int nativeError)
        {
            if (SetWindowPosDelayMs > 0)
                Thread.Sleep(SetWindowPosDelayMs);

            if (FailNextAnimationHandle.Contains(handle))
            {
                nativeError = 5;
                return false;
            }

            SetPosHistory.Add((handle, nativeRect));
            onSetPos?.Invoke(handle, nativeRect);
            return inner.TrySetWindowPos(handle, nativeRect, flags, out nativeError);
        }

        public bool TrySetWindowPosBatch(
            IReadOnlyList<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)> updates,
            out int nativeError)
        {
            if (SetWindowPosDelayMs > 0)
                Thread.Sleep(SetWindowPosDelayMs);

            nativeError = 0;
            foreach ((long handle, PhysicalRect rect, SetWindowPosFlags flags) in updates)
            {
                if (FailNextAnimationHandle.Contains(handle))
                {
                    nativeError = 5;
                    return false;
                }
            }

            foreach ((long handle, PhysicalRect rect, SetWindowPosFlags flags) in updates)
            {
                SetPosHistory.Add((handle, rect));
                onSetPos?.Invoke(handle, rect);
                if (!inner.TrySetWindowPos(handle, rect, flags, out nativeError))
                    return false;
            }

            return true;
        }
    }

    private sealed class BenchInputProvider : IDragInputProvider
    {
        public int CursorX { get; set; }
        public int CursorY { get; set; }
        public bool ShiftDown { get; set; }
        public bool EscDown { get; set; }
        public bool TryGetCursorPos(out int x, out int y) { x = CursorX; y = CursorY; return true; }
        public bool IsKeyDown(int virtualKey) => virtualKey switch
        {
            NativeConstants.VkShift => ShiftDown,
            NativeConstants.VkEscape => EscDown,
            _ => false
        };
    }

    [Theory]
    [InlineData(60.0, 16.667)]
    [InlineData(120.0, 8.333)]
    [InlineData(144.0, 6.944)]
    [InlineData(165.0, 6.061)]
    public async Task T01_TimeBasedInterpolationSupportsHighRefreshRatesAndSmoothEaseOut(
        double refreshHz,
        double expectedBaseIntervalMs)
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors([
            new MonitorInfo(@"\\.\DISPLAY1", @"\\.\DISPLAY1", true,
                new PhysicalRect(0, 0, 2560, 1440),
                new PhysicalRect(0, 0, 2560, 1400),
                SnapSpace.Core.Geometry.DpiScale.Standard,
                refreshHz)
        ]);
        var recorder = new AnimRecorderPlatform(platform);
        var id = new WindowIdentity(101, 1001, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id,
            NativeBounds = new PhysicalRect(100, 100, 700, 500)
        });

        var pacer = new VirtualAnimationPacer();
        var service = new WindowPlacementService(
            recorder,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: pacer);

        var target = new PhysicalRect(1280, 14, 2546, 1386);
        BatchPlacementResult batch = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, target, @"\\.\DISPLAY1")],
            TestContext.Current.CancellationToken);

        Assert.Equal(PlacementStatus.ExactSuccess, batch.Outcomes[0].Status);
        Assert.NotNull(service.LastAnimationTelemetry);
        Assert.Equal(refreshHz, service.LastAnimationTelemetry!.DetectedRefreshRateHz);
        Assert.InRange(service.LastAnimationTelemetry.BaseFrameIntervalMs, expectedBaseIntervalMs - 0.05, expectedBaseIntervalMs + 0.05);
        Assert.True(service.LastAnimationTelemetry.AppliedFrames >= 6);

        // Monotonic non-overshooting progression along X
        int prevLeft = 100;
        foreach ((_, PhysicalRect rect) in recorder.SetPosHistory)
        {
            Assert.InRange(rect.Left, prevLeft, target.Left + 16);
            prevLeft = rect.Left;
        }
    }

    [Fact]
    public async Task T02_ExactFinalPlacementAfterAnimatedTransition()
    {
        var platform = new FakeWindowPlatform();
        var id = new WindowIdentity(102, 1002, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id });

        var pacer = new VirtualAnimationPacer();
        var service = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: pacer);

        var target = new PhysicalRect(14, 14, 1600, 1386);
        BatchPlacementResult res = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, target, @"\\.\DISPLAY1")],
            TestContext.Current.CancellationToken);

        Assert.Equal(PlacementStatus.ExactSuccess, res.Outcomes[0].Status);
        Assert.Equal(target, res.Outcomes[0].ActualVisibleBounds);
        Assert.Equal(0, res.Outcomes[0].MaxEdgeDeviationPx);
    }

    [Fact]
    public async Task T03_DelayedFramesSkipOverdueDeadlinesAndSlowNativeFallsBackToDirect()
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors([
            new MonitorInfo(@"\\.\DISPLAY1", @"\\.\DISPLAY1", true,
                new PhysicalRect(0, 0, 2560, 1440),
                new PhysicalRect(0, 0, 2560, 1400),
                SnapSpace.Core.Geometry.DpiScale.Standard,
                120.0)
        ]);
        var id = new WindowIdentity(103, 1003, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id });

        // Simulate overdue frame stalls (30ms per wait on 8.33ms cadence)
        var overduePacer = new VirtualAnimationPacer
        {
            OnWaitAdvanceMs = _ => 30.0
        };
        var service = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: overduePacer);

        var target = new PhysicalRect(14, 14, 1600, 1386);
        BatchPlacementResult res1 = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, target, @"\\.\DISPLAY1")],
            TestContext.Current.CancellationToken);

        Assert.Equal(PlacementStatus.ExactSuccess, res1.Outcomes[0].Status);
        Assert.True(service.LastAnimationTelemetry!.SkippedOverdueFrames > 0);
        Assert.InRange(service.LastAnimationTelemetry.AppliedFrames, 1, 8);

        // Simulate slow native window (>55ms single SetWindowPos) -> immediate direct fallback
        var id2 = new WindowIdentity(104, 1004, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, SetWindowPosDelayMs = 60 });
        var directService = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150));
        BatchPlacementResult res2 = await directService.ApplyBatchAsync(
            [new WindowPlacementRequest(id2, new PhysicalRect(1600, 14, 2546, 1386), @"\\.\DISPLAY1")],
            TestContext.Current.CancellationToken);

        Assert.Equal(PlacementStatus.ExactSuccess, res2.Outcomes[0].Status);
        Assert.True(directService.LastAnimationTelemetry!.FellBackToDirect);
        Assert.Equal(1, directService.LastAnimationTelemetry.AppliedFrames);
    }

    [Fact]
    public async Task T04_MultipleWindowsAnimateSynchronouslyInSharedBatch()
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors([
            new MonitorInfo(@"\\.\DISPLAY1", @"\\.\DISPLAY1", true,
                new PhysicalRect(0, 0, 2560, 1440),
                new PhysicalRect(0, 0, 2560, 1400),
                SnapSpace.Core.Geometry.DpiScale.Standard,
                120.0)
        ]);
        var id1 = new WindowIdentity(201, 2001, 1, 100);
        var id2 = new WindowIdentity(202, 2002, 1, 100);
        var id3 = new WindowIdentity(203, 2003, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1, NativeBounds = new PhysicalRect(50, 50, 550, 450) });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, NativeBounds = new PhysicalRect(100, 100, 600, 500) });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id3, NativeBounds = new PhysicalRect(150, 150, 650, 550) });

        var pacer = new VirtualAnimationPacer();
        var service = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: pacer);

        BatchPlacementResult batch = await service.ApplyBatchAsync(
            [
                new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 840, 1386), @"\\.\DISPLAY1"),
                new WindowPlacementRequest(id2, new PhysicalRect(852, 14, 1690, 1386), @"\\.\DISPLAY1"),
                new WindowPlacementRequest(id3, new PhysicalRect(1702, 14, 2546, 1386), @"\\.\DISPLAY1")
            ],
            TestContext.Current.CancellationToken);

        Assert.All(batch.Outcomes, o => Assert.Equal(PlacementStatus.ExactSuccess, o.Status));
        Assert.Equal(service.LastAnimationTelemetry!.AppliedFrames, platform.BatchSetWindowPosCalls);
        Assert.True(service.LastAnimationTelemetry.AppliedFrames >= 12);
    }

    [Fact]
    public async Task T05_CancellationDuringAnimationPreservesUndoSnapshotForModifiedWindows()
    {
        var platform = new FakeWindowPlatform();
        var id = new WindowIdentity(301, 3001, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id });

        using var cts = new CancellationTokenSource();
        int frames = 0;
        var pacer = new VirtualAnimationPacer();
        pacer.OnWaitAdvanceMs = d =>
        {
            frames++;
            if (frames >= 2)
                cts.Cancel();
            return d;
        };

        var service = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: pacer);

        BatchPlacementResult res = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(14, 14, 1600, 1386), @"\\.\DISPLAY1")],
            cts.Token);

        Assert.True(res.Outcomes[0].StateModified);
        Assert.True(res.UndoSnapshotRecorded);
        Assert.True(service.CanUndo);
    }

    [Fact]
    public async Task T06_NativePlacementFailureDuringAnimationIsolatesSafelyAndPreservesUndo()
    {
        var platform = new FakeWindowPlatform();
        var id1 = new WindowIdentity(401, 4001, 1, 100);
        var id2 = new WindowIdentity(402, 4002, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1 });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2 });

        var recorder = new AnimRecorderPlatform(platform);
        int count = 0;
        recorder.FailNextAnimationHandle.Clear();
        var pacer = new VirtualAnimationPacer();
        pacer.OnWaitAdvanceMs = d =>
        {
            count++;
            if (count == 2)
                recorder.FailNextAnimationHandle.Add(id2.Handle);
            return d;
        };

        var service = new WindowPlacementService(
            recorder,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: pacer);

        BatchPlacementResult res = await service.ApplyBatchAsync(
            [
                new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1200, 1386), @"\\.\DISPLAY1"),
                new WindowPlacementRequest(id2, new PhysicalRect(1212, 14, 2546, 1386), @"\\.\DISPLAY1")
            ],
            TestContext.Current.CancellationToken);

        Assert.Equal(PlacementStatus.ExactSuccess, res.Outcomes[0].Status);
        Assert.Equal(PlacementStatus.Failed, res.Outcomes[1].Status);
        Assert.True(res.UndoSnapshotRecorded);
        Assert.True(service.CanUndo);
    }

    [Fact]
    public async Task T07_UndoAfterAnimatedPlacementRestoresOriginalGeometry()
    {
        var platform = new FakeWindowPlatform();
        var id = new WindowIdentity(501, 5001, 1, 100);
        var state = new FakeWindowState { Identity = id };
        var originalNative = state.NativeBounds;
        platform.AddOrUpdateWindow(state);

        var service = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: new VirtualAnimationPacer());

        await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(14, 14, 1600, 1386), @"\\.\DISPLAY1")],
            TestContext.Current.CancellationToken);

        UndoTransactionResult? undo = await service.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(undo);
        Assert.Equal(PlacementStatus.ExactSuccess, undo.Outcomes[0].Status);
        Assert.Equal(originalNative, state.NativeBounds);
    }

    [Fact]
    public async Task T08_ReducedMotionSkipsAnimationCompletely()
    {
        var platform = new FakeWindowPlatform { SystemAnimationEnabled = false };
        var id = new WindowIdentity(601, 6001, 1, 100);
        var state = new FakeWindowState { Identity = id };
        platform.AddOrUpdateWindow(state);

        var service = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: new VirtualAnimationPacer());

        BatchPlacementResult res = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(14, 14, 1600, 1386), @"\\.\DISPLAY1")],
            TestContext.Current.CancellationToken);

        Assert.Equal(PlacementStatus.ExactSuccess, res.Outcomes[0].Status);
        Assert.Equal(1, state.SetWindowPosCalls);
        Assert.Null(service.LastAnimationTelemetry);
    }

    [Fact]
    public async Task T09_RepeatedShiftDragDropAndCancellationDeduplicatesOverlayAndRestoresCleanly()
    {
        var platform = new FakeWindowPlatform();
        var id = new WindowIdentity(701, 7001, 1, 100);
        var state = new FakeWindowState { Identity = id };
        platform.AddOrUpdateWindow(state);

        var discovery = new WindowDiscoveryService(platform);
        var placement = new WindowPlacementService(
            platform,
            discovery,
            new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true),
            new VirtualAnimationPacer());

        var input = new BenchInputProvider { CursorX = 200, CursorY = 200, ShiftDown = true };
        var updates = new List<DragOverlayUpdate>();
        using var drag = new DragMoveMonitorService(
            platform,
            discovery,
            placement,
            () => (BuiltInLayouts.Default, new GapSettings(14, 12)),
            u => { lock (updates) updates.Add(u); },
            input);

        // Normal drag without Shift preserves native Windows Snap (never emits overlay)
        input.ShiftDown = false;
        drag.HandleMoveSizeStart(id.Handle);
        drag.RunSingleTickForTest();
        drag.RunSingleTickForTest();
        drag.HandleMoveSizeEnd(id.Handle);
        Assert.All(updates, u => Assert.False(u.ShowOverlay));
        Assert.Equal(0, state.SetWindowPosCalls);

        // Shift-drag deduplicates identical ticks, hides on drop, places exactly, and allows Undo
        updates.Clear();
        input.ShiftDown = true;
        drag.HandleMoveSizeStart(id.Handle); // emits 1 ShowOverlay=true tick
        drag.RunSingleTickForTest();         // unchanged -> deduplicated
        drag.RunSingleTickForTest();         // unchanged -> deduplicated
        Assert.Single(updates);
        Assert.True(updates[0].ShowOverlay);

        drag.HandleMoveSizeEnd(id.Handle);
        Assert.False(updates.Last().ShowOverlay);

        // Wait briefly for Task.Run(ApplyDropSafelyAsync)
        for (int i = 0; i < 40 && !placement.CanUndo; i++)
            await Task.Delay(15, TestContext.Current.CancellationToken);

        Assert.True(placement.CanUndo);
        UndoTransactionResult? undo = await placement.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(undo);
        Assert.Equal(PlacementStatus.ExactSuccess, undo.Outcomes[0].Status);

        // Esc cancellation hides overlay without placing
        updates.Clear();
        int beforeCalls = state.SetWindowPosCalls;
        input.ShiftDown = true;
        input.EscDown = false;
        drag.HandleMoveSizeStart(id.Handle);
        input.EscDown = true;
        drag.RunSingleTickForTest();
        drag.HandleMoveSizeEnd(id.Handle);
        Assert.False(updates.Last().ShowOverlay);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(beforeCalls, state.SetWindowPosCalls);
    }

    [Fact]
    public void T10_MainScrollViewerMouseWheelOverCardWorksAndNoNestedListBoxScrollViewer()
    {
        RunOnStaWpfThread(() =>
        {
            var platform = new FakeWindowPlatform();
            var vm = new MainViewModel(platform);
            var win = new MainWindow(vm, smokeExitOnClose: true, onHiddenToTray: null)
            {
                Width = 980,
                Height = 680,
                Left = -3200,
                Top = 0,
                ShowActivated = false
            };
            win.Show();
            PumpDispatcher(DispatcherPriority.ApplicationIdle);

            try
            {
                var mainScroll = (ScrollViewer)win.FindName("MainScrollViewer");
                var gallery = (ListBox)win.FindName("LayoutGalleryListBox");
                Assert.NotNull(mainScroll);
                Assert.NotNull(gallery);

                // Gallery template must NOT contain a nested ScrollViewer
                Assert.Null(FindVisualChild<ScrollViewer>(gallery, _ => true));
                Assert.True(mainScroll.ScrollableHeight > 0);

                // MouseWheel raised over a realized ListBoxItem card must scroll MainScrollViewer
                ListBoxItem? card = FindVisualChild<ListBoxItem>(gallery, _ => true);
                Assert.NotNull(card);
                double before = mainScroll.VerticalOffset;
                card.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120)
                {
                    RoutedEvent = UIElement.MouseWheelEvent,
                    Source = card
                });
                PumpDispatcher(DispatcherPriority.Render);
                Assert.True(mainScroll.VerticalOffset > before);

                // ScrollBar thumb & track exist
                ScrollBar? vBar = FindVisualChild<ScrollBar>(mainScroll, sb => sb.Orientation == Orientation.Vertical);
                Assert.NotNull(vBar);
                vBar.ApplyTemplate();
                Assert.NotNull(vBar.Track);
                Assert.NotNull(vBar.Track.Thumb);

                // Header (Row 0) and StatusBanner (Row 2) stay fixed when scrolling
                var statusBanner = (FrameworkElement)win.FindName("StatusBanner");
                Assert.NotNull(statusBanner);
                Point statusPosBefore = statusBanner.TranslatePoint(new Point(0, 0), win);
                mainScroll.ScrollToVerticalOffset(mainScroll.ScrollableHeight);
                PumpDispatcher(DispatcherPriority.Render);
                Point statusPosAfter = statusBanner.TranslatePoint(new Point(0, 0), win);
                Assert.Equal(statusPosBefore.Y, statusPosAfter.Y, 1);

                // Small window size still keeps scrollable access to all controls
                win.Width = 420;
                win.Height = 340;
                PumpDispatcher(DispatcherPriority.Render);
                Assert.True(mainScroll.ScrollableHeight > 0);
            }
            finally
            {
                win.AllowExplicitClose();
                win.Close();
                PumpDispatcher(DispatcherPriority.ApplicationIdle);
            }
        });
    }

    [Fact]
    public void T11_TabSwitchingResetsScrollAndCompletesWithinResponsiveBudget()
    {
        RunOnStaWpfThread(() =>
        {
            var platform = new FakeWindowPlatform();
            var vm = new MainViewModel(platform);
            var win = new MainWindow(vm, smokeExitOnClose: true, onHiddenToTray: null)
            {
                Width = 980,
                Height = 680,
                Left = -3200,
                Top = 0,
                ShowActivated = false
            };
            win.Show();
            PumpDispatcher(DispatcherPriority.ApplicationIdle);

            try
            {
                var mainScroll = (ScrollViewer)win.FindName("MainScrollViewer");
                mainScroll.ScrollToVerticalOffset(120);
                PumpDispatcher(DispatcherPriority.Render);

                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 10; i++)
                {
                    vm.SelectSettingsTabCommand.Execute(null);
                    PumpDispatcher(DispatcherPriority.Render);
                    Assert.Equal(0, mainScroll.VerticalOffset, 1);

                    vm.SelectLayoutsTabCommand.Execute(null);
                    PumpDispatcher(DispatcherPriority.Render);
                    Assert.Equal(0, mainScroll.VerticalOffset, 1);
                }
                sw.Stop();
                Assert.True(sw.ElapsedMilliseconds < 3000, $"20 tab switches took {sw.ElapsedMilliseconds}ms");
            }
            finally
            {
                win.AllowExplicitClose();
                win.Close();
                PumpDispatcher(DispatcherPriority.ApplicationIdle);
            }
        });
    }

    [Fact]
    public void T12_TopologyChangeInvalidatesMonitorCacheAndDisposesCleanly()
    {
        var platform = new FakeWindowPlatform();
        var vm = new MainViewModel(platform);
        int before = platform.InvalidateMonitorCacheCalls;
        vm.OnDisplayTopologyChanged();
        Assert.Equal(before + 1, platform.InvalidateMonitorCacheCalls);
        vm.DisposeInteraction();
    }

    private static readonly Lazy<WpfStaRunner> SharedStaRunner = new(() => new WpfStaRunner());

    private static void RunOnStaWpfThread(Action action) => SharedStaRunner.Value.Invoke(action);

    private sealed class WpfStaRunner
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(Action Work, TaskCompletionSource Done)> queue = new();

        public WpfStaRunner()
        {
            var thread = new Thread(() =>
            {
                if (Application.Current is null)
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    app.Resources.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(
                        new Uri("/SnapSpace.App;component/Themes/DarkTheme.xaml", UriKind.Relative)));
                    app.Resources["BoolToVis"] = new BooleanToVisibilityConverter();
                    app.Resources["SnapFocusVisual"] = new Style();
                    app.Resources["SecondaryButtonStyle"] = new Style(typeof(Button));
                    app.Resources["PrimaryButtonStyle"] = new Style(typeof(Button));
                    app.Resources["NavTabButtonStyle"] = new Style(typeof(RadioButton));
                }

                foreach ((Action work, TaskCompletionSource done) in queue.GetConsumingEnumerable())
                {
                    try
                    {
                        work();
                        done.SetResult();
                    }
                    catch (Exception ex)
                    {
                        done.SetException(ex);
                    }
                }
            })
            {
                IsBackground = true,
                Name = "SnapSpace.WpfStaTestRunner"
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public void Invoke(Action action)
        {
            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Add((action, tcs));
            tcs.Task.GetAwaiter().GetResult();
        }
    }

    private static void PumpDispatcher(DispatcherPriority priority)
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(priority, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static T? FindVisualChild<T>(DependencyObject parent, Func<T, bool> predicate) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed && predicate(typed))
                return typed;
            T? found = FindVisualChild(child, predicate);
            if (found is not null)
                return found;
        }
        return null;
    }
}
