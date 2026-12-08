using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using SnapSpace.App.Themes;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Interaction;

namespace SnapSpace.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel viewModel;

    public MainWindow()
        : this(new MainViewModel())
    {
    }

    internal MainWindow(MainViewModel viewModel)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        this.viewModel.ThemeChanged += OnThemeChanged;
        this.viewModel.PropertyChanged += OnViewModelPropertyChanged;
        DataContext = this.viewModel;
    }

    internal MainWindow(MainViewModel viewModel, bool smokeExitOnClose, Action? onHiddenToTray)
        : this(viewModel)
    {
        _ = smokeExitOnClose;
        _ = onHiddenToTray;
    }

    public void AllowExplicitClose()
    {
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyNativeChromeAppearance();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        ApplyNativeChromeAppearance();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox)
            viewModel.ClearStatus();
    }

    protected override void OnClosed(EventArgs e)
    {
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel.ThemeChanged -= OnThemeChanged;
        DataContext = null;
        viewModel.Dispose();
        base.OnClosed(e);
    }

    private void OnWorkspaceMonitorClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: WorkspaceMonitorCanvasItem item })
            viewModel.SelectMonitor(item.Monitor);
    }

    private void OnHotkeyBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { Tag: string actionTag } || !Enum.TryParse(actionTag, out HotkeyAction action))
            return;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        e.Handled = true;
        if (key == Key.Escape)
        {
            Keyboard.ClearFocus();
            return;
        }

        ModifierKeys mods = Keyboard.Modifiers;
        HotkeyModifiers hkMods = HotkeyModifiers.None;
        if (mods.HasFlag(ModifierKeys.Control))
            hkMods |= HotkeyModifiers.Control;
        if (mods.HasFlag(ModifierKeys.Alt))
            hkMods |= HotkeyModifiers.Alt;
        if (mods.HasFlag(ModifierKeys.Shift))
            hkMods |= HotkeyModifiers.Shift;
        if (mods.HasFlag(ModifierKeys.Windows))
            hkMods |= HotkeyModifiers.Win;

        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        viewModel.UpdateHotkey(action, new HotkeyGesture(hkMods, vk));
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(MainViewModel.ActiveTab), StringComparison.Ordinal))
            MainScrollViewer?.ScrollToVerticalOffset(0);
    }

    private void OnThemeChanged(object? sender, AppThemeMode mode) => ApplyNativeChromeAppearance();

    private void ApplyNativeChromeAppearance()
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
            return;

        bool isDark = ThemeManager.ResolveIsDark(viewModel.SelectedThemeMode);
        bool useRounded = WindowState != WindowState.Maximized;
        NativeWindowAppearance.Apply(handle, isDark, useRounded);
    }
}
