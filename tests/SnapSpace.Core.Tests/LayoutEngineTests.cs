using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;
using Xunit;

namespace SnapSpace.Core.Tests;

public class LayoutEngineTests
{
    [Fact]
    public void ComputesExactHandbookSampleForSplit67At2560x1400()
    {
        var workArea = new PhysicalRect(0, 0, 2560, 1400);
        LayoutComputationResult result = LayoutEngine.Compute(
            BuiltInLayouts.Split67,
            GapSettings.Default,
            workArea,
            DpiScale.Standard);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Layout);
        Assert.Equal(2, result.Layout.Zones.Count);
        Assert.Equal(14, result.Layout.OuterGapPx);
        Assert.Equal(12, result.Layout.InnerGapPx);
        Assert.Equal(new PhysicalRect(14, 14, 1702, 1386), result.Layout.Zones[0].Bounds);
        Assert.Equal(new PhysicalRect(1714, 14, 2546, 1386), result.Layout.Zones[1].Bounds);
    }

    [Theory]
    [InlineData("split-50", 2)]
    [InlineData("split-67", 2)]
    [InlineData("split-33", 2)]
    [InlineData("three-columns", 3)]
    [InlineData("main-and-two", 3)]
    [InlineData("grid-2x2", 4)]
    [InlineData("top-bottom", 2)]
    [InlineData("full-inset", 1)]
    [InlineData("centered", 1)]
    public void ComputesAllNineBuiltInLayoutsWithoutOverlapOrOverflow(string layoutId, int expectedZones)
    {
        Assert.Equal(9, BuiltInLayouts.All.Count);
        LayoutDefinition? layout = BuiltInLayouts.FindById(layoutId);
        Assert.NotNull(layout);

        var workArea = new PhysicalRect(0, 0, 1920, 1152);
        LayoutComputationResult result = LayoutEngine.Compute(
            layout,
            GapSettings.Default,
            workArea,
            new DpiScale(120, 120));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Layout);
        Assert.Equal(expectedZones, result.Layout.Zones.Count);

        for (int i = 0; i < result.Layout.Zones.Count; i++)
        {
            LayoutZone z = result.Layout.Zones[i];
            Assert.Equal(i, z.Index);
            Assert.True(workArea.Contains(z.Bounds));
            Assert.True(z.NormalizedBounds.Width > 0 && z.NormalizedBounds.Width <= 1.0);
            Assert.True(z.NormalizedBounds.Height > 0 && z.NormalizedBounds.Height <= 1.0);

            for (int j = i + 1; j < result.Layout.Zones.Count; j++)
                Assert.False(z.Bounds.Intersects(result.Layout.Zones[j].Bounds));
        }
    }

    [Fact]
    public void DeterministicRoundingOnOddWidthsPreservesExactInnerGapsAndZeroLostPixels()
    {
        var workArea = new PhysicalRect(0, 0, 1921, 1081);
        LayoutComputationResult result = LayoutEngine.Compute(
            BuiltInLayouts.ThreeColumns,
            new GapSettings(13, 11),
            workArea,
            DpiScale.Standard);

        Assert.True(result.IsSuccess);
        IReadOnlyList<LayoutZone> zones = result.Layout!.Zones;
        Assert.Equal(3, zones.Count);
        Assert.Equal(11, zones[1].Bounds.Left - zones[0].Bounds.Right);
        Assert.Equal(11, zones[2].Bounds.Left - zones[1].Bounds.Right);
        int sumWidths = zones.Sum(z => z.Bounds.Width);
        Assert.Equal(1921 - 26 - 22, sumWidths);
    }

    [Fact]
    public void SupportsZeroAndMaxGapsAndRejectsInvalidInputs()
    {
        var workArea = new PhysicalRect(0, 0, 2560, 1440);

        LayoutComputationResult zero = LayoutEngine.Compute(
            BuiltInLayouts.Split50,
            new GapSettings(0, 0),
            workArea,
            DpiScale.Standard);
        Assert.True(zero.IsSuccess);
        Assert.Equal(0, zero.Layout!.Zones[1].Bounds.Left - zero.Layout.Zones[0].Bounds.Right);

        LayoutComputationResult max = LayoutEngine.Compute(
            BuiltInLayouts.Grid2x2,
            new GapSettings(LayoutGapLimits.MaxOuterGapDip, LayoutGapLimits.MaxInnerGapDip),
            workArea,
            DpiScale.Standard);
        Assert.True(max.IsSuccess);

        Assert.False(LayoutEngine.Compute(BuiltInLayouts.Split50, new GapSettings(-1, 12), workArea, DpiScale.Standard).IsSuccess);
        Assert.False(LayoutEngine.Compute(BuiltInLayouts.Split50, new GapSettings(65, 12), workArea, DpiScale.Standard).IsSuccess);
        Assert.False(LayoutEngine.Compute(BuiltInLayouts.Split50, new GapSettings(14, 49), workArea, DpiScale.Standard).IsSuccess);
        Assert.False(LayoutEngine.Compute(BuiltInLayouts.ThreeColumns, GapSettings.Default, new PhysicalRect(0, 0, 100, 100), DpiScale.Standard).IsSuccess);
    }

    [Fact]
    public void TranslationInvariantAcrossNegativeOriginsTaskbarOffsetsAndAspectRatios()
    {
        var originZero = new PhysicalRect(0, 0, 1920, 1040);
        var shiftedNegative = new PhysicalRect(-1920, 40, 0, 1080);

        LayoutComputationResult a = LayoutEngine.Compute(BuiltInLayouts.MainAndTwo, GapSettings.Default, originZero, DpiScale.Standard);
        LayoutComputationResult b = LayoutEngine.Compute(BuiltInLayouts.MainAndTwo, GapSettings.Default, shiftedNegative, DpiScale.Standard);

        Assert.True(a.IsSuccess && b.IsSuccess);
        for (int i = 0; i < a.Layout!.Zones.Count; i++)
        {
            Assert.Equal(a.Layout.Zones[i].Bounds.Offset(-1920, 40), b.Layout!.Zones[i].Bounds);
            Assert.Equal(a.Layout.Zones[i].NormalizedBounds, b.Layout.Zones[i].NormalizedBounds);
        }

        var ultrawide = new PhysicalRect(0, 0, 3440, 1400);
        var portrait = new PhysicalRect(0, 0, 1080, 1880);
        Assert.True(LayoutEngine.Compute(BuiltInLayouts.MainAndTwo, GapSettings.Default, ultrawide, DpiScale.Standard).IsSuccess);
        Assert.True(LayoutEngine.Compute(BuiltInLayouts.TopBottom, GapSettings.Default, portrait, DpiScale.Standard).IsSuccess);
    }

    [Theory]
    [InlineData(96, 14, 12)]
    [InlineData(120, 18, 15)]
    [InlineData(144, 21, 18)]
    [InlineData(168, 25, 21)]
    [InlineData(192, 28, 24)]
    public void ScalesGapsOnceAcrossAllFiveDpiScales(int dpi, int expectedOuterPx, int expectedInnerPx)
    {
        var workArea = new PhysicalRect(0, 0, 2560, 1440);
        LayoutComputationResult result = LayoutEngine.Compute(
            BuiltInLayouts.Split67,
            GapSettings.Default,
            workArea,
            new DpiScale(dpi, dpi));

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedOuterPx, result.Layout!.OuterGapPx);
        Assert.Equal(expectedInnerPx, result.Layout.InnerGapPx);
        Assert.Equal(expectedOuterPx, result.Layout.Zones[0].Bounds.Left);
        Assert.Equal(expectedInnerPx, result.Layout.Zones[1].Bounds.Left - result.Layout.Zones[0].Bounds.Right);
    }
}
