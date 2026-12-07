using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using SnapSpace.App.Themes;
using SnapSpace.App.ViewModels;

namespace SnapSpace.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel;
    private HwndSource? hwndSource;

    public MainWindow()
    {
        InitializeComponent();
        viewModel = new MainViewModel();
        viewModel.ThemeChanged += OnThemeChanged;
        DataContext = viewModel;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyNativeChromeAppearance();

        IntPtr handle = new WindowInteropHelper(this).Handle;
        hwndSource = HwndSource.FromHwnd(handle);
        hwndSource?.AddHook(WndProc);
        viewModel.InitializeInteraction(handle);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        ApplyNativeChromeAppearance();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            viewModel.ClearStatus();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (hwndSource is { IsDisposed: false })
            hwndSource.RemoveHook(WndProc);
        hwndSource = null;

        viewModel.DisposeInteraction();
        viewModel.ThemeChanged -= OnThemeChanged;
        base.OnClosed(e);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (viewModel.HandleWindowMessage(msg, wParam))
            handled = true;

        return IntPtr.Zero;
    }

    private void OnThemeChanged(object? sender, AppThemeMode mode) => ApplyNativeChromeAppearance();

    private void ApplyNativeChromeAppearance()
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        bool isDark = ThemeManager.ResolveIsDark(viewModel.SelectedThemeMode);
        bool useRounded = WindowState != WindowState.Maximized;
        NativeWindowAppearance.Apply(handle, isDark, useRounded);
    }
}
