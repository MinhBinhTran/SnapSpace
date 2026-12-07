using SnapSpace.Core.Settings;

namespace SnapSpace.Core.Layouts;

public enum CustomPresetTemplateKind
{
    FullInset,
    Centered,
    TwoColumns,
    TwoRows,
    ThreeColumns,
    MainAndTwoSide,
    MainAndThreeSide,
    Grid2x2,
    MainAndFourSide,
    Grid3x2,
    Grid2x3,
    MainAndSixSide,
    Grid4x2,
    Grid2x4
}

public sealed record ExtractedPresetParameters(
    CustomPresetTemplateKind Template,
    int PrimaryPercent,
    int MiddlePercent,
    int WidthPercent,
    int HeightPercent);

public static class LayoutPresetManager
{
    public static string GenerateCustomId() => $"custom-{Guid.NewGuid().ToString("N")[..8]}";

    public static (bool IsValid, LayoutDefinition? Definition, string? ErrorMessage) BuildFromTemplate(
        string id,
        string name,
        CustomPresetTemplateKind template,
        int primaryPercent = 60,
        int middlePercent = 34,
        int widthPercent = 70,
        int heightPercent = 90)
    {
        if (string.IsNullOrWhiteSpace(id))
            return (false, null, "Mã bố cục không được để trống.");

        if (BuiltInLayouts.FindById(id) is not null)
            return (false, null, "Không được ghi đè mã của bố cục dựng sẵn.");

        if (string.IsNullOrWhiteSpace(name))
            return (false, null, "Tên bố cục không được để trống.");

        string trimmedName = name.Trim();
        LayoutNode root;
        string description;

        switch (template)
        {
            case CustomPresetTemplateKind.FullInset:
                root = new LeafLayoutNode("Toàn vùng");
                description = "Một vùng toàn màn hình có lề ngoài";
                break;

            case CustomPresetTemplateKind.Centered:
                if (widthPercent is < 20 or > 100 || heightPercent is < 20 or > 100)
                    return (false, null, "Kích thước căn giữa phải từ 20% đến 100%.");
                root = new CenteredLayoutNode(widthPercent, heightPercent, new LeafLayoutNode("Giữa"));
                description = $"Căn giữa ({widthPercent}% × {heightPercent}%)";
                break;

            case CustomPresetTemplateKind.TwoColumns:
                if (primaryPercent is < 15 or > 85)
                    return (false, null, "Tỷ lệ cột chính phải từ 15% đến 85%.");
                int rightPct = 100 - primaryPercent;
                root = new SplitLayoutNode(
                    SplitOrientation.Columns,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Trái")),
                        new SplitBranch(rightPct, new LeafLayoutNode("Phải"))
                    ]);
                description = $"Hai cột tùy chỉnh ({primaryPercent}:{rightPct})";
                break;

            case CustomPresetTemplateKind.TwoRows:
                if (primaryPercent is < 15 or > 85)
                    return (false, null, "Tỷ lệ hàng trên phải từ 15% đến 85%.");
                int bottomPct = 100 - primaryPercent;
                root = new SplitLayoutNode(
                    SplitOrientation.Rows,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Trên")),
                        new SplitBranch(bottomPct, new LeafLayoutNode("Dưới"))
                    ]);
                description = $"Hai hàng tùy chỉnh ({primaryPercent}:{bottomPct})";
                break;

