namespace SnapSpace.Core.Geometry;

/// <summary>
/// Per-edge difference between a window's native GetWindowRect bounds and its visible DWM frame bounds.
/// </summary>
public readonly record struct FrameOffsets(int Left, int Top, int Right, int Bottom)
{
    public static FrameOffsets Zero => new(0, 0, 0, 0);

    public static FrameOffsets FromBounds(PhysicalRect nativeRect, PhysicalRect visibleRect) =>
        new(
            checked(visibleRect.Left - nativeRect.Left),
            checked(visibleRect.Top - nativeRect.Top),
            checked(nativeRect.Right - visibleRect.Right),
            checked(nativeRect.Bottom - visibleRect.Bottom));

    public PhysicalRect ToNativeTarget(PhysicalRect targetVisible) =>
        new(
            checked(targetVisible.Left - Left),
            checked(targetVisible.Top - Top),
            checked(targetVisible.Right + Right),
            checked(targetVisible.Bottom + Bottom));

    public bool TryToNativeTarget(PhysicalRect targetVisible, out PhysicalRect nativeTarget)
    {
        if (!targetVisible.IsValid)
        {
            nativeTarget = default;
            return false;
        }

        long left = (long)targetVisible.Left - Left;
        long top = (long)targetVisible.Top - Top;
        long right = (long)targetVisible.Right + Right;
        long bottom = (long)targetVisible.Bottom + Bottom;

        if (left < int.MinValue || left > int.MaxValue
            || top < int.MinValue || top > int.MaxValue
            || right < int.MinValue || right > int.MaxValue
            || bottom < int.MinValue || bottom > int.MaxValue)
        {
            nativeTarget = default;
            return false;
        }

        nativeTarget = new PhysicalRect((int)left, (int)top, (int)right, (int)bottom);
        return nativeTarget.IsValid;
    }

    public PhysicalRect ToVisibleFromNative(PhysicalRect nativeRect) =>
        new(
            checked(nativeRect.Left + Left),
            checked(nativeRect.Top + Top),
            checked(nativeRect.Right - Right),
            checked(nativeRect.Bottom - Bottom));
}
