using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Settings;
using Xunit;

namespace SnapSpace.Core.Tests;

public class LayoutPresetManagerTests
{
    [Fact]
    public void BuildsValid6040And7525AndMultiZoneCustomPresets()
    {
        var workArea = new PhysicalRect(0, 0, 2000, 1200);

        (bool ok60, LayoutDefinition? d60, _) = LayoutPresetManager.BuildFromTemplate(
            "custom-6040",
            "60:40",
            CustomPresetTemplateKind.TwoColumns,
            primaryPercent: 60);
        Assert.True(ok60);
        Assert.NotNull(d60);
        Assert.False(d60.IsBuiltIn);

        LayoutComputationResult c60 = LayoutEngine.Compute(d60, GapSettings.Default, workArea, DpiScale.Standard);
        Assert.True(c60.IsSuccess);
        Assert.Equal(2, c60.Layout!.Zones.Count);
        Assert.True(c60.Layout.Zones[0].Bounds.Width > c60.Layout.Zones[1].Bounds.Width);

        (bool ok75, LayoutDefinition? d75, _) = LayoutPresetManager.BuildFromTemplate(
            "custom-7525",
            "75:25",
            CustomPresetTemplateKind.TwoColumns,
            primaryPercent: 75);
        Assert.True(ok75);
        Assert.NotNull(d75);
        LayoutComputationResult c75 = LayoutEngine.Compute(d75, GapSettings.Default, workArea, DpiScale.Standard);
        Assert.True(c75.IsSuccess);

        (bool okGrid, LayoutDefinition? dGrid, _) = LayoutPresetManager.BuildFromTemplate(
            "custom-3x2",
            "6 vùng",
            CustomPresetTemplateKind.Grid3x2);
        Assert.True(okGrid);
        LayoutComputationResult cGrid = LayoutEngine.Compute(dGrid!, GapSettings.Default, workArea, DpiScale.Standard);
        Assert.True(cGrid.IsSuccess);
        Assert.Equal(6, cGrid.Layout!.Zones.Count);
    }

    [Fact]
    public void RejectsInvalidRatiosNamesAndBuiltInCollisions()
    {
        Assert.False(LayoutPresetManager.BuildFromTemplate("c1", "", CustomPresetTemplateKind.TwoColumns, 60).IsValid);
        Assert.False(LayoutPresetManager.BuildFromTemplate("split-67", "Overwrite", CustomPresetTemplateKind.TwoColumns, 60).IsValid);
        Assert.False(LayoutPresetManager.BuildFromTemplate("c2", "BadRatio", CustomPresetTemplateKind.TwoColumns, 10).IsValid);
        Assert.False(LayoutPresetManager.BuildFromTemplate("c3", "BadRatio", CustomPresetTemplateKind.TwoColumns, 95).IsValid);
        Assert.False(LayoutPresetManager.BuildFromTemplate("c4", "Bad3Col", CustomPresetTemplateKind.ThreeColumns, 50, 50).IsValid);
    }

    [Fact]
    public void DuplicatesBuiltInWithoutModifyingOriginalAndSkipsCorruptDtos()
    {
        LayoutDefinition copy = LayoutPresetManager.Duplicate(BuiltInLayouts.Split67, BuiltInLayouts.All);
        Assert.False(copy.IsBuiltIn);
        Assert.NotEqual(BuiltInLayouts.Split67.Id, copy.Id);
        Assert.True(BuiltInLayouts.Split67.IsBuiltIn);

        CustomLayoutDto validDto = LayoutPresetManager.ToDto(copy);
        var corruptDto = new CustomLayoutDto { Id = "corrupt-1", Name = "", Root = new LayoutNodeDto { Kind = "Invalid" } };
        var duplicateIdDto = LayoutPresetManager.ToDto(copy);

        (IReadOnlyList<LayoutDefinition> loaded, IReadOnlyList<string> warnings) =
            LayoutPresetManager.LoadCustomPresets([validDto, corruptDto, duplicateIdDto]);

        Assert.Single(loaded);
        Assert.Equal(2, warnings.Count);
    }

    [Fact]
    public void ResolvesPreferredLayoutSafelyWhenMonitorOrPresetMissing()
    {
        var prefs = new Dictionary<string, string>
        {
            ["MON1"] = "split-50",
            ["MON2"] = "deleted-preset"
        };

        Assert.Equal("split-50", LayoutPresetManager.ResolvePreferredLayoutId("MON1", prefs, BuiltInLayouts.All));
        Assert.Equal("split-67", LayoutPresetManager.ResolvePreferredLayoutId("MON2", prefs, BuiltInLayouts.All));
        Assert.Equal("split-67", LayoutPresetManager.ResolvePreferredLayoutId("MISSING", prefs, BuiltInLayouts.All));
    }

