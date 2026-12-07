using System.Runtime.InteropServices;

namespace SnapSpace.App;

internal static class NativeWindowAppearance
{
    internal const int UseImmersiveDarkMode = 20;
    internal const int WindowCornerPreference = 33;

    internal const int CornerDefault = 0;
    internal const int CornerRound = 2;

    internal static void Apply(IntPtr handle, bool useDarkMode, bool useRoundedCorners)
    {
        if (handle == IntPtr.Zero)
            return;

        int darkMode = useDarkMode ? 1 : 0;
        int corners = useRoundedCorners ? CornerRound : CornerDefault;
        SetAttribute(handle, UseImmersiveDarkMode, in darkMode);
        SetAttribute(handle, WindowCornerPreference, in corners);
    }

    internal static void SetAttribute(IntPtr handle, int attribute, in int value)
    {
        // Appearance is optional. The window retains its native appearance if DWM declines.
        _ = DwmSetWindowAttribute(handle, attribute, in value, sizeof(int));
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, in int value, int size);
}