            case CustomPresetTemplateKind.ThreeColumns:
                if (primaryPercent is < 10 or > 80 || middlePercent is < 10 or > 80)
                    return (false, null, "Tỷ lệ mỗi cột phải từ 10% đến 80%.");
                int thirdPct = 100 - primaryPercent - middlePercent;
                if (thirdPct < 10)
                    return (false, null, "Tổng tỷ lệ ba cột vượt quá giới hạn (cột cuối phải >= 10%).");
                root = new SplitLayoutNode(
                    SplitOrientation.Columns,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Cột 1")),
                        new SplitBranch(middlePercent, new LeafLayoutNode("Cột 2")),
                        new SplitBranch(thirdPct, new LeafLayoutNode("Cột 3"))
                    ]);
                description = $"Ba cột ({primaryPercent}:{middlePercent}:{thirdPct})";
                break;

            case CustomPresetTemplateKind.MainAndTwoSide:
                if (primaryPercent is < 20 or > 85)
                    return (false, null, "Tỷ lệ vùng chính phải từ 20% đến 85%.");
                root = new SplitLayoutNode(
                    SplitOrientation.Columns,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Chính")),
                        new SplitBranch(100 - primaryPercent, BuildSideColumn(2))
                    ]);
                description = $"Một chính ({primaryPercent}%) + hai phụ";
                break;

            case CustomPresetTemplateKind.MainAndThreeSide:
                if (primaryPercent is < 20 or > 85)
                    return (false, null, "Tỷ lệ vùng chính phải từ 20% đến 85%.");
                root = new SplitLayoutNode(
                    SplitOrientation.Columns,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Chính")),
                        new SplitBranch(100 - primaryPercent, BuildSideColumn(3))
                    ]);
                description = $"Một chính ({primaryPercent}%) + ba phụ";
                break;

            case CustomPresetTemplateKind.Grid2x2:
                root = BuildGrid(rows: 2, cols: 2);
                description = "Lưới 2 hàng × 2 cột (4 vùng)";
                break;

            case CustomPresetTemplateKind.MainAndFourSide:
                if (primaryPercent is < 20 or > 85)
                    return (false, null, "Tỷ lệ vùng chính phải từ 20% đến 85%.");
                root = new SplitLayoutNode(
                    SplitOrientation.Columns,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Chính")),
                        new SplitBranch(100 - primaryPercent, BuildGrid(rows: 2, cols: 2))
                    ]);
                description = $"Một chính ({primaryPercent}%) + bốn phụ (5 vùng)";
                break;

            case CustomPresetTemplateKind.Grid3x2:
                root = BuildGrid(rows: 2, cols: 3);
                description = "Lưới 2 hàng × 3 cột (6 vùng)";
                break;

            case CustomPresetTemplateKind.Grid2x3:
                root = BuildGrid(rows: 3, cols: 2);
                description = "Lưới 3 hàng × 2 cột (6 vùng)";
                break;

            case CustomPresetTemplateKind.MainAndSixSide:
                if (primaryPercent is < 20 or > 85)
                    return (false, null, "Tỷ lệ vùng chính phải từ 20% đến 85%.");
                root = new SplitLayoutNode(
                    SplitOrientation.Columns,
                    [
                        new SplitBranch(primaryPercent, new LeafLayoutNode("Chính")),
                        new SplitBranch(100 - primaryPercent, BuildGrid(rows: 3, cols: 2))
                    ]);
                description = $"Một chính ({primaryPercent}%) + sáu phụ (7 vùng)";
                break;

            case CustomPresetTemplateKind.Grid4x2:
                root = BuildGrid(rows: 2, cols: 4);
                description = "Lưới 2 hàng × 4 cột (8 vùng)";
                break;

            case CustomPresetTemplateKind.Grid2x4:
                root = BuildGrid(rows: 4, cols: 2);
                description = "Lưới 4 hàng × 2 cột (8 vùng)";
                break;

            default:
                return (false, null, "Mẫu bố cục không được hỗ trợ.");
        }

        var definition = new LayoutDefinition(id.Trim(), trimmedName, description, root, IsBuiltIn: false);
        (bool valid, string? err) = LayoutEngine.ValidateDefinition(definition);
        return valid ? (true, definition, null) : (false, null, err);
    }

    public static bool TryExtractTemplateParameters(LayoutNode? root, out ExtractedPresetParameters? parameters)
    {
        parameters = null;
        if (root is null)
            return false;

        switch (root)
        {
            case LeafLayoutNode:
                parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.FullInset, 60, 34, 70, 90);
                return true;

            case CenteredLayoutNode centered when centered.Child is LeafLayoutNode:
                parameters = new ExtractedPresetParameters(
                    CustomPresetTemplateKind.Centered,
                    60,
                    34,
                    Math.Clamp(centered.WidthPercent, 20, 100),
                    Math.Clamp(centered.HeightPercent, 20, 100));
                return true;

            case SplitLayoutNode { Orientation: SplitOrientation.Columns, Branches.Count: 2 } cols2:
            {
                int total = cols2.Branches[0].Weight + cols2.Branches[1].Weight;
                if (total <= 0)
                    return false;

                int primaryPct = Math.Clamp((int)Math.Round(cols2.Branches[0].Weight * 100.0 / total), 15, 85);
                LayoutNode rightChild = cols2.Branches[1].Child;

                if (cols2.Branches[0].Child is LeafLayoutNode)
                {
                    if (rightChild is LeafLayoutNode)
                    {
                        parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.TwoColumns, primaryPct, 34, 70, 90);
                        return true;
                    }

                    if (IsEqualLeafRows(rightChild, 2))
                    {
                        parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.MainAndTwoSide, primaryPct, 34, 70, 90);
                        return true;
                    }

                    if (IsEqualLeafRows(rightChild, 3))
                    {
                        parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.MainAndThreeSide, primaryPct, 34, 70, 90);
                        return true;
                    }

                    if (IsEqualGrid(rightChild, 2, 2))
                    {
                        parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.MainAndFourSide, primaryPct, 34, 70, 90);
                        return true;
                    }

                    if (IsEqualGrid(rightChild, 3, 2))
                    {
                        parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.MainAndSixSide, primaryPct, 34, 70, 90);
                        return true;
                    }
                }

                return false;
            }

            case SplitLayoutNode { Orientation: SplitOrientation.Rows, Branches.Count: 2 } rows2
                when rows2.Branches[0].Child is LeafLayoutNode && rows2.Branches[1].Child is LeafLayoutNode:
            {
                int total = rows2.Branches[0].Weight + rows2.Branches[1].Weight;
                if (total <= 0)
                    return false;

                int primaryPct = Math.Clamp((int)Math.Round(rows2.Branches[0].Weight * 100.0 / total), 15, 85);
                parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.TwoRows, primaryPct, 34, 70, 90);
                return true;
            }

            case SplitLayoutNode { Orientation: SplitOrientation.Columns, Branches.Count: 3 } cols3
                when cols3.Branches.All(b => b.Child is LeafLayoutNode):
            {
                int total = cols3.Branches.Sum(b => b.Weight);
                if (total <= 0)
                    return false;

                int p1 = Math.Clamp((int)Math.Round(cols3.Branches[0].Weight * 100.0 / total), 10, 80);
                int p2 = Math.Clamp((int)Math.Round(cols3.Branches[1].Weight * 100.0 / total), 10, 80);
                parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.ThreeColumns, p1, p2, 70, 90);
                return true;
            }

            default:
                if (IsEqualGrid(root, 2, 2))
                {
                    parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.Grid2x2, 60, 34, 70, 90);
                    return true;
                }

                if (IsEqualGrid(root, 2, 3))
                {
                    parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.Grid3x2, 60, 34, 70, 90);
                    return true;
                }

                if (IsEqualGrid(root, 3, 2))
                {
                    parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.Grid2x3, 60, 34, 70, 90);
                    return true;
                }

                if (IsEqualGrid(root, 2, 4))
                {
                    parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.Grid4x2, 60, 34, 70, 90);
                    return true;
                }

                if (IsEqualGrid(root, 4, 2))
                {
                    parameters = new ExtractedPresetParameters(CustomPresetTemplateKind.Grid2x4, 60, 34, 70, 90);
                    return true;
                }

                return false;
        }
    }

    public static LayoutDefinition Duplicate(LayoutDefinition source, IEnumerable<LayoutDefinition> existingLayouts)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(existingLayouts);

        var existingIds = existingLayouts.Select(l => l.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string id;
        do
        {
            id = GenerateCustomId();
        }
        while (existingIds.Contains(id));

        return new LayoutDefinition(
            id,
            $"{source.Name} (Bản sao)",
            source.Description,
            source.Root,
            IsBuiltIn: false);
    }

    public static CustomLayoutDto ToDto(LayoutDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new CustomLayoutDto
        {
            Id = definition.Id,
            Name = definition.Name,
            Description = definition.Description,
            Root = NodeToDto(definition.Root)
        };
    }

    public static bool TryFromDto(CustomLayoutDto? dto, out LayoutDefinition? definition, out string? error)
    {
        if (dto is null)
        {
            definition = null;
            error = "Dữ liệu bố cục rỗng.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(dto.Id) || BuiltInLayouts.FindById(dto.Id) is not null)
        {
            definition = null;
            error = "Mã bố cục tùy chỉnh không hợp lệ hoặc trùng với bố cục dựng sẵn.";
            return false;
        }

        if (!TryNodeFromDto(dto.Root, out LayoutNode? root, out error) || root is null)
        {
            definition = null;
            return false;
        }

        var candidate = new LayoutDefinition(
            dto.Id.Trim(),
            dto.Name?.Trim() ?? string.Empty,
            dto.Description?.Trim() ?? string.Empty,
            root,
            IsBuiltIn: false);

        (bool isValid, string? valError) = LayoutEngine.ValidateDefinition(candidate);
        if (!isValid)
        {
            definition = null;
            error = valError;
            return false;
        }

        definition = candidate;
        error = null;
        return true;
    }

    public static (IReadOnlyList<LayoutDefinition> Presets, IReadOnlyList<string> Warnings) LoadCustomPresets(
        IEnumerable<CustomLayoutDto>? dtos)
    {
        if (dtos is null)
            return (Array.Empty<LayoutDefinition>(), Array.Empty<string>());

        var presets = new List<LayoutDefinition>();
        var warnings = new List<string>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (CustomLayoutDto dto in dtos)
        {
            if (!TryFromDto(dto, out LayoutDefinition? def, out string? err) || def is null)
            {
                warnings.Add(err ?? "Bỏ qua một bố cục tùy chỉnh không hợp lệ.");
                continue;
            }

            if (!seenIds.Add(def.Id))
            {
                warnings.Add($"Bỏ qua bố cục tùy chỉnh trùng mã '{def.Id}'.");
                continue;
            }

            presets.Add(def);
        }

        return (presets, warnings);
    }

    public static string ResolvePreferredLayoutId(
        string? monitorId,
        IReadOnlyDictionary<string, string>? monitorPreferences,
        IReadOnlyList<LayoutDefinition> availableLayouts,
        string? fallbackId = null)
    {
        string safeFallback = BuiltInLayouts.Default.Id;
        if (!string.IsNullOrWhiteSpace(fallbackId)
            && availableLayouts.Any(l => string.Equals(l.Id, fallbackId, StringComparison.OrdinalIgnoreCase)))
        {
            safeFallback = fallbackId;
        }

        if (string.IsNullOrWhiteSpace(monitorId)
            || monitorPreferences is null
            || !monitorPreferences.TryGetValue(monitorId, out string? preferredId)
            || string.IsNullOrWhiteSpace(preferredId))
        {
            return safeFallback;
        }

        return availableLayouts.Any(l => string.Equals(l.Id, preferredId, StringComparison.OrdinalIgnoreCase))
            ? preferredId
            : safeFallback;
    }

    private static LayoutNode BuildSideColumn(int rows)
    {
        var branches = new List<SplitBranch>(rows);
        for (int i = 0; i < rows; i++)
            branches.Add(new SplitBranch(1, new LeafLayoutNode($"Phụ {i + 1}")));
        return new SplitLayoutNode(SplitOrientation.Rows, branches);
    }

    private static LayoutNode BuildGrid(int rows, int cols)
    {
        var rowBranches = new List<SplitBranch>(rows);
        for (int r = 0; r < rows; r++)
        {
            var colBranches = new List<SplitBranch>(cols);
            for (int c = 0; c < cols; c++)
                colBranches.Add(new SplitBranch(1, new LeafLayoutNode()));
            rowBranches.Add(new SplitBranch(1, new SplitLayoutNode(SplitOrientation.Columns, colBranches)));
        }

        return new SplitLayoutNode(SplitOrientation.Rows, rowBranches);
    }

    private static bool IsEqualLeafRows(LayoutNode node, int expectedRows) =>
        node is SplitLayoutNode { Orientation: SplitOrientation.Rows } split
        && split.Branches.Count == expectedRows
        && split.Branches.All(b => b.Child is LeafLayoutNode);

    private static bool IsEqualGrid(LayoutNode node, int expectedRows, int expectedCols)
    {
        if (node is not SplitLayoutNode { Orientation: SplitOrientation.Rows } rowSplit
            || rowSplit.Branches.Count != expectedRows)
        {
            return false;
        }

        foreach (SplitBranch rb in rowSplit.Branches)
        {
            if (rb.Child is not SplitLayoutNode { Orientation: SplitOrientation.Columns } colSplit
                || colSplit.Branches.Count != expectedCols
                || colSplit.Branches.Any(cb => cb.Child is not LeafLayoutNode))
            {
                return false;
            }
        }

        return true;
    }

    private static LayoutNodeDto NodeToDto(LayoutNode node) =>
        node switch
        {
            LeafLayoutNode leaf => new LayoutNodeDto { Kind = "Leaf", Label = leaf.Label },
            CenteredLayoutNode centered => new LayoutNodeDto
            {
                Kind = "Centered",
                WidthPercent = centered.WidthPercent,
                HeightPercent = centered.HeightPercent,
                Child = NodeToDto(centered.Child)
            },
            SplitLayoutNode split => new LayoutNodeDto
            {
                Kind = "Split",
                Orientation = split.Orientation.ToString(),
                Branches = split.Branches
                    .Select(b => new LayoutBranchDto { Weight = b.Weight, Child = NodeToDto(b.Child) })
                    .ToList()
            },
            _ => throw new NotSupportedException($"Unsupported node type: {node.GetType().Name}")
        };

    private static bool TryNodeFromDto(LayoutNodeDto? dto, out LayoutNode? node, out string? error)
    {
        if (dto is null)
        {
            node = null;
            error = "Nút bố cục bị thiếu.";
            return false;
        }

        if (string.Equals(dto.Kind, "Leaf", StringComparison.OrdinalIgnoreCase))
        {
            node = new LeafLayoutNode(dto.Label);
            error = null;
            return true;
        }

        if (string.Equals(dto.Kind, "Centered", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryNodeFromDto(dto.Child, out LayoutNode? child, out error) || child is null)
            {
                node = null;
                return false;
            }

            node = new CenteredLayoutNode(dto.WidthPercent, dto.HeightPercent, child);
            error = null;
            return true;
        }

        if (string.Equals(dto.Kind, "Split", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse(dto.Orientation, true, out SplitOrientation orientation))
            {
                node = null;
                error = $"Hướng chia '{dto.Orientation}' không hợp lệ.";
                return false;
            }

            if (dto.Branches is null || dto.Branches.Count < 2)
            {
                node = null;
                error = "Nút chia phải có ít nhất 2 nhánh.";
                return false;
            }

            var branches = new List<SplitBranch>(dto.Branches.Count);
            foreach (LayoutBranchDto b in dto.Branches)
            {
                if (!TryNodeFromDto(b.Child, out LayoutNode? child, out error) || child is null)
                {
                    node = null;
                    return false;
                }

                branches.Add(new SplitBranch(b.Weight, child));
            }

            node = new SplitLayoutNode(orientation, branches);
            error = null;
            return true;
        }

        node = null;
        error = $"Loại nút bố cục '{dto.Kind}' không được hỗ trợ.";
        return false;
    }
}