    [Theory]
    [InlineData(CustomPresetTemplateKind.FullInset, 1)]
    [InlineData(CustomPresetTemplateKind.Centered, 1)]
    [InlineData(CustomPresetTemplateKind.TwoColumns, 2)]
    [InlineData(CustomPresetTemplateKind.TwoRows, 2)]
    [InlineData(CustomPresetTemplateKind.ThreeColumns, 3)]
    [InlineData(CustomPresetTemplateKind.MainAndTwoSide, 3)]
    [InlineData(CustomPresetTemplateKind.MainAndThreeSide, 4)]
    [InlineData(CustomPresetTemplateKind.Grid2x2, 4)]
    [InlineData(CustomPresetTemplateKind.MainAndFourSide, 5)]
    [InlineData(CustomPresetTemplateKind.Grid3x2, 6)]
    [InlineData(CustomPresetTemplateKind.Grid2x3, 6)]
    [InlineData(CustomPresetTemplateKind.MainAndSixSide, 7)]
    [InlineData(CustomPresetTemplateKind.Grid4x2, 8)]
    [InlineData(CustomPresetTemplateKind.Grid2x4, 8)]
    public void SupportsFullOneToEightZoneTemplatesAndRestoresExactParameters(
        CustomPresetTemplateKind template,
        int expectedZones)
    {
        (bool ok, LayoutDefinition? def, string? err) = LayoutPresetManager.BuildFromTemplate(
            $"custom-{template}",
            $"Mẫu {template}",
            template,
            primaryPercent: 72,
            middlePercent: 18,
            widthPercent: 80,
            heightPercent: 85);

        Assert.True(ok, err);
        Assert.NotNull(def);

        LayoutComputationResult computed = LayoutEngine.Compute(
            def,
            GapSettings.Default,
            new PhysicalRect(0, 0, 2560, 1440),
            DpiScale.Standard);
        Assert.True(computed.IsSuccess);
        Assert.Equal(expectedZones, computed.Layout!.Zones.Count);

        Assert.True(LayoutPresetManager.TryExtractTemplateParameters(def.Root, out ExtractedPresetParameters? extracted));
        Assert.NotNull(extracted);
        Assert.Equal(template, extracted.Template);

        if (template is CustomPresetTemplateKind.TwoColumns or CustomPresetTemplateKind.TwoRows
            or CustomPresetTemplateKind.ThreeColumns or CustomPresetTemplateKind.MainAndTwoSide
            or CustomPresetTemplateKind.MainAndThreeSide or CustomPresetTemplateKind.MainAndFourSide
            or CustomPresetTemplateKind.MainAndSixSide)
        {
            Assert.Equal(72, extracted.PrimaryPercent);
        }

        if (template == CustomPresetTemplateKind.ThreeColumns)
            Assert.Equal(18, extracted.MiddlePercent);

        if (template == CustomPresetTemplateKind.Centered)
        {
            Assert.Equal(80, extracted.WidthPercent);
            Assert.Equal(85, extracted.HeightPercent);
        }
    }

    [Fact]
    public void EditorSessionPreservesGeometryOnNoOpSaveAndRenameOnly()
    {
        (bool ok, LayoutDefinition? original, _) = LayoutPresetManager.BuildFromTemplate(
            "custom-keep",
            "Gốc 75:25",
            CustomPresetTemplateKind.TwoColumns,
            primaryPercent: 75);
        Assert.True(ok);
        Assert.NotNull(original);

        // Opening and saving without changes preserves exact template & geometry.
        var sessionNoOp = new LayoutPresetEditorSession(original);
        Assert.Equal(CustomPresetTemplateKind.TwoColumns, sessionNoOp.Template);
        Assert.Equal(75, sessionNoOp.PrimaryPercent);
        (bool saveNoOp, LayoutDefinition? savedNoOp, _) = sessionNoOp.BuildResult();
        Assert.True(saveNoOp);
        Assert.Equal(original.Root, savedNoOp!.Root);
        Assert.Equal(original.Description, savedNoOp.Description);

        // Renaming only preserves exact geometry even for an unrecognized custom tree.
        var customTree = new LayoutDefinition(
            "custom-complex",
            "Phức tạp",
            "Cây tùy biến",
            new SplitLayoutNode(
                SplitOrientation.Columns,
                [
                    new SplitBranch(25, new LeafLayoutNode()),
                    new SplitBranch(75, new LeafLayoutNode())
                ]),
            IsBuiltIn: false);

        var sessionRename = new LayoutPresetEditorSession(customTree);
        sessionRename.Name = "Phức tạp đã đổi tên";
        (bool saveRename, LayoutDefinition? renamed, _) = sessionRename.BuildResult();
        Assert.True(saveRename);
        Assert.Equal("Phức tạp đã đổi tên", renamed!.Name);
        Assert.Equal(customTree.Root, renamed.Root);
        Assert.Equal(customTree.Description, renamed.Description);
    }
}
