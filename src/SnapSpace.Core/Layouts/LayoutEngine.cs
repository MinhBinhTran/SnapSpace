using SnapSpace.Core.Geometry;

namespace SnapSpace.Core.Layouts;

public static class LayoutEngine
{
    public static (bool IsValid, string? ErrorMessage) ValidateDefinition(LayoutDefinition? definition)
    {
        if (definition is null)
            return (false, "Layout definition cannot be null.");

        if (string.IsNullOrWhiteSpace(definition.Id))
            return (false, "Layout ID cannot be empty.");

        if (string.IsNullOrWhiteSpace(definition.Name))
            return (false, "Layout name cannot be empty.");

        if (definition.Root is null)
            return (false, "Layout root node cannot be null.");

        int leafCount = 0;
        (bool nodeValid, string? nodeError) = ValidateNode(definition.Root, ref leafCount);
        if (!nodeValid)
            return (false, nodeError);

        if (leafCount < 1 || leafCount > LayoutGapLimits.MaxZones)
            return (false, $"Layout must contain between 1 and {LayoutGapLimits.MaxZones} zones.");

        return (true, null);
    }

    public static int CountZones(LayoutNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node switch
        {
            LeafLayoutNode => 1,
            CenteredLayoutNode centered => CountZones(centered.Child),
            SplitLayoutNode split => split.Branches.Sum(b => CountZones(b.Child)),
            _ => throw new NotSupportedException($"Unsupported layout node type: {node.GetType().Name}")
        };
    }

    public static LayoutComputationResult Compute(
        LayoutDefinition layout,
        GapSettings gaps,
        PhysicalRect workArea,
        DpiScale dpi)
    {
        (bool defValid, string? defError) = ValidateDefinition(layout);
        if (!defValid)
            return Fail("InvalidLayout", defError ?? "Invalid layout definition.");

        if (!gaps.IsValid)
        {
            return Fail(
                "InvalidGaps",
                $"Gaps must be within Outer [{LayoutGapLimits.MinOuterGapDip}..{LayoutGapLimits.MaxOuterGapDip}] DIP and Inner [{LayoutGapLimits.MinInnerGapDip}..{LayoutGapLimits.MaxInnerGapDip}] DIP.");
        }

        if (!workArea.IsValid)
            return Fail("InvalidWorkArea", "Monitor work area must have positive dimensions.");

        if (!dpi.IsValid)
            return Fail("InvalidDpi", "Monitor DPI scale is outside supported bounds.");

        int outerPxX = dpi.ScaleX(gaps.OuterGapDip);
        int outerPxY = dpi.ScaleY(gaps.OuterGapDip);
        int innerPxX = dpi.ScaleX(gaps.InnerGapDip);
        int innerPxY = dpi.ScaleY(gaps.InnerGapDip);

        long availLeft = (long)workArea.Left + outerPxX;
        long availTop = (long)workArea.Top + outerPxY;
        long availRight = (long)workArea.Right - outerPxX;
        long availBottom = (long)workArea.Bottom - outerPxY;

        if (availRight <= availLeft || availBottom <= availTop)
            return Fail("InsufficientArea", "Outer gap leaves no available space inside work area.");

        var availableArea = new PhysicalRect((int)availLeft, (int)availTop, (int)availRight, (int)availBottom);
        if (availableArea.Width < LayoutGapLimits.MinZoneDimensionPx
            || availableArea.Height < LayoutGapLimits.MinZoneDimensionPx)
        {
            return Fail("InsufficientArea", "Available work area is smaller than the minimum zone size.");
        }

        var rects = new List<PhysicalRect>();
        string? partitionError = PartitionNode(layout.Root, availableArea, innerPxX, innerPxY, rects);
        if (partitionError is not null)
            return Fail("InsufficientArea", partitionError);

        for (int i = 0; i < rects.Count; i++)
        {
            PhysicalRect r = rects[i];
            if (!r.IsValid
                || r.Width < LayoutGapLimits.MinZoneDimensionPx
                || r.Height < LayoutGapLimits.MinZoneDimensionPx
                || !workArea.Contains(r))
            {
                return Fail("InsufficientArea", $"Zone {i + 1} violates minimum size or work area containment.");
            }

            for (int j = i + 1; j < rects.Count; j++)
            {
                if (r.Intersects(rects[j]))
                    return Fail("ZoneOverlap", $"Zones {i + 1} and {j + 1} overlap.");
            }
        }

        double workW = workArea.Width;
        double workH = workArea.Height;
        var zones = new List<LayoutZone>(rects.Count);
        for (int i = 0; i < rects.Count; i++)
        {
            PhysicalRect r = rects[i];
            var normalized = new NormalizedRect(
                (r.Left - workArea.Left) / workW,
                (r.Top - workArea.Top) / workH,
                r.Width / workW,
                r.Height / workH);
            zones.Add(new LayoutZone(i, r, normalized));
        }

        return new LayoutComputationResult(
            true,
            new ComputedLayout(layout.Id, workArea, dpi, outerPxX, innerPxX, zones),
            null,
            null);
    }

