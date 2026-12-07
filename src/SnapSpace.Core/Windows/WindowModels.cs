using SnapSpace.Core.Geometry;

namespace SnapSpace.Core.Windows;

public enum DisplayOrientation
{
    Landscape = 0,
    Portrait = 1,
    LandscapeFlipped = 2,
    PortraitFlipped = 3
}

public enum DisplayConnectorKind
{
    Unknown = 0,
    Internal = 1,
    External = 2
}

public sealed record MonitorInfo(
    string Id,
    string DeviceName,
    bool IsPrimary,
    PhysicalRect MonitorBounds,
    PhysicalRect WorkArea,
    DpiScale Dpi,
    double RefreshRateHz = 60.0,
    string? StableId = null,
    string? FriendlyName = null,
    DisplayConnectorKind ConnectorKind = DisplayConnectorKind.Unknown,
    DisplayOrientation Orientation = DisplayOrientation.Landscape,
    bool IsDuplicated = false,
    IReadOnlyList<string>? DuplicatedTargetStableIds = null)
{
    public string EffectiveStableId => !string.IsNullOrWhiteSpace(StableId) ? StableId : Id;
}

public readonly record struct WindowIdentity(
    long Handle,
    uint ProcessId,
    uint ThreadId,
    long? ProcessCreationTimeUtcFileTime)
{
    public bool HasStrongProcessIdentity => Handle != 0 && ProcessId != 0 && ThreadId != 0 && ProcessCreationTimeUtcFileTime.HasValue;

    public bool Matches(WindowIdentity other) =>
        Handle != 0
        && Handle == other.Handle
        && ProcessId == other.ProcessId
        && ThreadId == other.ThreadId
        && ProcessCreationTimeUtcFileTime == other.ProcessCreationTimeUtcFileTime;
}

public enum WindowVisualState
{
    Normal,
    Minimized,
    Maximized,
    Fullscreen,
    Unknown
}

public enum WindowSkipReason
{
    None,
    InvalidHandle,
    OwnProcess,
    ShellOrDesktop,
    Invisible,
    Cloaked,
    ToolWindow,
    OwnedWindow,
    Minimized,
    MaximizedUnsupported,
    Fullscreen,
    NonResizable,
    AccessDenied,
    ZeroOrInvalidBounds
}

public sealed record WindowCandidate(
    WindowIdentity Identity,
    string Title,
    string ClassName,
    string MonitorId,
    PhysicalRect NativeBounds,
    PhysicalRect VisibleBounds,
    WindowVisualState VisualState,
    bool IsResizable,
    bool IsElevatedOrInaccessible,
    int ZOrder,
    bool IsEligible,
    WindowSkipReason SkipReason);

public enum PlacementStatus
{
    ExactSuccess,
    PartialOrDegraded,
    Skipped,
    Failed
}

public enum PlacementReasonCode
{
    None,
    InvalidIdentity,
    UnsupportedState,
    AccessDenied,
    InvalidGeometry,
    DwmUnavailable,
    SizeConstraint,
    Timeout,
    MonitorChanged,
    Cancelled,
    NativeError,
    AlreadyInTarget,
    NotModified
}

public sealed record WindowPlacementRequest(
    WindowIdentity Window,
    PhysicalRect TargetVisibleBounds,
    string? TargetMonitorId = null,
    bool AllowRestoreMaximized = false,
    bool AllowMoveNonResizable = false,
    bool? EnableAnimationOverride = null,
    int? AnimationDurationMsOverride = null);

public sealed record WindowPlacementOutcome(
    Guid OperationId,
    WindowIdentity Window,
    PlacementStatus Status,
    PlacementReasonCode ReasonCode,
    string Message,
    PhysicalRect RequestedVisibleBounds,
    PhysicalRect? ActualVisibleBounds,
    PhysicalRect? ActualNativeBounds,
    int? MaxEdgeDeviationPx,
    string? TargetMonitorId,
    DpiScale? TargetMonitorDpi,
    bool StateModified,
    bool AppliedDpiCorrection,
    int? NativeErrorCode);

public sealed record BatchPlacementResult(
    Guid OperationId,
    IReadOnlyList<WindowPlacementOutcome> Outcomes,
    bool UndoSnapshotRecorded)
{
    public bool AnyModified => Outcomes.Any(outcome => outcome.StateModified);
}

public sealed record UndoWindowOutcome(
    WindowIdentity Window,
    PlacementStatus Status,
    PlacementReasonCode ReasonCode,
    string Message,
    int? NativeErrorCode);

public sealed record UndoTransactionResult(
    Guid OriginalOperationId,
    IReadOnlyList<UndoWindowOutcome> Outcomes);
