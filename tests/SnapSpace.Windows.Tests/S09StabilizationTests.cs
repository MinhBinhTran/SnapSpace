using System.IO;
using SnapSpace.App.Themes;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Integration;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class S09StabilizationTests
{
    private sealed class FakeDragInputProvider : IDragInputProvider
    {
        public int CursorX { get; set; }
        public int CursorY { get; set; }
        public bool ShiftDown { get; set; }
        public bool EscDown { get; set; }

        public bool TryGetCursorPos(out int x, out int y)
        {
            x = CursorX;
            y = CursorY;
            return true;
        }

        public bool IsKeyDown(int virtualKey) =>
            virtualKey switch
            {
                NativeConstants.VkShift => ShiftDown,
                NativeConstants.VkEscape => EscDown,
                _ => false
            };
    }

    private sealed class FakeHotkeyPlatform : IHotkeyPlatform
    {
        public HashSet<(uint Mods, uint Vk)> ConflictKeys { get; } = new();
        public Dictionary<int, (uint Mods, uint Vk)> Registered { get; } = new();

        public bool RegisterHotKey(long windowHandle, int id, uint modifiers, uint virtualKey, out int nativeError)
        {
            uint baseMods = modifiers & ~(uint)HotkeyModifiers.NoRepeat;
            if (ConflictKeys.Contains((baseMods, virtualKey)))
            {
                nativeError = NativeConstants.ErrorHotkeyAlreadyRegistered;
                return false;
            }

            Registered[id] = (baseMods, virtualKey);
            nativeError = 0;
            return true;
        }

        public bool UnregisterHotKey(long windowHandle, int id) => Registered.Remove(id);
    }

    private sealed class FakeStartupRegistryBackend : IStartupRegistryBackend
    {
        public Dictionary<string, string> Values { get; } = new();
        public string? GetValue(string valueName) => Values.TryGetValue(valueName, out string? v) ? v : null;
        public void SetValue(string valueName, string value) => Values[valueName] = value;
        public void DeleteValue(string valueName) => Values.Remove(valueName);
    }

    private sealed class FailingOnFramePlatform : IWindowPlatform
    {
        private readonly FakeWindowPlatform inner;
        private readonly int failAfterCalls;
        private int setPosCount;

        public FailingOnFramePlatform(FakeWindowPlatform inner, int failAfterCalls)
        {
            this.inner = inner;
            this.failAfterCalls = failAfterCalls;
        }

        public uint CurrentProcessId => inner.CurrentProcessId;
        public IReadOnlyList<MonitorInfo> EnumerateMonitors() => inner.EnumerateMonitors();
        public MonitorInfo? GetMonitorForWindow(long handle) => inner.GetMonitorForWindow(handle);
        public MonitorInfo? GetMonitorForRect(PhysicalRect rect) => inner.GetMonitorForRect(rect);
        public IReadOnlyList<RawWindowRecord> EnumerateTopLevelWindows() => inner.EnumerateTopLevelWindows();
        public RawWindowRecord? InspectWindow(long handle) => inner.InspectWindow(handle);
        public bool IsWindowAlive(long handle, int timeoutMs) => inner.IsWindowAlive(handle, timeoutMs);
        public bool TryGetWindowPlacement(long handle, out RawWindowPlacement placement, out int nativeError) => inner.TryGetWindowPlacement(handle, out placement, out nativeError);
        public bool TrySetWindowPlacement(long handle, in RawWindowPlacement placement, out int nativeError) => inner.TrySetWindowPlacement(handle, in placement, out nativeError);
        public bool TryRestoreWindow(long handle, out int nativeError) => inner.TryRestoreWindow(handle, out nativeError);
        public bool TryGetWindowBounds(long handle, out PhysicalRect nativeRect, out PhysicalRect? visibleRect, out bool dwmSucceeded, out int nativeError) => inner.TryGetWindowBounds(handle, out nativeRect, out visibleRect, out dwmSucceeded, out nativeError);
        public long GetForegroundWindowHandle() => inner.GetForegroundWindowHandle();
        public bool IsSystemAnimationEnabled() => inner.IsSystemAnimationEnabled();

        public bool TrySetWindowPos(long handle, PhysicalRect nativeRect, SetWindowPosFlags flags, out int nativeError)
        {
            setPosCount++;
            if (setPosCount > failAfterCalls)
            {
                nativeError = 5;
                return false;
            }
            return inner.TrySetWindowPos(handle, nativeRect, flags, out nativeError);
        }
    }

    [Fact]
    public async Task P1_2_QuickApplyNeverAutoAssignsUnrelatedWindowsWhenForegroundIneligible()
    {
        var platform = new FakeWindowPlatform();
        var unrelated = new FakeWindowState
        {
            Identity = new WindowIdentity(901, 2001, 1, 100),
            Title = "Unrelated Window",
            NativeBounds = new PhysicalRect(200, 200, 1000, 800)
        };
        var elevatedFg = new FakeWindowState
        {
            Identity = new WindowIdentity(902, 2002, 1, 100),
            Title = "Elevated Window",
            IsElevatedOrInaccessible = true
        };
        platform.AddOrUpdateWindow(unrelated);
        platform.AddOrUpdateWindow(elevatedFg);
        platform.ForegroundWindowHandle = elevatedFg.Identity.Handle;

        var vm = new MainViewModel(platform)
        {
            EnableAnimations = false
        };
        MonitorInfo monitor = platform.EnumerateMonitors()[0];

        // 1. Ineligible foreground snap fails without moving unrelated window.
        ForegroundSnapResult fgRes = await vm.QuickSnapForegroundAsync(BuiltInLayouts.Split67, elevatedFg.Identity.Handle);
        Assert.False(fgRes.Succeeded);
        Assert.Equal(0, unrelated.SetWindowPosCalls);

        // 2. Empty explicit selection in QuickApplyLayoutAsync moves zero windows.
        LayoutApplicationResult? emptyRes = await vm.QuickApplyLayoutAsync(monitor, BuiltInLayouts.Split67, Array.Empty<ZoneWindowAssignment>());
        Assert.Null(emptyRes);
        Assert.Equal(0, unrelated.SetWindowPosCalls);

        // 3. Explicit assignment moves only the selected window.
        LayoutApplicationResult? explicitRes = await vm.QuickApplyLayoutAsync(
            monitor,
            BuiltInLayouts.Split67,
            [new ZoneWindowAssignment(1, unrelated.Identity)]);
        Assert.NotNull(explicitRes);
        Assert.True(explicitRes.ValidationSucceeded);
        Assert.Equal(1, unrelated.SetWindowPosCalls);
    }

    [Fact]
    public void P1_3_DragMonitorSerializesCallbacksPreventsStaleOverlayAndVerifiesFinalDrop()
    {
        var platform = new FakeWindowPlatform();
        var id = new WindowIdentity(910, 2001, 1, 100);
        var state = new FakeWindowState { Identity = id };
        platform.AddOrUpdateWindow(state);

        var input = new FakeDragInputProvider { CursorX = 200, CursorY = 300, ShiftDown = true };
        var updates = new List<DragOverlayUpdate>();
        var discovery = new WindowDiscoveryService(platform);
        var placement = new WindowPlacementService(platform, discovery, new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1));

        using var service = new DragMoveMonitorService(
            platform,
            discovery,
            placement,
            () => (BuiltInLayouts.Split67, GapSettings.Default),
            u => { lock (updates) updates.Add(u); },
            input);

        service.HandleMoveSizeStart(id.Handle);
        Assert.True(updates.Last().ShowOverlay);
        Assert.Equal(0, updates.Last().HoveredZoneIndex);

        // Topology change cancels drag and hides overlay; subsequent tick cannot resurrect overlay.
        service.NotifyDisplayTopologyChanged();
        Assert.False(updates.Last().ShowOverlay);
        long seqAfterHide = updates.Last().SequenceId;
        service.RunSingleTickForTest();
        Assert.Equal(seqAfterHide, updates.Last().SequenceId);

        // New drag: move cursor to zone 1 right before drop -> final sample places in zone 1.
        service.HandleMoveSizeStart(id.Handle);
        input.CursorX = 2100;
        input.CursorY = 400;
        service.HandleMoveSizeEnd(id.Handle);
        Assert.False(updates.Last().ShowOverlay);
        Assert.True(SpinWait.SpinUntil(
            () => state.SetWindowPosCalls >= 1 && state.Offsets.ToVisibleFromNative(state.NativeBounds).Left == 1714,
            TimeSpan.FromSeconds(1)));
        Assert.True(state.SetWindowPosCalls >= 1);
        Assert.Equal(1714, state.Offsets.ToVisibleFromNative(state.NativeBounds).Left);
    }

    [Fact]
    public async Task P1_4_PreservesUndoSnapshotsOnCancellationAndAnimationFailureAndVerifiesUndoBounds()
    {
        var basePlatform = new FakeWindowPlatform();
        var id1 = new WindowIdentity(920, 2001, 1, 100);
        var id2 = new WindowIdentity(921, 2002, 1, 100);
        var state1 = new FakeWindowState { Identity = id1 };
        var state2 = new FakeWindowState { Identity = id2 };
        basePlatform.AddOrUpdateWindow(state1);
        basePlatform.AddOrUpdateWindow(state2);

        // 1. Animation failure after frame 1 still preserves Undo snapshot for modified window!
        var failAnimPlatform = new FailingOnFramePlatform(basePlatform, failAfterCalls: 1);
        var animService = new WindowPlacementService(
            failAnimPlatform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 120));

        BatchPlacementResult failAnimBatch = await animService.ApplyBatchAsync(
            [new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1200, 1000))],
            TestContext.Current.CancellationToken);
        Assert.True(failAnimBatch.Outcomes[0].StateModified);
        Assert.True(failAnimBatch.UndoSnapshotRecorded);
        Assert.True(animService.CanUndo);

        // 2. Cancellation after window 1 modified preserves snapshot for window 1.
        var normalService = new WindowPlacementService(
            basePlatform,
            options: new WindowPlacementOptions(SettleDelayMs: 60, MaxSettleChecks: 1));
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(15);
        BatchPlacementResult cancelledBatch = await normalService.ApplyBatchAsync(
            [
                new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1200, 1000)),
                new WindowPlacementRequest(id2, new PhysicalRect(1212, 14, 2546, 1000))
            ],
            cts.Token);
        Assert.True(cancelledBatch.Outcomes[0].StateModified);
        Assert.True(normalService.CanUndo);

        // 3. Undo verifies restored geometry & retains snapshot if transient Timeout occurs.
        var verifyService = new WindowPlacementService(
            basePlatform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1));
        await verifyService.ApplyBatchAsync(
            [new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1200, 1000))],
            TestContext.Current.CancellationToken);

        state1.IsAlive = false;
        UndoTransactionResult? failedUndo = await verifyService.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(failedUndo);
        Assert.Equal(PlacementStatus.Failed, failedUndo.Outcomes[0].Status);
        Assert.True(verifyService.CanUndo); // Recoverable snapshot preserved!

        state1.IsAlive = true;
        UndoTransactionResult? succeededUndo = await verifyService.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(succeededUndo);
        Assert.Equal(PlacementStatus.ExactSuccess, succeededUndo.Outcomes[0].Status);
        Assert.False(verifyService.CanUndo);

        // 4. If window clamps min size on restore, Undo reports PartialOrDegraded rather than false ExactSuccess.
        var id3 = new WindowIdentity(922, 2003, 1, 100);
        var state3 = new FakeWindowState { Identity = id3 }; // default PreNativeBounds width = 816
        basePlatform.AddOrUpdateWindow(state3);
        await verifyService.ApplyBatchAsync(
            [new WindowPlacementRequest(id3, new PhysicalRect(1212, 14, 2546, 1000))],
            TestContext.Current.CancellationToken);
        state3.MinWidth = 1000; // forces restored width to clamp above PreNativeBounds (816)
        UndoTransactionResult? degradedUndo = await verifyService.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(degradedUndo);
        Assert.Equal(PlacementStatus.PartialOrDegraded, degradedUndo.Outcomes[0].Status);
    }

    [Fact]
    public async Task P1_5_SingleInstanceTrySignalShutdownTriggersShutdownEvent()
    {
        string appId = $"SnapSpace.ShutdownTest.{Guid.NewGuid():N}";
        using var acquired = new ManualResetEventSlim(false);
        using var signaled = new ManualResetEventSlim(false);
        using var releasePrimary = new ManualResetEventSlim(false);

        Task primaryTask = Task.Factory.StartNew(() =>
        {
            using SingleInstance? primary = SingleInstance.TryAcquire(appId);
            Assert.NotNull(primary);
            primary.ShutdownRequested += (_, _) => signaled.Set();
            acquired.Set();
            Assert.True(releasePrimary.Wait(TimeSpan.FromSeconds(5)));
        }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        Assert.True(acquired.Wait(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
        bool sent = await Task.Run(() => SingleInstance.TrySignalShutdown(appId), TestContext.Current.CancellationToken);
        Assert.True(sent);
        Assert.True(signaled.Wait(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
        releasePrimary.Set();
        await primaryTask;
    }

    [Fact]
    public async Task P2_AllConfigurableHotkeysStartupConsentThemeAndTopologyWorkSafely()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SnapSpaceS09P2_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var platform = new FakeWindowPlatform();
            var hotkeyPlatform = new FakeHotkeyPlatform();
            var startupBackend = new FakeStartupRegistryBackend();
            var store = new SettingsStore(tempDir);
            var startupService = new StartupRegistrationService(startupBackend);

            var vm = new MainViewModel(platform, store, startupService, hotkeyPlatform);
            vm.InitializeInteraction(new IntPtr(12345));

            // P2-1: Configurable hotkey updates, recovers on conflict, and persists.
            var customGesture = new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x4B); // Ctrl+Alt+K
            HotkeyRegistrationResult okUpdate = vm.UpdateHotkey(HotkeyAction.QuickLayout, customGesture);
            Assert.True(okUpdate.Succeeded);
            Assert.Equal("Ctrl+Alt+K", vm.QuickLayoutHotkeyDisplay);

            hotkeyPlatform.ConflictKeys.Add(((uint)(HotkeyModifiers.Control | HotkeyModifiers.Alt), 0x4D));
            HotkeyRegistrationResult conflictUpdate = vm.UpdateHotkey(
                HotkeyAction.QuickLayout,
                new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x4D));
            Assert.False(conflictUpdate.Succeeded);
            Assert.Equal("Ctrl+Alt+K", vm.QuickLayoutHotkeyDisplay); // Restored!

            // P2-2: Startup consent flow without mutating registry until consented.
            Assert.True(vm.ShowStartupConsentPrompt);
            Assert.False(startupService.IsEnabled());
            vm.DeclineStartupConsentCommand.Execute(null);
            Assert.False(vm.ShowStartupConsentPrompt);
            Assert.False(startupService.IsEnabled());

            await vm.SaveSettingsNowAsync();

            // Reload into fresh ViewModel -> verifies persisted hotkey & consent.
            SettingsLoadResult reloaded = await store.LoadAsync(TestContext.Current.CancellationToken);
            var vm2 = new MainViewModel(platform, store, startupService, hotkeyPlatform);
            vm2.ApplyLoadedSettings(reloaded);
            Assert.Equal("Ctrl+Alt+K", vm2.QuickLayoutHotkeyDisplay);
            Assert.False(vm2.ShowStartupConsentPrompt);

            // P2-4: ThemeManager system theme detection reacts to changes.
            Func<bool> prevDetector = ThemeManager.SystemDarkThemeDetector;
            try
            {
                ThemeManager.SystemDarkThemeDetector = () => false;
                Assert.False(ThemeManager.ResolveIsDark(AppThemeMode.System));
                ThemeManager.SystemDarkThemeDetector = () => true;
                Assert.True(ThemeManager.ResolveIsDark(AppThemeMode.System));
            }
            finally
            {
                ThemeManager.SystemDarkThemeDetector = prevDetector;
            }

            // P2-5: Monitor disconnection & topology change refreshes safely without moving windows.
            var wState = new FakeWindowState { Identity = new WindowIdentity(930, 2001, 1, 100) };
            platform.AddOrUpdateWindow(wState);
            platform.SetMonitors(new MonitorInfo(
                @"\\.\DISPLAY2",
                @"\\.\DISPLAY2",
                true,
                new PhysicalRect(0, 0, 1920, 1080),
                new PhysicalRect(0, 0, 1920, 1040),
                new DpiScale(120, 120)));

            vm2.OnDisplayTopologyChanged();
            Assert.Single(vm2.Monitors);
            Assert.Equal(@"\\.\DISPLAY2", vm2.SelectedMonitor?.Monitor.Id);
            Assert.Equal(0, wState.SetWindowPosCalls);

            vm.DisposeInteraction();
            vm2.DisposeInteraction();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
