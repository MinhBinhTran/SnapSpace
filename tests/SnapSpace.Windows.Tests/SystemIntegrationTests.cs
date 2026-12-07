using System.IO;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Settings;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Storage;
using SnapSpace.Windows.Integration;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class SystemIntegrationTests
{
    private sealed class FakeStartupRegistryBackend : IStartupRegistryBackend
    {
        public Dictionary<string, string> Values { get; } = new()
        {
            ["UnrelatedApp"] = "\"C:\\Other\\App.exe\""
        };

        public string? GetValue(string valueName) =>
            Values.TryGetValue(valueName, out string? v) ? v : null;

        public void SetValue(string valueName, string value) => Values[valueName] = value;

        public void DeleteValue(string valueName) => Values.Remove(valueName);
    }

    [Fact]
    public async Task SettingsStoreRoundTripsAndRecoversFromCorruptOrNewerSchema()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SnapSpaceTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);
            var ct = TestContext.Current.CancellationToken;

            SettingsLoadResult missing = await store.LoadAsync(ct);
            Assert.Equal(SettingsLoadStatus.DefaultCreated, missing.Status);

            var custom = AppSettings.CreateDefault();
            custom.OuterGapDip = 22;
            custom.ThemeMode = "Light";
            custom.CloseToTray = false;

            SettingsSaveResult save1 = await store.SaveAsync(custom, ct);
            Assert.True(save1.Succeeded);

            // Second save creates .bak via File.Replace.
            custom.InnerGapDip = 18;
            SettingsSaveResult save2 = await store.SaveAsync(custom, ct);
            Assert.True(save2.Succeeded);
            Assert.True(File.Exists(Path.Combine(tempDir, "settings.json.bak")));

            SettingsLoadResult reloaded = await store.LoadAsync(ct);
            Assert.Equal(SettingsLoadStatus.Loaded, reloaded.Status);
            Assert.Equal(22, reloaded.Settings.OuterGapDip);
            Assert.Equal(18, reloaded.Settings.InnerGapDip);
            Assert.Equal("Light", reloaded.Settings.ThemeMode);
            Assert.False(reloaded.Settings.CloseToTray);

            // Corrupt main settings -> preserves corrupt copy & recovers from .bak.
            await File.WriteAllTextAsync(store.SettingsFilePath, "{ invalid json !!!", ct);
            SettingsLoadResult recovered = await store.LoadAsync(ct);
            Assert.Equal(SettingsLoadStatus.RecoveredFromBackup, recovered.Status);
            Assert.NotEmpty(Directory.GetFiles(tempDir, "settings.corrupt.*.json"));

            // Higher schema version -> write-protected, must not overwrite!
            await File.WriteAllTextAsync(store.SettingsFilePath, "{\"schemaVersion\":99,\"outerGapDip\":50}", ct);
            SettingsLoadResult newer = await store.LoadAsync(ct);
            Assert.Equal(SettingsLoadStatus.NewerSchemaVersion, newer.Status);
            Assert.True(newer.IsWriteProtectedForNewerSchema);
            SettingsSaveResult blockedSave = await store.SaveAsync(AppSettings.CreateDefault(), ct);
            Assert.False(blockedSave.Succeeded);
            Assert.Contains("99", await File.ReadAllTextAsync(store.SettingsFilePath, ct));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SettingsStorePreservesValidFileWhenReadOnly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SnapSpaceTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);
            var ct = TestContext.Current.CancellationToken;
            var initial = AppSettings.CreateDefault();
            initial.OuterGapDip = 16;
            Assert.True((await store.SaveAsync(initial, ct)).Succeeded);

            File.SetAttributes(store.SettingsFilePath, FileAttributes.ReadOnly);
            try
            {
                var updated = AppSettings.CreateDefault();
                updated.OuterGapDip = 30;
                SettingsSaveResult failed = await store.SaveAsync(updated, ct);
                Assert.False(failed.Succeeded);

                SettingsLoadResult check = await store.LoadAsync(ct);
                Assert.Equal(16, check.Settings.OuterGapDip);
            }
            finally
            {
                File.SetAttributes(store.SettingsFilePath, FileAttributes.Normal);
            }
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SingleInstanceSignalsPrimaryOnSecondAttempt()
    {
        string appId = $"SnapSpace.ActivationTest.{Guid.NewGuid():N}";
        using var signaled = new ManualResetEventSlim(false);

        await Task.Run(() =>
        {
            using SingleInstance? primary = SingleInstance.TryAcquire(appId);
            Assert.NotNull(primary);
            primary.ActivationRequested += (_, _) => signaled.Set();

            SingleInstance? secondary = Task.Factory.StartNew(
                () => SingleInstance.TryAcquire(appId),
                TestContext.Current.CancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default).GetAwaiter().GetResult();
            Assert.Null(secondary);

            Assert.True(signaled.Wait(TimeSpan.FromSeconds(2)));
        }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void StartupRegistrationQuotesSpacesAndLeavesUnrelatedEntriesUntouched()
    {
        var backend = new FakeStartupRegistryBackend();
        var service = new StartupRegistrationService(backend);

        Assert.False(service.IsEnabled());
        service.Enable(@"C:\Program Files\Snap Space\SnapSpace.App.exe", startMinimized: true);

        Assert.True(service.IsEnabled());
        Assert.Equal(
            "\"C:\\Program Files\\Snap Space\\SnapSpace.App.exe\" --minimized",
            backend.Values[StartupRegistrationService.ValueName]);

        service.Disable();
        Assert.False(service.IsEnabled());
        Assert.True(backend.Values.ContainsKey("UnrelatedApp"));
    }

    [Fact]
    public async Task BoundedAnimationRespectsReducedMotionAndRecordsSingleUndoSnapshot()
    {
        var platform = new FakeWindowPlatform();
        var id = new WindowIdentity(701, 2001, 1, 100);
        var state = new FakeWindowState { Identity = id };
        platform.AddOrUpdateWindow(state);

        var placement = new WindowPlacementService(
            platform,
            options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1, EnableAnimations: true, AnimationDurationMs: 120));

        var ct = TestContext.Current.CancellationToken;

        // With system animations disabled (reduced motion) -> single instant SetWindowPos!
        platform.SystemAnimationEnabled = false;
        BatchPlacementResult instant = await placement.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(14, 14, 1200, 1000))],
            ct);
        Assert.Equal(PlacementStatus.ExactSuccess, instant.Outcomes[0].Status);
        Assert.Equal(1, state.SetWindowPosCalls);

        // With system animations enabled -> multiple frames + exact final placement + still 1 Undo transaction!
        platform.SystemAnimationEnabled = true;
        BatchPlacementResult animated = await placement.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(1212, 14, 2546, 1000))],
            ct);
        Assert.Equal(PlacementStatus.ExactSuccess, animated.Outcomes[0].Status);
        Assert.True(state.SetWindowPosCalls > 2);
        Assert.Equal(2, placement.UndoHistory.Count);
    }
}
