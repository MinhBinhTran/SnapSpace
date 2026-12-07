namespace SnapSpace.Core.Layouts;

public static class BuiltInLayouts
{
    public static LayoutDefinition Split50 { get; } = new(
        "split-50",
        "50:50",
        "Hai cột bằng nhau",
        new SplitLayoutNode(
            SplitOrientation.Columns,
            [
                new SplitBranch(50, new LeafLayoutNode("Trái")),
                new SplitBranch(50, new LeafLayoutNode("Phải"))
            ]));

    public static LayoutDefinition Split67 { get; } = new(
        "split-67",
        "67:33",
        "Trái lớn, phải nhỏ (mặc định)",
        new SplitLayoutNode(
            SplitOrientation.Columns,
            [
                new SplitBranch(LayoutDefaults.PrimaryPanePercent, new LeafLayoutNode("Chính")),
                new SplitBranch(LayoutDefaults.SecondaryPanePercent, new LeafLayoutNode("Phụ"))
            ]));

    public static LayoutDefinition Split33 { get; } = new(
        "split-33",
        "33:67",
        "Trái nhỏ, phải lớn",
        new SplitLayoutNode(
            SplitOrientation.Columns,
            [
                new SplitBranch(LayoutDefaults.SecondaryPanePercent, new LeafLayoutNode("Phụ")),
                new SplitBranch(LayoutDefaults.PrimaryPanePercent, new LeafLayoutNode("Chính"))
            ]));

    public static LayoutDefinition ThreeColumns { get; } = new(
        "three-columns",
        "Ba cột",
        "Ba cột bằng nhau",
        new SplitLayoutNode(
            SplitOrientation.Columns,
            [
                new SplitBranch(1, new LeafLayoutNode("Cột 1")),
                new SplitBranch(1, new LeafLayoutNode("Cột 2")),
                new SplitBranch(1, new LeafLayoutNode("Cột 3"))
            ]));

    public static LayoutDefinition MainAndTwo { get; } = new(
        "main-and-two",
        "Một lớn, hai nhỏ",
        "Trái 67%, phải 33% chia trên/dưới",
        new SplitLayoutNode(
            SplitOrientation.Columns,
            [
                new SplitBranch(LayoutDefaults.PrimaryPanePercent, new LeafLayoutNode("Chính")),
                new SplitBranch(
                    LayoutDefaults.SecondaryPanePercent,
                    new SplitLayoutNode(
                        SplitOrientation.Rows,
                        [
                            new SplitBranch(50, new LeafLayoutNode("Phụ trên")),
                            new SplitBranch(50, new LeafLayoutNode("Phụ dưới"))
                        ]))
            ]));

    public static LayoutDefinition Grid2x2 { get; } = new(
        "grid-2x2",
        "Bốn cửa sổ",
        "Lưới 2 hàng x 2 cột",
        new SplitLayoutNode(
            SplitOrientation.Rows,
            [
                new SplitBranch(
                    50,
                    new SplitLayoutNode(
                        SplitOrientation.Columns,
                        [
                            new SplitBranch(50, new LeafLayoutNode("Trên trái")),
                            new SplitBranch(50, new LeafLayoutNode("Trên phải"))
                        ])),
                new SplitBranch(
                    50,
                    new SplitLayoutNode(
                        SplitOrientation.Columns,
                        [
                            new SplitBranch(50, new LeafLayoutNode("Dưới trái")),
                            new SplitBranch(50, new LeafLayoutNode("Dưới phải"))
                        ]))
            ]));

    public static LayoutDefinition TopBottom { get; } = new(
        "top-bottom",
        "Trên / Dưới",
        "Hai hàng bằng nhau",
        new SplitLayoutNode(
            SplitOrientation.Rows,
            [
                new SplitBranch(50, new LeafLayoutNode("Trên")),
                new SplitBranch(50, new LeafLayoutNode("Dưới"))
            ]));

    public static LayoutDefinition FullInset { get; } = new(
        "full-inset",
        "Toàn vùng có viền",
        "Một vùng toàn vùng làm việc có lề ngoài",
        new LeafLayoutNode("Toàn vùng"));

    public static LayoutDefinition Centered { get; } = new(
        "centered",
        "Căn giữa",
        "Một vùng căn giữa (70% rộng, 90% cao)",
        new CenteredLayoutNode(70, 90, new LeafLayoutNode("Giữa")));

    public static LayoutDefinition Default => Split67;

    public static IReadOnlyList<LayoutDefinition> All { get; } =
    [
        Split67,
        Split50,
        Split33,
        ThreeColumns,
        MainAndTwo,
        Grid2x2,
        TopBottom,
        FullInset,
        Centered
    ];

    public static LayoutDefinition? FindById(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : All.FirstOrDefault(layout => string.Equals(layout.Id, id, StringComparison.OrdinalIgnoreCase));
}