    private static (bool IsValid, string? ErrorMessage) ValidateNode(LayoutNode node, ref int leafCount)
    {
        switch (node)
        {
            case LeafLayoutNode:
                leafCount++;
                return (true, null);

            case CenteredLayoutNode centered:
                if (centered.WidthPercent is < 20 or > 100 || centered.HeightPercent is < 20 or > 100)
                    return (false, "Centered node percentages must be between 20 and 100.");
                return ValidateNode(centered.Child, ref leafCount);

            case SplitLayoutNode split:
                if (split.Branches is null || split.Branches.Count < 2)
                    return (false, "Split node must contain at least 2 branches.");
                foreach (SplitBranch branch in split.Branches)
                {
                    if (branch.Weight <= 0)
                        return (false, "Split branch weights must be strictly positive.");
                    (bool childValid, string? childError) = ValidateNode(branch.Child, ref leafCount);
                    if (!childValid)
                        return (false, childError);
                }
                return (true, null);

            default:
                return (false, $"Unsupported layout node type: {node.GetType().Name}");
        }
    }

    private static string? PartitionNode(
        LayoutNode node,
        PhysicalRect area,
        int innerPxX,
        int innerPxY,
        List<PhysicalRect> output)
    {
        switch (node)
        {
            case LeafLayoutNode:
                output.Add(area);
                return null;

            case CenteredLayoutNode centered:
            {
                int w = RoundAwayFromZero((long)area.Width * centered.WidthPercent, 100);
                int h = RoundAwayFromZero((long)area.Height * centered.HeightPercent, 100);
                if (w < LayoutGapLimits.MinZoneDimensionPx || h < LayoutGapLimits.MinZoneDimensionPx)
                    return "Centered zone is smaller than minimum dimensions.";

                int left = area.Left + (area.Width - w) / 2;
                int top = area.Top + (area.Height - h) / 2;
                var centeredArea = new PhysicalRect(left, top, left + w, top + h);
                return PartitionNode(centered.Child, centeredArea, innerPxX, innerPxY, output);
            }

            case SplitLayoutNode split:
            {
                int count = split.Branches.Count;
                int innerGap = split.Orientation == SplitOrientation.Columns ? innerPxX : innerPxY;
                int totalSpan = split.Orientation == SplitOrientation.Columns ? area.Width : area.Height;
                long totalGap = (long)(count - 1) * innerGap;
                long partitionSpan = totalSpan - totalGap;

                if (partitionSpan < (long)count * LayoutGapLimits.MinZoneDimensionPx)
                    return "Split gap leaves insufficient space for child zones.";

                long totalWeight = 0;
                foreach (SplitBranch branch in split.Branches)
                    totalWeight += branch.Weight;

                int cursor = split.Orientation == SplitOrientation.Columns ? area.Left : area.Top;
                long cumulativeWeight = 0;
                long allocatedSpan = 0;

                for (int i = 0; i < count; i++)
                {
                    SplitBranch branch = split.Branches[i];
                    cumulativeWeight += branch.Weight;

                    int branchSpan;
                    if (i == count - 1)
                    {
                        branchSpan = checked((int)(partitionSpan - allocatedSpan));
                    }
                    else
                    {
                        long targetEnd = RoundAwayFromZero(partitionSpan * cumulativeWeight, totalWeight);
                        branchSpan = checked((int)(targetEnd - allocatedSpan));
                        allocatedSpan += branchSpan;
                    }

                    if (branchSpan < LayoutGapLimits.MinZoneDimensionPx)
                        return "A split branch is smaller than the minimum zone dimension.";

                    PhysicalRect childArea = split.Orientation == SplitOrientation.Columns
                        ? new PhysicalRect(cursor, area.Top, cursor + branchSpan, area.Bottom)
                        : new PhysicalRect(area.Left, cursor, area.Right, cursor + branchSpan);

                    string? err = PartitionNode(branch.Child, childArea, innerPxX, innerPxY, output);
                    if (err is not null)
                        return err;

                    cursor += branchSpan + innerGap;
                }

                return null;
            }

            default:
                return $"Unsupported layout node type: {node.GetType().Name}";
        }
    }

    private static int RoundAwayFromZero(long numerator, long denominator) =>
        checked((int)((numerator * 2L + denominator) / (denominator * 2L)));

    private static LayoutComputationResult Fail(string code, string message) =>
        new(false, null, code, message);
}
