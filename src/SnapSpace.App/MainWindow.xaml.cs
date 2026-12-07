using System.ComponentModel;
using System.Runtime.InteropServices;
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
    private const int WmSettingChange = 0x001A;
    private const int WmDisplayChange = 0x007E;
    private const int WmPowerBroadcast = 0x0218;
    private const int WmDeviceChange = 0x0219;
    private const int WmDpiChanged = 0x02E0;
    private const int SpiSetWorkArea = 0x002F;
    private const int PbtApmResumeSuspend = 0x0007;
    private const int PbtApmResumeAutomatic = 0x0012;
    private const int PbtPowerSettingChange = 0x8013;
    private const int DbtDevNodesChanged = 0x0007;
    private static readonly Guid GuidLidSwitchStateChange = new("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");
    private static readonly Guid GuidConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    private readonly MainViewModel viewModel;
    private readonly bool smokeExitOnClose;
    private readonly Action? onHiddenToTray;
    private HwndSource? hwndSource;
    private IntPtr lidPowerNotifyHandle;
    private IntPtr displayPowerNotifyHandle;
    private bool allowExplicitClose;

    public MainWindow()
        : this(new MainViewModel(), false, null)
    {
    }

    internal MainWindow(MainViewModel viewModel, bool smokeExitOnClose, Action? onHiddenToTray)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.smokeExitOnClose = smokeExitOnClose;
        this.onHiddenToTray = onHiddenToTray;

        InitializeComponent();
        this.viewModel.ThemeChanged += OnThemeChanged;
        this.viewModel.PropertyChanged += OnViewModelPropertyChanged;
        DataContext = this.viewModel;
    }

    public void AllowExplicitClose() => allowExplicitClose = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyNativeChromeAppearance();

        IntPtr handle = new WindowInteropHelper(this).Handle;
        hwndSource = HwndSource.FromHwnd(handle);
        hwndSource?.AddHook(WndProc);
        RegisterDisplayPowerNotifications(handle);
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
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox)
            viewModel.ClearStatus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (allowExplicitClose)
        {
            base.OnClosing(e);
            return;
        }

        if (!smokeExitOnClose && viewModel.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            onHiddenToTray?.Invoke();
            return;
        }

        // When CloseToTray is disabled (or smokeExitOnClose is set), closing the main window exits explicitly.
        e.Cancel = true;
        allowExplicitClose = true;
        Dispatcher.BeginInvoke(() => viewModel.ExitApplicationCommand.Execute(null));
    }

    protected override void OnClosed(EventArgs e)
    {
        UnregisterDisplayPowerNotifications();
        if (hwndSource is { IsDisposed: false })
            hwndSource.RemoveHook(WndProc);
        hwndSource = null;

        viewModel.DisposeInteraction();
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        viewModel.ThemeChanged -= OnThemeChanged;
        base.OnClosed(e);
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

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (viewModel.HandleWindowMessage(msg, wParam))
        {
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WmSettingChange)
        {
            viewModel.RefreshSystemThemeIfActive();
            if (wParam.ToInt32() == SpiSetWorkArea)
                viewModel.NotifyDisplayEnvironmentEvent("WorkAreaChanged");
        }
        else if (msg == WmDisplayChange)
        {
            viewModel.NotifyDisplayEnvironmentEvent("WM_DISPLAYCHANGE");
        }
        else if (msg == WmDpiChanged)
        {
            viewModel.NotifyDisplayEnvironmentEvent("WM_DPICHANGED");
        }
        else if (msg == WmPowerBroadcast)
        {
            int pbt = wParam.ToInt32();
            if (pbt is PbtApmResumeAutomatic or PbtApmResumeSuspend or PbtPowerSettingChange)
                viewModel.NotifyDisplayEnvironmentEvent("WM_POWERBROADCAST");
        }
        else if (msg == WmDeviceChange && wParam.ToInt32() == DbtDevNodesChanged)
        {
            viewModel.NotifyDisplayEnvironmentEvent("WM_DEVICECHANGE");
        }

        return IntPtr.Zero;
    }

    private void RegisterDisplayPowerNotifications(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            return;

        Guid lidGuid = GuidLidSwitchStateChange;
        Guid dispGuid = GuidConsoleDisplayState;
        lidPowerNotifyHandle = RegisterPowerSettingNotification(handle, ref lidGuid, 0);
        displayPowerNotifyHandle = RegisterPowerSettingNotification(handle, ref dispGuid, 0);
    }

    private void UnregisterDisplayPowerNotifications()
    {
        if (lidPowerNotifyHandle != IntPtr.Zero)
        {
            _ = UnregisterPowerSettingNotification(lidPowerNotifyHandle);
            lidPowerNotifyHandle = IntPtr.Zero;
        }

        if (displayPowerNotifyHandle != IntPtr.Zero)
        {
            _ = UnregisterPowerSettingNotification(displayPowerNotifyHandle);
            displayPowerNotifyHandle = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid powerSettingGuid, uint flags);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(IntPtr handle);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(MainViewModel.ActiveTab), StringComparison.Ordinal))
            MainScrollViewer.ScrollToVerticalOffset(0);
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
