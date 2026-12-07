namespace SnapSpace.Core.Geometry;

/// <summary>
/// Signed physical-pixel rectangle using Win32 inclusive Left/Top and exclusive Right/Bottom coordinates.
/// </summary>
public readonly record struct PhysicalRect(int Left, int Top, int Right, int Bottom)
{
    public long WidthLong => (long)Right - Left;

    public long HeightLong => (long)Bottom - Top;

    public int Width => checked(Right - Left);

    public int Height => checked(Bottom - Top);

    public bool IsEmpty => Right <= Left || Bottom <= Top;

    public bool IsValid =>
        Right > Left
        && Bottom > Top
        && WidthLong <= int.MaxValue
        && HeightLong <= int.MaxValue;

    public static bool TryFromLocationAndSize(int left, int top, int width, int height, out PhysicalRect rect)
    {
        if (width <= 0 || height <= 0)
        {
            rect = default;
            return false;
        }

        long right = (long)left + width;
        long bottom = (long)top + height;
        if (right < int.MinValue || right > int.MaxValue || bottom < int.MinValue || bottom > int.MaxValue)
        {
            rect = default;
            return false;
        }

        rect = new PhysicalRect(left, top, (int)right, (int)bottom);
        return rect.IsValid;
    }

    public bool Contains(PhysicalRect other) =>
        IsValid
        && other.IsValid
        && other.Left >= Left
        && other.Top >= Top
        && other.Right <= Right
        && other.Bottom <= Bottom;

    public bool Intersects(PhysicalRect other) =>
        IsValid
        && other.IsValid
        && Left < other.Right
        && Right > other.Left
        && Top < other.Bottom
        && Bottom > other.Top;

    public PhysicalRect Offset(int dx, int dy) =>
        new(checked(Left + dx), checked(Top + dy), checked(Right + dx), checked(Bottom + dy));

    public bool TryOffset(int dx, int dy, out PhysicalRect rect)
    {
        long left = (long)Left + dx;
        long top = (long)Top + dy;
        long right = (long)Right + dx;
        long bottom = (long)Bottom + dy;

        if (left < int.MinValue || left > int.MaxValue
            || top < int.MinValue || top > int.MaxValue
            || right < int.MinValue || right > int.MaxValue
            || bottom < int.MinValue || bottom > int.MaxValue)
        {
            rect = default;
            return false;
        }

        rect = new PhysicalRect((int)left, (int)top, (int)right, (int)bottom);
        return rect.IsValid;
    }

    public int MaxEdgeDeviation(PhysicalRect other)
    {
        long dLeft = Math.Abs((long)Left - other.Left);
        long dTop = Math.Abs((long)Top - other.Top);
        long dRight = Math.Abs((long)Right - other.Right);
        long dBottom = Math.Abs((long)Bottom - other.Bottom);

        long max = Math.Max(Math.Max(dLeft, dTop), Math.Max(dRight, dBottom));
        return max >= int.MaxValue ? int.MaxValue : (int)max;
    }
}
