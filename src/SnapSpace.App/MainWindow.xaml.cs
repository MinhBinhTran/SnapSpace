using System.Windows;
using System.Windows.Interop;

namespace SnapSpace.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new ShellViewModel();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        int darkModeEnabled = 1;
        int roundedCorners = 2;
        IntPtr handle = new WindowInteropHelper(this).Handle;
        NativeWindowAppearance.SetAttribute(handle, NativeWindowAppearance.UseImmersiveDarkMode, in darkModeEnabled);
        NativeWindowAppearance.SetAttribute(handle, NativeWindowAppearance.WindowCornerPreference, in roundedCorners);
    }
}
