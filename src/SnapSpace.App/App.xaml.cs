using System.Windows;
using SnapSpace.App.Runtime;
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
    private SnapSpaceRuntime? runtime;
    private MainWindow? mainWindow;
    private TrayIconService? trayIcon;
    private bool smokeExitOnClose;
    private bool isExiting;

    internal bool HasLiveMainWindow => mainWindow is not null;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        (bool startMinimizedArg, string? settingsDir, bool smokeExitArg, bool shutdownRunning) = ParseArgs(e.Args);
        smokeExitOnClose = smokeExitArg;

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

        ThemeManager.ApplyTheme(this, AppThemeMode.Dark, AppColorPalette.BlueSteel);
        runtime = new SnapSpaceRuntime(new Win32WindowPlatform(), settingsStore, startupService);
        runtime.ApplyLoadedSettings(loadResult);
        runtime.ExitRequested += (_, _) => Dispatcher.BeginInvoke(RequestExplicitExit);
        runtime.DisplayProfileNotificationRequested += (_, args) =>
            Dispatcher.BeginInvoke(() => trayIcon?.ShowBalloon(args.Title, args.Message));

        runtime.InitializeNativeHost();

        trayIcon = new TrayIconService(() => runtime?.CanUndo ?? false);
        trayIcon.OpenRequested += (_, _) => Dispatcher.BeginInvoke(() => ShowOrActivateMainWindow(AppTab.Layouts));
        trayIcon.QuickLayoutRequested += (_, _) => Dispatcher.BeginInvoke(() => runtime?.OpenQuickLayoutPopup());
        trayIcon.UndoRequested += (_, _) => Dispatcher.BeginInvoke(async () =>
        {
            if (runtime is not null)
                await runtime.UndoAsync();
        });
        trayIcon.SettingsRequested += (_, _) => Dispatcher.BeginInvoke(() => ShowOrActivateMainWindow(AppTab.Settings));
        trayIcon.ExitRequested += (_, _) => Dispatcher.BeginInvoke(RequestExplicitExit);

        instance.ActivationRequested += (_, _) => Dispatcher.BeginInvoke(() => ShowOrActivateMainWindow(null));
        instance.ShutdownRequested += (_, _) => Dispatcher.BeginInvoke(RequestExplicitExit);

        if (!(startMinimizedArg && runtime.StartMinimizedToTray))
            ShowOrActivateMainWindow(AppTab.Layouts);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        trayIcon?.Dispose();
        trayIcon = null;

        runtime?.Dispose();
        runtime = null;

        instance?.Dispose();
        instance = null;

        base.OnExit(e);
    }

    private void ShowOrActivateMainWindow(AppTab? targetTab)
    {
        if (runtime is null || isExiting)
            return;

        if (mainWindow is null)
        {
            var vm = new MainViewModel(runtime);
            if (targetTab.HasValue)
                vm.ActiveTab = targetTab.Value;

            mainWindow = new MainWindow(vm);
            mainWindow.Closed += OnMainWindowClosed;
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        else if (targetTab.HasValue && mainWindow.DataContext is MainViewModel existingVm)
        {
            existingVm.ActiveTab = targetTab.Value;
        }

        if (mainWindow.WindowState == WindowState.Minimized)
            mainWindow.WindowState = WindowState.Normal;

        mainWindow.Activate();
        mainWindow.Topmost = true;
        mainWindow.Topmost = false;
        mainWindow.Focus();
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is MainWindow closedWindow)
            closedWindow.Closed -= OnMainWindowClosed;

        mainWindow = null;
        MainWindow = null;

        if (isExiting || runtime is null)
            return;

        await runtime.FlushSettingsIfDirtyAsync();

        if (smokeExitOnClose || !runtime.CloseToTray)
        {
            RequestExplicitExit();
            return;
        }

        if (!runtime.HasShownCloseToTrayNotice)
        {
            runtime.MarkCloseToTrayNoticeShown();
            trayIcon?.ShowBalloon(
                "SnapSpace đang chạy nền",
                "Cửa sổ đã đóng để tiết kiệm tài nguyên. Nhấp đúp biểu tượng khay hệ thống để mở lại hoặc chọn Thoát.");
        }
    }

    private void RequestExplicitExit()
    {
        if (isExiting)
            return;

        isExiting = true;
        if (runtime is not null)
        {
            try
            {
                Task.Run(() => runtime.SaveSettingsNowAsync()).GetAwaiter().GetResult();
            }
            catch
            {
                // Best-effort flush on exit.
            }
        }

        if (mainWindow is not null)
        {
            mainWindow.Closed -= OnMainWindowClosed;
            if (mainWindow.IsLoaded)
                mainWindow.Close();
            mainWindow = null;
            MainWindow = null;
        }

        trayIcon?.Dispose();
        trayIcon = null;

        runtime?.Dispose();
        runtime = null;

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
