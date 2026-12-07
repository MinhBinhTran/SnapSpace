using System.Runtime.InteropServices;

namespace SnapSpace.App;

internal static class NativeWindowAppearance
{
    internal const int UseImmersiveDarkMode = 20;
    internal const int WindowCornerPreference = 33;

    internal static void SetAttribute(IntPtr handle, int attribute, in int value)
    {
        // Appearance is optional. The window retains its native appearance if DWM declines.
        _ = DwmSetWindowAttribute(handle, attribute, in value, sizeof(int));
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, in int value, int size);
}
