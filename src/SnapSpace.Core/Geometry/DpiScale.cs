namespace SnapSpace.Core.Geometry;

/// <summary>
/// Monitor DPI scale and deterministic DIP-to-physical-pixel conversion (96 DPI baseline).
/// </summary>
public readonly record struct DpiScale(int DpiX, int DpiY)
{
    public const int StandardDpi = 96;

    public static DpiScale Standard => new(StandardDpi, StandardDpi);

    public bool IsValid => DpiX >= 48 && DpiY >= 48 && DpiX <= 960 && DpiY <= 960;

    /// <summary>
    /// Converts a non-negative DIP value at 96 DPI to physical pixels using round-to-nearest, tie away from zero.
    /// </summary>
    public static int DipToPhysicalPixels(int dip, int dpi)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);

        return checked((int)(((long)dip * dpi + (StandardDpi / 2L)) / StandardDpi));
    }

    public int ScaleX(int dip) => DipToPhysicalPixels(dip, DpiX);

    public int ScaleY(int dip) => DipToPhysicalPixels(dip, DpiY);
}
