using SnapSpace.Core.Geometry;
using Xunit;

namespace SnapSpace.Core.Tests;

public class PhysicalRectTests
{
    [Fact]
    public void SupportsSignedNegativeCoordinatesAndExactDimensions()
    {
        var rect = new PhysicalRect(-1920, -200, 0, 880);

        Assert.True(rect.IsValid);
        Assert.False(rect.IsEmpty);
        Assert.Equal(1920, rect.Width);
        Assert.Equal(1080, rect.Height);
    }

    [Theory]
    [InlineData(0, 0, 0, 100)]
    [InlineData(0, 0, 100, 0)]
    [InlineData(100, 0, 50, 100)]
    [InlineData(0, 100, 100, 50)]
    public void RejectsZeroOrInvertedBounds(int left, int top, int right, int bottom)
    {
        var rect = new PhysicalRect(left, top, right, bottom);

        Assert.False(rect.IsValid);
        Assert.True(rect.IsEmpty);
    }

    [Fact]
    public void RejectsOverflowInTryFromLocationAndSizeAndMaxIntDifference()
    {
        Assert.False(PhysicalRect.TryFromLocationAndSize(int.MaxValue - 10, 0, 100, 50, out _));
        Assert.False(PhysicalRect.TryFromLocationAndSize(0, 0, 0, 50, out _));
        Assert.False(PhysicalRect.TryFromLocationAndSize(0, 0, 50, -1, out _));

        var extreme = new PhysicalRect(-100, 0, int.MaxValue, 100);
        Assert.False(extreme.IsValid);
    }

    [Fact]
    public void ComputesContainsIntersectsOffsetAndEdgeDeviation()
    {
        var outer = new PhysicalRect(-1000, 0, 920, 1080);
        var inner = new PhysicalRect(-986, 14, -10, 1066);
        var shifted = inner.Offset(10, -4);

        Assert.True(outer.Contains(inner));
        Assert.True(outer.Intersects(inner));
        Assert.Equal(new PhysicalRect(-976, 10, 0, 1062), shifted);
        Assert.Equal(10, inner.MaxEdgeDeviation(shifted));
    }
}