public sealed class LayoutPresetEditorSession
{
    public LayoutPresetEditorSession(LayoutDefinition? existing = null)
    {
        OriginalDefinition = existing;
        EditingId = existing?.Id ?? LayoutPresetManager.GenerateCustomId();
        Name = existing?.Name ?? "Bố cục 60:40";

        if (existing is not null && LayoutPresetManager.TryExtractTemplateParameters(existing.Root, out ExtractedPresetParameters? extracted) && extracted is not null)
        {
            Template = extracted.Template;
            PrimaryPercent = extracted.PrimaryPercent;
            MiddlePercent = extracted.MiddlePercent;
            WidthPercent = extracted.WidthPercent;
            HeightPercent = extracted.HeightPercent;
            IsTemplateRecognized = true;
        }
        else
        {
            Template = CustomPresetTemplateKind.TwoColumns;
            PrimaryPercent = 60;
            MiddlePercent = 34;
            WidthPercent = 70;
            HeightPercent = 90;
            IsTemplateRecognized = existing is null;
        }
    }

    public LayoutDefinition? OriginalDefinition { get; }
    public string EditingId { get; }
    public string Name { get; set; }
    public CustomPresetTemplateKind Template { get; private set; }
    public int PrimaryPercent { get; private set; }
    public int MiddlePercent { get; private set; }
    public int WidthPercent { get; private set; }
    public int HeightPercent { get; private set; }
    public bool IsTemplateRecognized { get; }
    public bool GeometryModified { get; private set; }

