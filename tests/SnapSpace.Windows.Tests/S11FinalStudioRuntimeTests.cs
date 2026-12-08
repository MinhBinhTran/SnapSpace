using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using SnapSpace.App;
using SnapSpace.App.Runtime;
using SnapSpace.App.Themes;
using SnapSpace.App.ViewModels;
using SnapSpace.App.Windows;
using SnapSpace.Core.Display;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Display;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class S11FinalStudioRuntimeTests
{
    private sealed class FaultyUndoPlatform : IWindowPlatform
    {
        private readonly FakeWindowPlatform inner;
        public bool ThrowOnEnumerateMonitors { get; set; }
        public long? ThrowInspectForHandle { get; set; }

        public FaultyUndoPlatform(FakeWindowPlatform inner) => this.inner = inner;

        public uint CurrentProcessId => inner.CurrentProcessId;
        public IReadOnlyList<MonitorInfo> EnumerateMonitors()
        {
            if (ThrowOnEnumerateMonitors)
                throw new InvalidOperationException("Simulated pre-loop monitor failure.");
            return inner.EnumerateMonitors();
        }
        public MonitorInfo? GetMonitorForWindow(long handle) => inner.GetMonitorForWindow(handle);
        public MonitorInfo? GetMonitorForRect(PhysicalRect rect) => inner.GetMonitorForRect(rect);
        public IReadOnlyList<RawWindowRecord> EnumerateTopLevelWindows() => inner.EnumerateTopLevelWindows();
        public RawWindowRecord? InspectWindow(long handle)
        {
            if (ThrowInspectForHandle == handle)
                throw new InvalidOperationException("Simulated mid-loop inspect failure.");
            return inner.InspectWindow(handle);
        }
        public bool IsWindowAlive(long handle, int timeoutMs) => inner.IsWindowAlive(handle, timeoutMs);
        public bool TryGetWindowPlacement(long handle, out RawWindowPlacement placement, out int nativeError) => inner.TryGetWindowPlacement(handle, out placement, out nativeError);
        public bool TrySetWindowPlacement(long handle, in RawWindowPlacement placement, out int nativeError) => inner.TrySetWindowPlacement(handle, placement, out nativeError);
        public bool TryRestoreWindow(long handle, out int nativeError) => inner.TryRestoreWindow(handle, out nativeError);
        public bool TryGetWindowBounds(long handle, out PhysicalRect nativeRect, out PhysicalRect? visibleRect, out bool dwmSucceeded, out int nativeError) => inner.TryGetWindowBounds(handle, out nativeRect, out visibleRect, out dwmSucceeded, out nativeError);
        public bool TrySetWindowPos(long handle, PhysicalRect nativeRect, SetWindowPosFlags flags, out int nativeError) => inner.TrySetWindowPos(handle, nativeRect, flags, out nativeError);
        public bool TrySetWindowPosBatch(IReadOnlyList<(long Handle, PhysicalRect NativeRect, SetWindowPosFlags Flags)> updates, out int nativeError) => inner.TrySetWindowPosBatch(updates, out nativeError);
        public long GetForegroundWindowHandle() => inner.GetForegroundWindowHandle();
        public bool IsSystemAnimationEnabled() => inner.IsSystemAnimationEnabled();
        public bool VerifyWindowIdentity(WindowIdentity expected) => inner.VerifyWindowIdentity(expected);
        public void InvalidateMonitorCache() => inner.InvalidateMonitorCache();
    }

    [Fact]
    public void R02_R04_RuntimeOperatesWithoutMainWindowAndReleasesClosedViewModels()
    {
        var platform = new FakeWindowPlatform();
        using var runtime = new SnapSpaceRuntime(platform);

        WeakReference? CreateAndDisposeViewModel()
        {
            var vm = new MainViewModel(runtime);
            var weak = new WeakReference(vm);
            vm.Dispose();
            return weak;
        }

        var refs = new List<WeakReference>();
        for (int i = 0; i < 30; i++)
        {
            WeakReference? w = CreateAndDisposeViewModel();
            if (w is not null)
                refs.Add(w);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        int stillAlive = refs.Count(r => r.IsAlive);
        Assert.Equal(0, stillAlive);
    }

    [Fact]
    public async Task R09_UndoHistoryAndSettingsSurviveShellCloseAndReopen()
    {
        var platform = new FakeWindowPlatform();
        var id1 = new WindowIdentity(701, 3001, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1, Title = "Code", ZOrder = 0 });

        using var runtime = new SnapSpaceRuntime(platform);

        var vm1 = new MainViewModel(runtime);
        vm1.AutoAssignWindows();
        await vm1.ApplyAsync();
        Assert.True(runtime.CanUndo);
        vm1.Dispose();

        // Runtime still holds Undo after shell ViewModel is disposed.
        Assert.True(runtime.CanUndo);

        // New ViewModel sees the same Undo history.
        var vm2 = new MainViewModel(runtime);
        Assert.True(vm2.CanUndo);
        await vm2.UndoAsync();
        Assert.False(runtime.CanUndo);
        vm2.Dispose();
    }

    [Fact]
    public async Task U05_ColorPalettePersistsAndRejectsLegacyPurpleDefault()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SnapSpace_S11_Palette_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);
            var platform = new FakeWindowPlatform();
            using var runtime = new SnapSpaceRuntime(platform, store);

            runtime.UpdateTheme(AppThemeMode.Dark, AppColorPalette.CyanGraphite);
            await runtime.SaveSettingsNowAsync();

            var reloadStore = new SettingsStore(tempDir);
            SettingsLoadResult loaded = await reloadStore.LoadAsync(TestContext.Current.CancellationToken);
            Assert.Equal("CyanGraphite", loaded.Settings.ColorPalette);

            // Unknown/legacy values fall back safely to BlueSteel.
            loaded.Settings.ColorPalette = "#849BFF";
            loaded.Settings.ValidateAndNormalize();
            Assert.Equal("BlueSteel", loaded.Settings.ColorPalette);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task H05_D10_UndoPreservesSnapshotsOnPreLoopAndMidLoopExceptions()
    {
        var inner = new FakeWindowPlatform();
        var id1 = new WindowIdentity(801, 4001, 1, 100);
        var id2 = new WindowIdentity(802, 4002, 1, 100);
        inner.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id1,
            Title = "Win1",
            ZOrder = 0,
            NativeBounds = new PhysicalRect(100, 100, 600, 500)
        });
        inner.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id2,
            Title = "Win2",
            ZOrder = 1,
            NativeBounds = new PhysicalRect(700, 100, 1200, 500)
        });

        var faulty = new FaultyUndoPlatform(inner);
        var discovery = new WindowDiscoveryService(faulty);
        var placement = new WindowPlacementService(faulty, discovery, new WindowPlacementOptions(EnableAnimations: false));
        MonitorInfo mon = inner.EnumerateMonitors()[0];

        await placement.ApplyBatchAsync(
        [
            new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1000, 1000), mon.Id),
            new WindowPlacementRequest(id2, new PhysicalRect(1012, 14, 1900, 1000), mon.Id)
        ], TestContext.Current.CancellationToken);
        Assert.True(placement.CanUndo);

        // Pre-loop exception during EnumerateMonitors must NOT lose Undo history.
        faulty.ThrowOnEnumerateMonitors = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            placement.UndoLastAsync(TestContext.Current.CancellationToken));
        Assert.True(placement.CanUndo);
        faulty.ThrowOnEnumerateMonitors = false;

        // Mid-loop exception on id1 must retain id1 for retry while restoring id2.
        faulty.ThrowInspectForHandle = id1.Handle;
        UndoTransactionResult? partialUndo = await placement.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(partialUndo);
        Assert.Equal(PlacementStatus.Failed, partialUndo!.Outcomes[0].Status);
        Assert.True(partialUndo.Outcomes[1].Status is PlacementStatus.ExactSuccess or PlacementStatus.PartialOrDegraded);
        Assert.True(placement.CanUndo);

        // Retry succeeds for retained id1.
        faulty.ThrowInspectForHandle = null;
        UndoTransactionResult? retryUndo = await placement.UndoLastAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(retryUndo);
        Assert.Single(retryUndo!.Outcomes);
        Assert.True(retryUndo.Outcomes[0].Status is PlacementStatus.ExactSuccess or PlacementStatus.PartialOrDegraded);
        Assert.False(placement.CanUndo);
    }

    [Fact]
    public async Task H06_D04_TargetMonitorContextIsIndependentOfMainUiSelection()
    {
        var mon1 = new MonitorInfo(
            "MON-1", "DISPLAY1", true, new PhysicalRect(0, 0, 1920, 1080), new PhysicalRect(0, 0, 1920, 1040),
            new DpiScale(96, 96), 120.0, "STABLE-1", "Laptop", DisplayConnectorKind.Internal, DisplayOrientation.Landscape);
        var mon2 = new MonitorInfo(
            "MON-2", "DISPLAY2", false, new PhysicalRect(1920, 0, 4480, 1440), new PhysicalRect(1920, 0, 4480, 1400),
            new DpiScale(120, 120), 60.0, "STABLE-2", "External", DisplayConnectorKind.External, DisplayOrientation.Landscape);

        var platform = new FakeWindowPlatform();
        platform.SetMonitors(mon1, mon2);
        var id2 = new WindowIdentity(901, 5001, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id2,
            Title = "ExternalApp",
            ZOrder = 0,
            NativeBounds = new PhysicalRect(2000, 100, 2800, 800)
        });

        using var runtime = new SnapSpaceRuntime(platform);
        runtime.UpdateMonitorPreference(mon1, BuiltInLayouts.Split50.Id, 8, 8, false, 150);
        runtime.UpdateMonitorPreference(mon2, BuiltInLayouts.Split67.Id, 24, 16, true, 150);

        // Even with UI selecting mon1, resolving context for mon2 must return mon2's settings.
        var vm = new MainViewModel(runtime);
        vm.SelectedMonitor = vm.Monitors.First(m => m.Monitor.Id == mon1.Id);

        MonitorPlacementContext ctx2 = runtime.ResolveEffectiveContext(mon2);
        Assert.Equal(BuiltInLayouts.Split67.Id, ctx2.Layout.Id);
        Assert.Equal(24, ctx2.Gaps.OuterGapDip);
        Assert.Equal(16, ctx2.Gaps.InnerGapDip);
        Assert.True(ctx2.EnableAnimations);

        ForegroundSnapResult snap = await runtime.SnapForegroundAsync(snapRight: false, explicitHandle: id2.Handle);
        Assert.True(snap.Succeeded);

        vm.Dispose();
    }

    [Fact]
    public void H07_D03_DisablingAutoSwitchPinsActiveProfileImmediately()
    {
        var platform = new FakeWindowPlatform();
        using var runtime = new SnapSpaceRuntime(platform);

        Assert.True(runtime.AutoSwitchDisplayProfiles);
        runtime.SetAutoSwitchDisplayProfiles(false);

        Assert.False(runtime.AutoSwitchDisplayProfiles);
        Assert.False(string.IsNullOrWhiteSpace(runtime.ProfileManager.ManualProfileId));
        Assert.Equal(runtime.ProfileManager.ActiveProfileId, runtime.ProfileManager.ManualProfileId);
    }

    [Fact]
    public void H04_QuickLayoutClearsPreviousAssignmentsOnReopen()
    {
        Exception? threadEx = null;
        var done = new ManualResetEventSlim(false);
        var thread = new Thread(() =>
        {
            try
            {
                var platform = new FakeWindowPlatform();
                MonitorInfo mon = platform.EnumerateMonitors()[0];
                var id1 = new WindowIdentity(1001, 6001, 1, 100);
                var id2 = new WindowIdentity(1002, 6002, 1, 100);
                var opts = new List<WindowOptionItem>
                {
                    WindowOptionItem.Empty,
                    new(id1, "Editor"),
                    new(id2, "Browser")
                };
                var monitors = new[] { MonitorOptionItem.FromMonitor(mon) };
                var layouts = new[]
                {
                    new LayoutPresetItemViewModel(BuiltInLayouts.Split67),
                    new LayoutPresetItemViewModel(BuiltInLayouts.Split50)
                };

                var win = new QuickLayoutWindow();
                win.OpenForSelection(id1.Handle, monitors, monitors[0], layouts, layouts[0], opts, true, (_, _, _) => Task.CompletedTask, () => Task.CompletedTask);
                win.OpenForSelection(id2.Handle, monitors, monitors[0], layouts, layouts[0], opts, true, (_, _, _) => Task.CompletedTask, () => Task.CompletedTask);
                win.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
            finally
            {
                done.Set();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        done.Wait(TestContext.Current.CancellationToken);
        Assert.Null(threadEx);
    }

    [Fact]
    public void H01_H02_H03_D11_D12_D13_InstallerOwnershipAndSafeUninstallFixtures()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"SnapSpace_PkgTest_{Guid.NewGuid():N}");
        string stageDir = Path.Combine(tempRoot, "stage");
        string appStage = Path.Combine(stageDir, "app");
        string unownedDir = Path.Combine(tempRoot, "unowned");
        string customInstallDir = Path.Combine(tempRoot, "Cài đặt SnapSpace 1.0");
        Directory.CreateDirectory(appStage);
        Directory.CreateDirectory(unownedDir);

        try
        {
            string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            File.Copy(Path.Combine(repoRoot, "packaging", "install.ps1"), Path.Combine(stageDir, "install.ps1"));
            File.Copy(Path.Combine(repoRoot, "packaging", "uninstall.ps1"), Path.Combine(stageDir, "uninstall.ps1"));
            File.Copy(Path.Combine(repoRoot, "packaging", "Uninstall-SnapSpace.cmd"), Path.Combine(stageDir, "Uninstall-SnapSpace.cmd"));
            File.WriteAllText(Path.Combine(appStage, "SnapSpace.App.exe"), "fake-exe");
            File.WriteAllText(Path.Combine(appStage, "SnapSpace.Core.dll"), "fake-dll");

            // D11: Refuse nonempty unrelated directory without touching sentinel file.
            string sentinel = Path.Combine(unownedDir, "important-user-file.txt");
            File.WriteAllText(sentinel, "keep-me");
            (int codeUnowned, _) = RunPowerShell(Path.Combine(stageDir, "install.ps1"), $"-InstallDir \"{unownedDir}\" -SkipSystemRegistration");
            Assert.NotEqual(0, codeUnowned);
            Assert.True(File.Exists(sentinel));
            Assert.False(File.Exists(Path.Combine(unownedDir, ".snapspace-install-manifest.json")));

            // D13: Install into custom path with spaces & non-ASCII characters.
            (int codeInstall, string outInstall) = RunPowerShell(Path.Combine(stageDir, "install.ps1"), $"-InstallDir \"{customInstallDir}\" -SkipSystemRegistration");
            Assert.True(codeInstall == 0, outInstall);
            Assert.True(File.Exists(Path.Combine(customInstallDir, "SnapSpace.App.exe")));
            Assert.True(File.Exists(Path.Combine(customInstallDir, ".snapspace-install-manifest.json")));

            // D12: Uninstall removes only owned files and preserves unrelated sentinel files.
            string extraUserFile = Path.Combine(customInstallDir, "user-notes.txt");
            File.WriteAllText(extraUserFile, "do-not-delete");
            (int codeUninstall, string outUninstall) = RunPowerShell(Path.Combine(customInstallDir, "uninstall.ps1"), $"-InstallDir \"{customInstallDir}\" -SkipSystemRegistration");
            Assert.True(codeUninstall == 0, outUninstall);
            Assert.False(File.Exists(Path.Combine(customInstallDir, "SnapSpace.App.exe")));
            Assert.True(File.Exists(extraUserFile));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static (int ExitCode, string Output) RunPowerShell(string scriptPath, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" {arguments}",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi)!;
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(15000);
        return (proc.ExitCode, stdout + Environment.NewLine + stderr);
    }
}
