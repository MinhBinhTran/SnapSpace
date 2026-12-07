using System.IO;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Display;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Display;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class S10AdaptiveDisplayProfileTests
{
    private sealed class MixedHzVirtualPacer : IAnimationPacer
    {
        private double elapsedMs;
        public long GetTimestamp() => (long)Math.Round(elapsedMs * 1000.0);
        public double GetElapsedMs(long startTimestamp) => elapsedMs - (startTimestamp / 1000.0);
        public Task WaitAsync(double delayMs, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            elapsedMs += delayMs;
            return Task.CompletedTask;
        }
    }

    private sealed class MixedHzRecorderPlatform : IWindowPlatform
    {
        private readonly FakeWindowPlatform inner;
        public Dictionary<long, List<double>> UpdateTimesByHandle { get; } = new();
        private readonly IAnimationPacer pacer;

        public MixedHzRecorderPlatform(FakeWindowPlatform inner, IAnimationPacer pacer)
        {
            this.inner = inner;
            this.pacer = pacer;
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
            Record(handle);
            return inner.TrySetWindowPos(handle, nativeRect, flags, out nativeError);
        }

        public bool TrySetWindowPosBatch(
            IReadOnlyList<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)> updates,
            out int nativeError)
        {
            foreach (var u in updates)
                Record(u.Handle);
            return inner.TrySetWindowPosBatch(updates, out nativeError);
        }

        private void Record(long handle)
        {
            if (!UpdateTimesByHandle.TryGetValue(handle, out var list))
            {
                list = new List<double>();
                UpdateTimesByHandle[handle] = list;
            }
            list.Add(pacer.GetElapsedMs(0));
        }
    }

    private static MonitorInfo Laptop120(string gdi = @"\\.\DISPLAY1", bool primary = true) =>
        new(gdi, gdi, primary,
            new PhysicalRect(0, 0, 1920, 1200),
            new PhysicalRect(0, 0, 1920, 1152),
            new SnapSpace.Core.Geometry.DpiScale(120, 120),
            120.0,
            "DISPLAY#AUO#LAPTOP",
            "Laptop Internal 120Hz",
            DisplayConnectorKind.Internal,
            DisplayOrientation.Landscape);

    private static MonitorInfo External60(string gdi = @"\\.\DISPLAY2", int left = 1920, bool primary = false) =>
        new(gdi, gdi, primary,
            new PhysicalRect(left, 0, left + 2560, 1440),
            new PhysicalRect(left, 0, left + 2560, 1400),
            SnapSpace.Core.Geometry.DpiScale.Standard,
            60.0,
            "DISPLAY#DELL#EXT27",
            "Dell U2723QE",
            DisplayConnectorKind.External,
            DisplayOrientation.Landscape);

    [Fact]
    public void AutomaticProfileSwitchingBetweenLaptopExternalAndExtendedNeverMovesWindows()
    {
        var platform = new FakeWindowPlatform();
        var winId = new WindowIdentity(810, 8100, 1, 100);
        var winState = new FakeWindowState { Identity = winId, NativeBounds = new PhysicalRect(100, 100, 900, 700) };
        platform.AddOrUpdateWindow(winState);

        platform.SetMonitors([Laptop120()]);
        var vm = new MainViewModel(platform);
        var notifications = new List<(string Title, string Message)>();
        vm.DisplayProfileNotificationRequested += (_, args) => notifications.Add(args);
        vm.NotifyOnDisplayProfileChange = true;

        // Customize Laptop Only
        vm.SelectedLayout = vm.Layouts.First(l => l.Id == BuiltInLayouts.Split50.Id);
        vm.OuterGapDip = 8;

        // Switch to External Only -> creates/switches profile WITHOUT touching any window
        platform.SetMonitors([External60(@"\\.\DISPLAY1", 0, true)]);
        vm.OnDisplayTopologyChanged();
        Assert.Equal(DisplayTopologyKind.ExternalOnly, vm.DisplayProfileManager.ActiveProfile!.TopologyKind);
        Assert.Equal(0, winState.SetWindowPosCalls);
        Assert.Equal(0, winState.SetWindowPlacementCalls);
        Assert.Single(notifications);

        // Customize External Only
        vm.SelectedLayout = vm.Layouts.First(l => l.Id == BuiltInLayouts.Grid2x2.Id);
        vm.OuterGapDip = 20;

        // Switch to Dual Extended -> independent profile, still 0 window moves
        platform.SetMonitors([Laptop120(), External60()]);
        vm.OnDisplayTopologyChanged();
        Assert.Equal(DisplayTopologyKind.Extended, vm.DisplayProfileManager.ActiveProfile!.TopologyKind);
        Assert.Equal(0, winState.SetWindowPosCalls);
        Assert.Equal(2, notifications.Count);

        // Switch back to Laptop Only -> restores Laptop Only layout & gaps without moving windows
        platform.SetMonitors([Laptop120()]);
        vm.OnDisplayTopologyChanged();
        Assert.Equal(DisplayTopologyKind.LaptopOnly, vm.DisplayProfileManager.ActiveProfile!.TopologyKind);
        Assert.Equal(BuiltInLayouts.Split50.Id, vm.SelectedLayout!.Id);
        Assert.Equal(8, vm.OuterGapDip);
        Assert.Equal(0, winState.SetWindowPosCalls);
    }

    [Fact]
    public async Task DisplayChangeCoordinatorCoalescesBurstsAndIgnoresTransientZeroMonitorState()
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors([Laptop120()]);

        int beforeCalls = 0;
        var settled = new List<DisplayTopologySnapshot>();
        using var coord = new DisplayChangeCoordinator(
            platform,
            s => settled.Add(s),
            () => beforeCalls++,
            debounceMs: 60);

        // Burst of 5 rapid events (Win+P / hotplug storm)
        platform.SetMonitors([Laptop120(), External60()]);
        for (int i = 0; i < 5; i++)
            coord.NotifyDisplayEvent($"Burst{i}");

        Assert.Equal(5, beforeCalls);
        await Task.Delay(180, TestContext.Current.CancellationToken);
        Assert.Single(settled);
        Assert.Equal(DisplayTopologyKind.Extended, settled[0].Kind);

        // Transient 0-monitor state (lid close / display sleep) must NOT emit a broken snapshot
        platform.SetMonitors(Array.Empty<MonitorInfo>());
        DisplayTopologySnapshot emptySnap = coord.FlushNowForTest();
        Assert.Empty(emptySnap.ActiveMonitors);
        Assert.Single(settled);
    }

    [Fact]
    public async Task MixedRefreshRateMonitorsAnimateAtIndependentCadencesWithoutForcingSameRate()
    {
        var platform = new FakeWindowPlatform();
        MonitorInfo mon120 = Laptop120(@"\\.\DISPLAY1", true);
        MonitorInfo mon60 = External60(@"\\.\DISPLAY2", 1920, false);
        platform.SetMonitors([mon120, mon60]);

        var id120 = new WindowIdentity(901, 9001, 1, 100);
        var id60 = new WindowIdentity(902, 9002, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id120,
            MonitorId = mon120.Id,
            NativeBounds = new PhysicalRect(20, 20, 620, 520),
            Placement = new RawWindowPlacement(0, NativeConstants.SwShowNormal, -1, -1, -1, -1, 20, 20, 620, 520)
        });
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id60,
            MonitorId = mon60.Id,
            NativeBounds = new PhysicalRect(1940, 20, 2540, 520),
            Placement = new RawWindowPlacement(0, NativeConstants.SwShowNormal, -1, -1, -1, -1, 1940, 20, 2540, 520)
        });

        var pacer = new MixedHzVirtualPacer();
        var recorder = new MixedHzRecorderPlatform(platform, pacer);
        var service = new WindowPlacementService(
            recorder,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 150),
            pacer: pacer);

        var target120 = new PhysicalRect(14, 14, 1900, 1138);
        var target60 = new PhysicalRect(1934, 14, 4466, 1386);
        BatchPlacementResult batch = await service.ApplyBatchAsync(
            [
                new WindowPlacementRequest(id120, target120, mon120.Id),
                new WindowPlacementRequest(id60, target60, mon60.Id)
            ],
            TestContext.Current.CancellationToken);

        Assert.All(batch.Outcomes, o => Assert.Equal(PlacementStatus.ExactSuccess, o.Status));

        // 120 Hz monitor (~8.33 ms) should receive roughly twice as many animated updates as 60 Hz monitor (~16.67 ms)
        int updates120 = recorder.UpdateTimesByHandle[id120.Handle].Count;
        int updates60 = recorder.UpdateTimesByHandle[id60.Handle].Count;
        Assert.True(updates120 > updates60, $"Expected 120 Hz updates ({updates120}) > 60 Hz updates ({updates60})");

        UndoTransactionResult? undo = await service.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(undo);
        Assert.All(undo.Outcomes, o => Assert.Equal(PlacementStatus.ExactSuccess, o.Status));
    }

    [Fact]
    public async Task SettingsStorePersistsV2ProfilesAndMigratesV1Safely()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SnapSpace.S10Test.{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            string settingsPath = Path.Combine(tempDir, "settings.json");

            // Write a v1 settings file
            await File.WriteAllTextAsync(settingsPath, """
                {
                  "schemaVersion": 1,
                  "themeMode": "Light",
                  "outerGapDip": 16,
                  "innerGapDip": 10,
                  "selectedLayoutId": "builtin.three-columns",
                  "preferredLayoutByMonitor": { "\\\\.\\DISPLAY1": "builtin.four-grid" }
                }
                """, TestContext.Current.CancellationToken);

            var store = new SettingsStore(tempDir);
            SettingsLoadResult loaded = await store.LoadAsync(TestContext.Current.CancellationToken);
            Assert.Equal(SettingsLoadStatus.Loaded, loaded.Status);
            Assert.Equal(AppSettings.CurrentSchemaVersion, loaded.Settings.SchemaVersion);
            Assert.Equal("Light", loaded.Settings.ThemeMode);
            Assert.Equal(16, loaded.Settings.OuterGapDip);

            // Apply to MainViewModel, customize profile, save, and reload
            var platform = new FakeWindowPlatform();
            platform.SetMonitors([Laptop120()]);
            var vm = new MainViewModel(platform, store);
            vm.ApplyLoadedSettings(loaded);
            vm.OuterGapDip = 22;
            await vm.SaveSettingsNowAsync();

            SettingsLoadResult reloaded = await store.LoadAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, reloaded.Settings.SchemaVersion);
            Assert.NotEmpty(reloaded.Settings.DisplayProfiles);
            string json = await File.ReadAllTextAsync(settingsPath, TestContext.Current.CancellationToken);
            Assert.DoesNotContain("hwnd", json, StringComparison.OrdinalIgnoreCase);

            // Future schema v3+ write protection still intact
            await File.WriteAllTextAsync(settingsPath, """{ "schemaVersion": 99 }""", TestContext.Current.CancellationToken);
            SettingsLoadResult newer = await store.LoadAsync(TestContext.Current.CancellationToken);
            Assert.Equal(SettingsLoadStatus.NewerSchemaVersion, newer.Status);
            Assert.True(newer.IsWriteProtectedForNewerSchema);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Win32WindowPlatformReadsValidMonitorMetadataReadOnly()
    {
        var platform = new Win32WindowPlatform();
        IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
        Assert.NotEmpty(monitors);

        foreach (MonitorInfo m in monitors)
        {
            Assert.False(string.IsNullOrWhiteSpace(m.EffectiveStableId));
            Assert.InRange(m.RefreshRateHz, 24.0, 480.0);
            Assert.True(m.MonitorBounds.IsValid);
            Assert.True(m.WorkArea.IsValid);
        }
    }
}
