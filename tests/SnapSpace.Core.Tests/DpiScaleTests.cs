using SnapSpace.Core.Geometry;
using Xunit;

namespace SnapSpace.Core.Tests;

public class DpiScaleTests
{
    [Theory]
    [InlineData(14, 96, 14)]
    [InlineData(12, 96, 12)]
    [InlineData(14, 120, 18)]
    [InlineData(12, 120, 15)]
    [InlineData(14, 144, 21)]
    [InlineData(12, 144, 18)]
    [InlineData(14, 168, 25)]
    [InlineData(12, 168, 21)]
    [InlineData(14, 192, 28)]
    [InlineData(12, 192, 24)]
    [InlineData(0, 144, 0)]
    public void ConvertsDipToPhysicalPixelsAcrossStandardScales(int dip, int dpi, int expectedPx)
    {
        Assert.Equal(expectedPx, DpiScale.DipToPhysicalPixels(dip, dpi));
    }

    [Fact]
    public void RejectsNegativeDipOrNonPositiveDpi()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DpiScale.DipToPhysicalPixels(-1, 96));
        Assert.Throws<ArgumentOutOfRangeException>(() => DpiScale.DipToPhysicalPixels(12, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => DpiScale.DipToPhysicalPixels(12, -96));
    }
}
