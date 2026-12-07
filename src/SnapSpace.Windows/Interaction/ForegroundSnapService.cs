using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Interaction;

public sealed record ForegroundSnapResult(
    bool Succeeded,
    string Message,
    PlacementReasonCode ReasonCode);

public sealed class ForegroundSnapService
{
    private readonly IWindowPlatform platform;
    private readonly WindowDiscoveryService discoveryService;
    private readonly LayoutApplicationService layoutApplicationService;

    public ForegroundSnapService(
        IWindowPlatform platform,
        WindowDiscoveryService discoveryService,
        LayoutApplicationService layoutApplicationService)
    {
        this.platform = platform ?? throw new ArgumentNullException(nameof(platform));
        this.discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
        this.layoutApplicationService = layoutApplicationService ?? throw new ArgumentNullException(nameof(layoutApplicationService));
    }

    public async Task<ForegroundSnapResult> SnapForegroundAsync(
        long foregroundHandle,
        LayoutDefinition layout,
        GapSettings gaps,
        bool snapRight,
        bool allowRestoreMaximized,
        CancellationToken cancellationToken = default)
    {
        if (foregroundHandle == 0)
            return new ForegroundSnapResult(false, "Không tìm thấy cửa sổ đang hoạt động.", PlacementReasonCode.InvalidIdentity);

        RawWindowRecord? raw = platform.InspectWindow(foregroundHandle);
        if (raw is null || !raw.IsValidHandle)
            return new ForegroundSnapResult(false, "Cửa sổ hiện tại không còn hợp lệ.", PlacementReasonCode.InvalidIdentity);

        WindowCandidate candidate = discoveryService.Evaluate(
            raw,
            new WindowDiscoveryOptions(IncludeMaximized: allowRestoreMaximized));

        if (!candidate.IsEligible)
        {
            return new ForegroundSnapResult(
                false,
                $"Cửa sổ hiện tại không đủ điều kiện sắp xếp ({candidate.SkipReason}).",
                candidate.SkipReason == WindowSkipReason.AccessDenied
                    ? PlacementReasonCode.AccessDenied
                    : PlacementReasonCode.UnsupportedState);
        }

        MonitorInfo? monitor = platform.GetMonitorForWindow(foregroundHandle)
            ?? platform.EnumerateMonitors().FirstOrDefault(m => m.IsPrimary)
            ?? platform.EnumerateMonitors().FirstOrDefault();

        if (monitor is null)
            return new ForegroundSnapResult(false, "Không xác định được màn hình đích.", PlacementReasonCode.MonitorChanged);

        int zoneCount = LayoutEngine.CountZones(layout.Root);
        int targetZoneIndex = snapRight ? Math.Max(0, zoneCount - 1) : 0;

        LayoutApplicationResult applyResult = await layoutApplicationService.ApplyLayoutAsync(
            monitor,
            layout,
            gaps,
            [new ZoneWindowAssignment(targetZoneIndex, candidate.Identity)],
            allowRestoreMaximized,
            cancellationToken).ConfigureAwait(false);

        if (!applyResult.ValidationSucceeded || applyResult.PlacementResult is null || applyResult.PlacementResult.Outcomes.Count == 0)
        {
            return new ForegroundSnapResult(
                false,
                applyResult.ErrorMessage ?? "Không thể sắp xếp cửa sổ hiện tại.",
                PlacementReasonCode.InvalidGeometry);
        }

        WindowPlacementOutcome outcome = applyResult.PlacementResult.Outcomes[0];
        bool ok = outcome.Status is PlacementStatus.ExactSuccess or PlacementStatus.PartialOrDegraded;
        string sideLabel = snapRight ? "phải" : "trái";
        string msg = ok
            ? $"Đã đưa cửa sổ vào vùng {sideLabel} (Vùng {targetZoneIndex + 1})."
            : outcome.Message;

        return new ForegroundSnapResult(ok, msg, outcome.ReasonCode);
    }
}
