using SnapSpace.Core.Geometry;
using SnapSpace.Core.Interaction;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Interaction;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class QuickSnapTests
{
    private sealed class FakeHotkeyPlatform : IHotkeyPlatform
    {
        public Dictionary<int, (uint Mods, uint Vk)> Registered { get; } = new();
        public HashSet<(uint Mods, uint Vk)> ConflictKeys { get; } = new();
        public int UnregisterCalls { get; private set; }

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

        public bool UnregisterHotKey(long windowHandle, int id)
        {
            UnregisterCalls++;
            return Registered.Remove(id);
        }
    }

    [Fact]
    public void RegistersDispatchesAndRecoversPreviousHotkeyOnConflict()
    {
        var hotkeyPlatform = new FakeHotkeyPlatform();
        using var service = new GlobalHotkeyService(hotkeyPlatform);

        var pressed = new List<HotkeyAction>();
        service.HotkeyPressed += (_, action) => pressed.Add(action);

        IReadOnlyList<HotkeyRegistrationResult> initial = service.RegisterAll(12345, HotkeyDefaults.All);
        Assert.Equal(4, initial.Count);
        Assert.All(initial, r => Assert.True(r.Succeeded));

        Assert.True(service.HandleHotkeyMessage(1001));
        Assert.Single(pressed);
        Assert.Equal(HotkeyAction.QuickLayout, pressed[0]);

        // Simulate external conflict on Ctrl+Alt+K (0x4B) -> must restore Ctrl+Alt+Space!
        hotkeyPlatform.ConflictKeys.Add(((uint)(HotkeyModifiers.Control | HotkeyModifiers.Alt), 0x4B));
        HotkeyRegistrationResult conflictResult = service.UpdateHotkey(
            HotkeyAction.QuickLayout,
            new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x4B));

        Assert.False(conflictResult.Succeeded);
        Assert.True(conflictResult.ConflictDetected);
        Assert.Equal(HotkeyDefaults.QuickLayout, service.RegisteredGestures[HotkeyAction.QuickLayout]);

        service.Dispose();
        Assert.Empty(hotkeyPlatform.Registered);
        Assert.True(hotkeyPlatform.UnregisterCalls >= 4);
    }

    [Fact]
    public async Task ForegroundSnapTargetsLeftAndRightZonesAndSupportsUndo()
    {
        var platform = new FakeWindowPlatform();
        var discovery = new WindowDiscoveryService(platform);
        var placement = new WindowPlacementService(platform, discovery, new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1));
        var layoutApp = new LayoutApplicationService(placement);
        var fgSnap = new ForegroundSnapService(platform, discovery, layoutApp);

        var id = new WindowIdentity(601, 2001, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id });
        platform.ForegroundWindowHandle = id.Handle;

        var ct = TestContext.Current.CancellationToken;
        ForegroundSnapResult left = await fgSnap.SnapForegroundAsync(
            id.Handle,
            BuiltInLayouts.Split67,
            GapSettings.Default,
            snapRight: false,
            allowRestoreMaximized: false,
            cancellationToken: ct);

        Assert.True(left.Succeeded);
        Assert.True(placement.CanUndo);

        ForegroundSnapResult right = await fgSnap.SnapForegroundAsync(
            id.Handle,
            BuiltInLayouts.Split67,
            GapSettings.Default,
            snapRight: true,
            allowRestoreMaximized: false,
            cancellationToken: ct);

        Assert.True(right.Succeeded);
        await placement.UndoLastAsync(ct);
    }

    [Fact]
    public void DragMonitorLifecycleStartsStopsAndDisposesCleanly()
    {
        var platform = new FakeWindowPlatform();
        var discovery = new WindowDiscoveryService(platform);
        var placement = new WindowPlacementService(platform, discovery);

        using var monitor = new DragMoveMonitorService(
            platform,
            discovery,
            placement,
            () => (BuiltInLayouts.Split67, GapSettings.Default),
            _ => { });

        for (int i = 0; i < 3; i++)
        {
            Assert.True(monitor.Start());
            Assert.True(monitor.IsRunning);
            monitor.Stop();
            Assert.False(monitor.IsRunning);
        }
    }
}
