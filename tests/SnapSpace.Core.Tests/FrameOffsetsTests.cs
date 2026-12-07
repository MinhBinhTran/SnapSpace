using SnapSpace.Core.Geometry;
using Xunit;

namespace SnapSpace.Core.Tests;

public class FrameOffsetsTests
{
    [Fact]
    public void AsymmetricFrameOffsetsMatchWorkedExampleAndInvertCleanly()
    {
        var nativeRect = new PhysicalRect(92, 100, 908, 708);
        var visibleRect = new PhysicalRect(100, 100, 900, 700);
        var targetVisible = new PhysicalRect(14, 14, 1000, 700);

        FrameOffsets offsets = FrameOffsets.FromBounds(nativeRect, visibleRect);

        Assert.Equal(new FrameOffsets(8, 0, 8, 8), offsets);

        bool converted = offsets.TryToNativeTarget(targetVisible, out PhysicalRect nativeTarget);
        Assert.True(converted);
        Assert.Equal(new PhysicalRect(6, 14, 1008, 708), nativeTarget);
        Assert.Equal(targetVisible, offsets.ToVisibleFromNative(nativeTarget));
    }

    [Fact]
    public void TryToNativeTargetRejectsOverflow()
    {
        var offsets = new FrameOffsets(10, 0, 10, 0);
        var nearMin = new PhysicalRect(int.MinValue + 2, 0, 100, 100);

        Assert.False(offsets.TryToNativeTarget(nearMin, out _));
    }
}
