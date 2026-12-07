using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;

namespace SnapSpace.Windows.Engine;

public sealed record LayoutApplicationResult(
    Guid OperationId,
    bool ValidationSucceeded,
    string? ErrorMessage,
    ComputedLayout? ComputedLayout,
    BatchPlacementResult? PlacementResult);

public sealed record AutoAssignResult(
    IReadOnlyList<ZoneWindowAssignment> Assignments,
    int OverflowWindowCount);

public sealed class LayoutApplicationService
{
    private readonly WindowPlacementService placementService;

    public LayoutApplicationService(WindowPlacementService placementService)
    {
        this.placementService = placementService ?? throw new ArgumentNullException(nameof(placementService));
    }

    public static AutoAssignResult BuildDefaultAssignments(
        IReadOnlyList<WindowCandidate> eligibleWindows,
        int zoneCount)
    {
        ArgumentNullException.ThrowIfNull(eligibleWindows);
        if (zoneCount <= 0)
            return new AutoAssignResult(Array.Empty<ZoneWindowAssignment>(), eligibleWindows.Count);

        int count = Math.Min(eligibleWindows.Count, zoneCount);
        var assignments = new List<ZoneWindowAssignment>(count);
        for (int i = 0; i < count; i++)
            assignments.Add(new ZoneWindowAssignment(i, eligibleWindows[i].Identity));

        return new AutoAssignResult(assignments, Math.Max(0, eligibleWindows.Count - zoneCount));
    }

    public async Task<LayoutApplicationResult> ApplyLayoutAsync(
        MonitorInfo monitor,
        LayoutDefinition layout,
        GapSettings gaps,
        IReadOnlyList<ZoneWindowAssignment> assignments,
        bool allowRestoreMaximized = false,
        CancellationToken cancellationToken = default,
        bool? enableAnimationOverride = null,
        int? animationDurationMsOverride = null)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(assignments);

        LayoutComputationResult computed = LayoutEngine.Compute(layout, gaps, monitor.WorkArea, monitor.Dpi);
        if (!computed.IsSuccess || computed.Layout is null)
        {
            return new LayoutApplicationResult(
                Guid.Empty,
                false,
                computed.ErrorMessage ?? "Không thể tính toán bố cục cho màn hình đã chọn.",
                null,
                null);
        }

        var seenZones = new HashSet<int>();
        var seenHandles = new HashSet<long>();
        var requests = new List<WindowPlacementRequest>(assignments.Count);

        foreach (ZoneWindowAssignment assignment in assignments)
        {
            if (assignment.ZoneIndex < 0 || assignment.ZoneIndex >= computed.Layout.Zones.Count)
            {
                return new LayoutApplicationResult(
                    Guid.Empty,
                    false,
                    $"Chỉ số vùng {assignment.ZoneIndex + 1} không hợp lệ với bố cục hiện tại.",
                    computed.Layout,
                    null);
            }

            if (!seenZones.Add(assignment.ZoneIndex))
            {
                return new LayoutApplicationResult(
                    Guid.Empty,
                    false,
                    $"Vùng {assignment.ZoneIndex + 1} bị gán trùng nhiều cửa sổ.",
                    computed.Layout,
                    null);
            }

            if (!seenHandles.Add(assignment.Window.Handle))
            {
                return new LayoutApplicationResult(
                    Guid.Empty,
                    false,
                    "Một cửa sổ không thể được gán vào nhiều vùng cùng lúc.",
                    computed.Layout,
                    null);
            }

            LayoutZone zone = computed.Layout.Zones[assignment.ZoneIndex];
            requests.Add(new WindowPlacementRequest(
                assignment.Window,
                zone.Bounds,
                monitor.Id,
                AllowRestoreMaximized: allowRestoreMaximized,
                EnableAnimationOverride: enableAnimationOverride,
                AnimationDurationMsOverride: animationDurationMsOverride));
        }

        BatchPlacementResult placement = await placementService
            .ApplyBatchAsync(requests, cancellationToken)
            .ConfigureAwait(false);

        return new LayoutApplicationResult(
            placement.OperationId,
            true,
            null,
            computed.Layout,
            placement);
    }
}
