using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;

namespace SnapSpace.Core.Layouts;

public static class LayoutGapLimits
{
    public const int MinOuterGapDip = 0;
    public const int MaxOuterGapDip = 64;
    public const int MinInnerGapDip = 0;
    public const int MaxInnerGapDip = 48;
    public const int MinZoneDimensionPx = 40;
    public const int MaxZones = 8;
}

public readonly record struct GapSettings(int OuterGapDip, int InnerGapDip)
{
    public static GapSettings Default => new(LayoutDefaults.OuterGapDip, LayoutDefaults.InnerGapDip);

    public bool IsValid =>
        OuterGapDip >= LayoutGapLimits.MinOuterGapDip
        && OuterGapDip <= LayoutGapLimits.MaxOuterGapDip
        && InnerGapDip >= LayoutGapLimits.MinInnerGapDip
        && InnerGapDip <= LayoutGapLimits.MaxInnerGapDip;
}

public enum SplitOrientation
{
    Columns,
    Rows
}

public abstract record LayoutNode;

public sealed record LeafLayoutNode(string? Label = null) : LayoutNode;

public sealed record SplitBranch(int Weight, LayoutNode Child);

public sealed record SplitLayoutNode(SplitOrientation Orientation, IReadOnlyList<SplitBranch> Branches) : LayoutNode;

public sealed record CenteredLayoutNode(int WidthPercent, int HeightPercent, LayoutNode Child) : LayoutNode;

public sealed record LayoutDefinition(
    string Id,
    string Name,
    string Description,
    LayoutNode Root,
    bool IsBuiltIn = true);

public readonly record struct NormalizedRect(double X, double Y, double Width, double Height);

public sealed record LayoutZone(
    int Index,
    PhysicalRect Bounds,
    NormalizedRect NormalizedBounds);

public sealed record ComputedLayout(
    string LayoutId,
    PhysicalRect WorkArea,
    DpiScale Dpi,
    int OuterGapPx,
    int InnerGapPx,
    IReadOnlyList<LayoutZone> Zones);

public sealed record LayoutComputationResult(
    bool IsSuccess,
    ComputedLayout? Layout,
    string? ErrorCode,
    string? ErrorMessage);

public sealed record ZoneWindowAssignment(int ZoneIndex, WindowIdentity Window);