    public void UpdateGeometry(
        CustomPresetTemplateKind template,
        int primaryPercent,
        int middlePercent,
        int widthPercent,
        int heightPercent)
    {
        if (Template == template
            && PrimaryPercent == primaryPercent
            && MiddlePercent == middlePercent
            && WidthPercent == widthPercent
            && HeightPercent == heightPercent)
        {
            return;
        }

        Template = template;
        PrimaryPercent = primaryPercent;
        MiddlePercent = middlePercent;
        WidthPercent = widthPercent;
        HeightPercent = heightPercent;
        GeometryModified = true;
    }

    public (bool IsValid, LayoutDefinition? Definition, string? ErrorMessage) BuildResult()
    {
        if (string.IsNullOrWhiteSpace(Name))
            return (false, null, "Tên bố cục không được để trống.");

        if (OriginalDefinition is not null && !GeometryModified)
        {
            var preserved = new LayoutDefinition(
                OriginalDefinition.Id,
                Name.Trim(),
                OriginalDefinition.Description,
                OriginalDefinition.Root,
                IsBuiltIn: false);
            (bool ok, string? err) = LayoutEngine.ValidateDefinition(preserved);
            return ok ? (true, preserved, null) : (false, null, err);
        }

        return LayoutPresetManager.BuildFromTemplate(
            EditingId,
            Name,
            Template,
            PrimaryPercent,
            MiddlePercent,
            WidthPercent,
            HeightPercent);
    }
}
