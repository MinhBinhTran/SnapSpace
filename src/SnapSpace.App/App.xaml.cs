using System.Windows;
using SnapSpace.App.Themes;
using SnapSpace.Windows;

namespace SnapSpace.App;

public partial class App : Application
{
    private SingleInstance? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        instance = SingleInstance.TryAcquire("SnapSpace");
        if (instance is null)
        {
            Shutdown();
            return;
        }

        ThemeManager.ApplyTheme(this, AppThemeMode.Dark);
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
