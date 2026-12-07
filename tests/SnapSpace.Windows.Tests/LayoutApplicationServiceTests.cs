using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class LayoutApplicationServiceTests
{
    [Fact]
    public async Task HandlesFewerAndMoreWindowsThanZonesAndRejectsDuplicates()
    {
        var platform = new FakeWindowPlatform();
        var placement = new WindowPlacementService(platform, options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1));
        var appService = new LayoutApplicationService(placement);
        var discovery = new WindowDiscoveryService(platform);

        var id1 = new WindowIdentity(201, 3001, 1, 100);
        var id2 = new WindowIdentity(202, 3002, 1, 100);
        var id3 = new WindowIdentity(203, 3003, 1, 100);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1, ZOrder = 0 });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, ZOrder = 1 });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id3, ZOrder = 2 });

        IReadOnlyList<WindowCandidate> eligible = discovery.GetEligibleWindows();
        AutoAssignResult auto = LayoutApplicationService.BuildDefaultAssignments(eligible, 2);
        Assert.Equal(2, auto.Assignments.Count);
        Assert.Equal(1, auto.OverflowWindowCount);

        MonitorInfo monitor = platform.EnumerateMonitors()[0];
        var ct = TestContext.Current.CancellationToken;

        // Duplicate window across two zones must be rejected before moving anything.
        LayoutApplicationResult duplicate = await appService.ApplyLayoutAsync(
            monitor,
            BuiltInLayouts.Split67,
            GapSettings.Default,
            [new ZoneWindowAssignment(0, id1), new ZoneWindowAssignment(1, id1)],
            cancellationToken: ct);
        Assert.False(duplicate.ValidationSucceeded);
        Assert.Null(duplicate.PlacementResult);

        // Fewer windows than zones (1 window into 3-zone layout) leaves remaining zones empty & id2/id3 untouched.
        PhysicalRect untouchedBounds2 = platform.InspectWindow(id2.Handle)!.NativeBounds;
        LayoutApplicationResult partialApply = await appService.ApplyLayoutAsync(
            monitor,
            BuiltInLayouts.MainAndTwo,
            GapSettings.Default,
            [new ZoneWindowAssignment(0, id1)],
            cancellationToken: ct);

        Assert.True(partialApply.ValidationSucceeded);
        Assert.NotNull(partialApply.PlacementResult);
        Assert.Single(partialApply.PlacementResult.Outcomes);
        Assert.Equal(PlacementStatus.ExactSuccess, partialApply.PlacementResult.Outcomes[0].Status);
        Assert.Equal(untouchedBounds2, platform.InspectWindow(id2.Handle)!.NativeBounds);

        await placement.UndoLastAsync(ct);
    }
}
