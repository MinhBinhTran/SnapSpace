using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;

namespace SnapSpace.Core.Display;

public enum DisplayTopologyKind
{
    Unknown = 0,
    LaptopOnly = 1,
    ExternalOnly = 2,
    Extended = 3,
    Duplicated = 4,
    MultiMonitor = 5
}

public sealed record DisplayTopologySnapshot(
    DisplayTopologyKind Kind,
    string TopologySignature,
    string DisplayName,
    IReadOnlyList<MonitorInfo> ActiveMonitors,
    PhysicalRect VirtualDesktopBounds,
    string? PrimaryMonitorStableId,
    bool HasMixedDpi,
    bool HasMixedRefreshRate);

public sealed class MonitorProfilePreference
{
    public string MonitorStableId { get; set; } = string.Empty;
    public string MonitorFriendlyName { get; set; } = string.Empty;
    public string LayoutId { get; set; } = BuiltInLayouts.Default.Id;
    public int OuterGapDip { get; set; } = LayoutDefaults.OuterGapDip;
    public int InnerGapDip { get; set; } = LayoutDefaults.InnerGapDip;
    public bool EnableAnimations { get; set; } = true;
    public int AnimationDurationMs { get; set; } = 150;

    public MonitorProfilePreference Clone() =>
        new()
        {
            MonitorStableId = MonitorStableId,
            MonitorFriendlyName = MonitorFriendlyName,
            LayoutId = LayoutId,
            OuterGapDip = OuterGapDip,
            InnerGapDip = InnerGapDip,
            EnableAnimations = EnableAnimations,
            AnimationDurationMs = AnimationDurationMs
        };

    public void ValidateAndNormalize()
    {
        if (string.IsNullOrWhiteSpace(LayoutId))
            LayoutId = BuiltInLayouts.Default.Id;
        OuterGapDip = Math.Clamp(OuterGapDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
        InnerGapDip = Math.Clamp(InnerGapDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
        AnimationDurationMs = Math.Clamp(AnimationDurationMs, 120, 180);
    }
}

public sealed class DisplayProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DisplayTopologyKind TopologyKind { get; set; } = DisplayTopologyKind.Unknown;
    public string TopologySignature { get; set; } = string.Empty;
    public List<string> MonitorStableIds { get; set; } = new();
    public bool IsAutoCreated { get; set; } = true;
    public Dictionary<string, MonitorProfilePreference> MonitorPreferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string DefaultLayoutId { get; set; } = BuiltInLayouts.Default.Id;
    public int DefaultOuterGapDip { get; set; } = LayoutDefaults.OuterGapDip;
    public int DefaultInnerGapDip { get; set; } = LayoutDefaults.InnerGapDip;
    public bool DefaultEnableAnimations { get; set; } = true;
    public int DefaultAnimationDurationMs { get; set; } = 150;
    public DateTimeOffset LastUsedUtc { get; set; } = DateTimeOffset.UtcNow;

    public void ValidateAndNormalize()
    {
        if (string.IsNullOrWhiteSpace(Id))
            Id = $"profile-{Guid.NewGuid():N}";
        if (string.IsNullOrWhiteSpace(Name))
            Name = TopologyKind.ToString();
        if (string.IsNullOrWhiteSpace(DefaultLayoutId))
            DefaultLayoutId = BuiltInLayouts.Default.Id;

        DefaultOuterGapDip = Math.Clamp(DefaultOuterGapDip, LayoutGapLimits.MinOuterGapDip, LayoutGapLimits.MaxOuterGapDip);
        DefaultInnerGapDip = Math.Clamp(DefaultInnerGapDip, LayoutGapLimits.MinInnerGapDip, LayoutGapLimits.MaxInnerGapDip);
        DefaultAnimationDurationMs = Math.Clamp(DefaultAnimationDurationMs, 120, 180);
        MonitorStableIds ??= new List<string>();
        MonitorPreferences ??= new Dictionary<string, MonitorProfilePreference>(StringComparer.OrdinalIgnoreCase);

        foreach (MonitorProfilePreference pref in MonitorPreferences.Values)
            pref.ValidateAndNormalize();
    }
}

public sealed record ProfileResolutionResult(
    DisplayProfile Profile,
    DisplayTopologySnapshot Topology,
    bool ProfileChanged,
    bool CreatedNewProfile,
    string MatchReason);
