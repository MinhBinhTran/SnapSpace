using System.Windows;
using SnapSpace.App.SystemTray;
using SnapSpace.App.Themes;
using SnapSpace.App.ViewModels;
using SnapSpace.Windows;
using SnapSpace.Windows.Integration;
using SnapSpace.Windows.Native;
using SnapSpace.Windows.Storage;

namespace SnapSpace.App;

public partial class App : Application
{
    private SingleInstance? instance;
    private MainViewModel? mainViewModel;
    private MainWindow? mainWindow;
    private TrayIconService? trayIcon;
    private bool isMainWindowClosed;
    private bool isExiting;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        (bool startMinimizedArg, string? settingsDir, bool smokeExitOnClose, bool shutdownRunning) = ParseArgs(e.Args);
        if (shutdownRunning)
        {
            _ = SingleInstance.TrySignalShutdown("SnapSpace");
            Shutdown(0);
            return;
        }

        instance = SingleInstance.TryAcquire("SnapSpace");
        if (instance is null)
        {
            Shutdown(0);
            return;
        }

        var settingsStore = new SettingsStore(settingsDir);
        var startupService = new StartupRegistrationService();
        SettingsLoadResult loadResult = await settingsStore.LoadAsync();

        ThemeManager.ApplyTheme(this, AppThemeMode.Dark);
        mainViewModel = new MainViewModel(new Win32WindowPlatform(), settingsStore, startupService);
        mainViewModel.ApplyLoadedSettings(loadResult);
        mainViewModel.ExitRequested += (_, _) => RequestExplicitExit();
        mainViewModel.DisplayProfileNotificationRequested += (_, args) =>
            Dispatcher.BeginInvoke(() => trayIcon?.ShowBalloon(args.Title, args.Message));

        mainWindow = new MainWindow(mainViewModel, smokeExitOnClose, OnHiddenToTray);
        mainWindow.Closed += (_, _) => isMainWindowClosed = true;
        MainWindow = mainWindow;

        trayIcon = new TrayIconService(() => mainViewModel?.CanUndo ?? false);
        trayIcon.OpenRequested += (_, _) => Dispatcher.BeginInvoke(ShowAndActivateMainWindow);
        trayIcon.QuickLayoutRequested += (_, _) => Dispatcher.BeginInvoke(() => mainViewModel?.OpenQuickLayoutPopup());
        trayIcon.UndoRequested += (_, _) => Dispatcher.BeginInvoke(async () =>
        {
            if (mainViewModel is not null)
                await mainViewModel.UndoAsync();
        });
        trayIcon.SettingsRequested += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (mainViewModel is not null)
                mainViewModel.ActiveTab = AppTab.Settings;
            ShowAndActivateMainWindow();
        });
        trayIcon.ExitRequested += (_, _) => Dispatcher.BeginInvoke(RequestExplicitExit);

        instance.ActivationRequested += (_, _) => Dispatcher.BeginInvoke(ShowAndActivateMainWindow);
        instance.ShutdownRequested += (_, _) => Dispatcher.BeginInvoke(RequestExplicitExit);

        if (startMinimizedArg && mainViewModel.StartMinimizedToTray)
        {
            var _ = new System.Windows.Interop.WindowInteropHelper(mainWindow).EnsureHandle();
        }
        else
        {
            mainWindow.Show();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        trayIcon?.Dispose();
        trayIcon = null;

        instance?.Dispose();
        instance = null;

        base.OnExit(e);
    }

    private void OnHiddenToTray()
    {
        if (mainViewModel is null || mainViewModel.HasShownCloseToTrayNotice)
            return;

        mainViewModel.MarkCloseToTrayNoticeShown();
        trayIcon?.ShowBalloon(
            "SnapSpace đang chạy nền",
            "Ứng dụng đã được thu nhỏ vào khay hệ thống. Nhấp đúp biểu tượng để mở lại hoặc chọn Thoát.");
    }

    private void ShowAndActivateMainWindow()
    {
        if (mainWindow is null || isExiting || isMainWindowClosed)
            return;

        if (!mainWindow.IsVisible)
            mainWindow.Show();

        if (mainWindow.WindowState == WindowState.Minimized)
            mainWindow.WindowState = WindowState.Normal;

        mainWindow.Activate();
        mainWindow.Topmost = true;
        mainWindow.Topmost = false;
        mainWindow.Focus();
    }

    private void RequestExplicitExit()
    {
        if (isExiting)
            return;

        isExiting = true;
        if (mainViewModel is not null)
        {
            try
            {
                Task.Run(() => mainViewModel.SaveSettingsNowAsync()).GetAwaiter().GetResult();
            }
            catch
            {
                // Best-effort flush on exit.
            }

            mainViewModel.DisposeInteraction();
        }

        trayIcon?.Dispose();
        trayIcon = null;

        if (mainWindow is not null && !isMainWindowClosed)
        {
            mainWindow.AllowExplicitClose();
            if (mainWindow.IsLoaded)
                mainWindow.Close();
        }

        Shutdown(0);
    }

    private static (bool StartMinimized, string? SettingsDir, bool SmokeExitOnClose, bool ShutdownRunning) ParseArgs(string[] args)
    {
        bool minimized = false;
        string? settingsDir = null;
        bool smokeExitOnClose = false;
        bool shutdownRunning = false;

        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--minimized", StringComparison.OrdinalIgnoreCase))
            {
                minimized = true;
            }
            else if (string.Equals(args[i], "--smoke-exit-on-close", StringComparison.OrdinalIgnoreCase))
            {
                smokeExitOnClose = true;
            }
            else if (string.Equals(args[i], "--shutdown-running", StringComparison.OrdinalIgnoreCase))
            {
                shutdownRunning = true;
            }
            else if (string.Equals(args[i], "--settings-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                settingsDir = args[++i];
            }
        }

        return (minimized, settingsDir, smokeExitOnClose, shutdownRunning);
    }
}
