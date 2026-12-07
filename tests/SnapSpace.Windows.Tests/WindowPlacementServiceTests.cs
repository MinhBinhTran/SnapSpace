using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class WindowPlacementServiceTests
{
    private static WindowPlacementService CreateService(FakeWindowPlatform platform) =>
        new(platform, options: new WindowPlacementOptions(SettleDelayMs: 0, MaxSettleChecks: 1));

    [Fact]
    public async Task RejectsIdentityMismatchAndPreservesExistingUndoHistory()
    {
        var platform = new FakeWindowPlatform();
        var service = CreateService(platform);

        var id1 = new WindowIdentity(101, 2001, 1, 500);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1 });

        var ct = TestContext.Current.CancellationToken;
        var initial = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1702, 1386))],
            ct);
        Assert.True(initial.UndoSnapshotRecorded);
        Assert.True(service.CanUndo);

        var staleIdentity = id1 with { ProcessCreationTimeUtcFileTime = 999 };
        var mismatch = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(staleIdentity, new PhysicalRect(14, 14, 1000, 1000))],
            ct);

        Assert.Single(mismatch.Outcomes);
        Assert.Equal(PlacementStatus.Skipped, mismatch.Outcomes[0].Status);
        Assert.Equal(PlacementReasonCode.InvalidIdentity, mismatch.Outcomes[0].ReasonCode);
        Assert.False(mismatch.UndoSnapshotRecorded);
        Assert.Equal(1, service.UndoHistory.Count);
    }

    [Fact]
    public async Task RejectsTargetOutsideWorkAreaIncludingNegativeCoordinates()
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors(
            new MonitorInfo(
                @"\\.\DISPLAY2",
                @"\\.\DISPLAY2",
                false,
                new PhysicalRect(-1920, 0, 0, 1080),
                new PhysicalRect(-1920, 40, 0, 1080),
                new DpiScale(144, 144)));
        var service = CreateService(platform);

        var id = new WindowIdentity(102, 2002, 1, 500);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id, MonitorId = @"\\.\DISPLAY2" });

        var ct = TestContext.Current.CancellationToken;
        var outOfBounds = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(-1900, 10, -20, 1060), @"\\.\DISPLAY2")],
            ct);

        Assert.Equal(PlacementStatus.Failed, outOfBounds.Outcomes[0].Status);
        Assert.Equal(PlacementReasonCode.InvalidGeometry, outOfBounds.Outcomes[0].ReasonCode);

        var inside = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(-1899, 61, -21, 1059), @"\\.\DISPLAY2")],
            ct);

        Assert.Equal(PlacementStatus.ExactSuccess, inside.Outcomes[0].Status);
        Assert.Equal(0, inside.Outcomes[0].MaxEdgeDeviationPx);
    }

    [Fact]
    public async Task PerformsAtMostOneConditionalCorrectionOnCrossDpiBorderChange()
    {
        var platform = new FakeWindowPlatform();
        platform.SetMonitors(
            new MonitorInfo(
                @"\\.\DISPLAY1",
                @"\\.\DISPLAY1",
                true,
                new PhysicalRect(0, 0, 1920, 1080),
                new PhysicalRect(0, 0, 1920, 1040),
                new DpiScale(96, 96)),
            new MonitorInfo(
                @"\\.\DISPLAY2",
                @"\\.\DISPLAY2",
                false,
                new PhysicalRect(1920, 0, 3840, 1080),
                new PhysicalRect(1920, 0, 3840, 1040),
                new DpiScale(144, 144)));

        var service = CreateService(platform);
        var id = new WindowIdentity(103, 2003, 1, 500);
        var state = new FakeWindowState
        {
            Identity = id,
            MonitorId = @"\\.\DISPLAY1",
            NativeBounds = new PhysicalRect(92, 100, 908, 708),
            Offsets = new FrameOffsets(8, 0, 8, 8),
            OffsetsForMonitor = rect => rect.Left >= 1920
                ? new FrameOffsets(12, 0, 12, 12)
                : new FrameOffsets(8, 0, 8, 8)
        };
        platform.AddOrUpdateWindow(state);

        var target = new PhysicalRect(1941, 21, 3000, 1019);
        var result = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, target, @"\\.\DISPLAY2")],
            TestContext.Current.CancellationToken);

        WindowPlacementOutcome outcome = result.Outcomes[0];
        Assert.Equal(PlacementStatus.ExactSuccess, outcome.Status);
        Assert.True(outcome.AppliedDpiCorrection);
        Assert.Equal(0, outcome.MaxEdgeDeviationPx);
        Assert.Equal(2, state.SetWindowPosCalls);
    }

    [Fact]
    public async Task ReportsPartialDegradedWhenMinSizeConstrainsAndStillRecordsUndo()
    {
        var platform = new FakeWindowPlatform();
        var service = CreateService(platform);
        var id = new WindowIdentity(104, 2004, 1, 500);
        platform.AddOrUpdateWindow(new FakeWindowState
        {
            Identity = id,
            MinWidth = 600
        });

        var ct = TestContext.Current.CancellationToken;
        var result = await service.ApplyBatchAsync(
            [new WindowPlacementRequest(id, new PhysicalRect(14, 14, 314, 700))],
            ct);

        WindowPlacementOutcome outcome = result.Outcomes[0];
        Assert.Equal(PlacementStatus.PartialOrDegraded, outcome.Status);
        Assert.Equal(PlacementReasonCode.SizeConstraint, outcome.ReasonCode);
        Assert.True(outcome.StateModified);
        Assert.True(result.UndoSnapshotRecorded);

        UndoTransactionResult? undo = await service.UndoLastAsync(ct);
        Assert.NotNull(undo);
        Assert.Equal(PlacementStatus.ExactSuccess, undo.Outcomes[0].Status);
    }

    [Fact]
    public async Task PreservesFocusAndZOrderFlagsAndHandlesHungWindowsWithoutBlocking()
    {
        var platform = new FakeWindowPlatform();
        var service = CreateService(platform);

        var okId = new WindowIdentity(105, 2005, 1, 500);
        var hungId = new WindowIdentity(106, 2006, 1, 500);
        var okState = new FakeWindowState { Identity = okId };
        platform.AddOrUpdateWindow(okState);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = hungId, IsAlive = false });

        long foregroundBefore = platform.GetForegroundWindowHandle();
        var result = await service.ApplyBatchAsync(
            [
                new WindowPlacementRequest(okId, new PhysicalRect(14, 14, 1200, 1000)),
                new WindowPlacementRequest(hungId, new PhysicalRect(1212, 14, 2546, 1000))
            ],
            TestContext.Current.CancellationToken);

        Assert.Equal(foregroundBefore, platform.GetForegroundWindowHandle());
        Assert.True(okState.LastSetWindowPosFlags.HasFlag(SetWindowPosFlags.NoActivate));
        Assert.True(okState.LastSetWindowPosFlags.HasFlag(SetWindowPosFlags.NoZOrder));
        Assert.Equal(PlacementStatus.ExactSuccess, result.Outcomes[0].Status);
        Assert.Equal(PlacementStatus.Failed, result.Outcomes[1].Status);
        Assert.Equal(PlacementReasonCode.Timeout, result.Outcomes[1].ReasonCode);
    }

    [Fact]
    public async Task SkipsClosedWindowAndMissingMonitorSafelyDuringUndo()
    {
        var platform = new FakeWindowPlatform();
        var service = CreateService(platform);
        var id1 = new WindowIdentity(107, 2007, 1, 500);
        var id2 = new WindowIdentity(108, 2008, 1, 500);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1 });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2 });

        var ct = TestContext.Current.CancellationToken;
        await service.ApplyBatchAsync(
            [
                new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1200, 1000)),
                new WindowPlacementRequest(id2, new PhysicalRect(1212, 14, 2546, 1000))
            ],
            ct);

        platform.RemoveWindow(id2.Handle);
        UndoTransactionResult? undo = await service.UndoLastAsync(ct);

        Assert.NotNull(undo);
        Assert.Equal(PlacementStatus.ExactSuccess, undo.Outcomes[0].Status);
        Assert.Equal(PlacementStatus.Skipped, undo.Outcomes[1].Status);
        Assert.Equal(PlacementReasonCode.InvalidIdentity, undo.Outcomes[1].ReasonCode);
        Assert.False(service.CanUndo);
    }

    [Fact]
    public async Task SerializesConcurrentBatchOperations()
    {
        var platform = new FakeWindowPlatform();
        var service = CreateService(platform);
        var id1 = new WindowIdentity(109, 2009, 1, 500);
        var id2 = new WindowIdentity(110, 2010, 1, 500);
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1, SetWindowPosDelayMs = 40 });
        platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, SetWindowPosDelayMs = 40 });

        var ct = TestContext.Current.CancellationToken;
        Task<BatchPlacementResult> t1 = service.ApplyBatchAsync(
            [new WindowPlacementRequest(id1, new PhysicalRect(14, 14, 1200, 1000))],
            ct);
        Task<BatchPlacementResult> t2 = service.ApplyBatchAsync(
            [new WindowPlacementRequest(id2, new PhysicalRect(1212, 14, 2546, 1000))],
            ct);

        await Task.WhenAll(t1, t2);
        Assert.Equal(1, platform.MaxConcurrentOperations);
    }
}
