using SnapSpace.Core;
using Xunit;

namespace SnapSpace.Core.Tests;

public class LayoutDefaultsTests
{
    [Fact]
    public void DefaultsMatchApprovedLayoutBaseline()
    {
        Assert.Equal(14, LayoutDefaults.OuterGapDip);
        Assert.Equal(12, LayoutDefaults.InnerGapDip);
        Assert.Equal(67, LayoutDefaults.PrimaryPanePercent);
        Assert.Equal(33, LayoutDefaults.SecondaryPanePercent);
    }
}
