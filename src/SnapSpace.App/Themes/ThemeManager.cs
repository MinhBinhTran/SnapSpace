using System.Windows;
using Microsoft.Win32;

namespace SnapSpace.App.Themes;

public enum AppThemeMode
{
    Dark,
    Light,
    System
}

public enum AppColorPalette
{
    BlueSteel,
    CyanGraphite
}

internal static class ThemeManager
{
    private static readonly Uri BlueSteelDarkUri = new("/SnapSpace.App;component/Themes/DarkTheme.xaml", UriKind.Relative);
    private static readonly Uri BlueSteelLightUri = new("/SnapSpace.App;component/Themes/LightTheme.xaml", UriKind.Relative);
    private static readonly Uri CyanGraphiteDarkUri = new("/SnapSpace.App;component/Themes/CyanGraphiteDark.xaml", UriKind.Relative);
    private static readonly Uri CyanGraphiteLightUri = new("/SnapSpace.App;component/Themes/CyanGraphiteLight.xaml", UriKind.Relative);

    public static Func<bool> SystemDarkThemeDetector { get; set; } = IsWindowsAppsDarkThemeEnabled;

    public static bool ResolveIsDark(AppThemeMode mode) =>
        mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            AppThemeMode.System => SystemDarkThemeDetector(),
            _ => true
        };

    public static void ApplyTheme(Application? app, AppThemeMode mode, AppColorPalette palette = AppColorPalette.BlueSteel)
    {
        if (app is null)
            return;

        bool isDark = ResolveIsDark(mode);
        Uri targetUri = (palette, isDark) switch
        {
            (AppColorPalette.CyanGraphite, true) => CyanGraphiteDarkUri,
            (AppColorPalette.CyanGraphite, false) => CyanGraphiteLightUri,
            (_, true) => BlueSteelDarkUri,
            _ => BlueSteelLightUri
        };

        var dictionaries = app.Resources.MergedDictionaries;
        ResourceDictionary? existingTheme = dictionaries.FirstOrDefault(d =>
            d.Source is not null
            && (d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)
                || d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase)
                || d.Source.OriginalString.Contains("CyanGraphiteDark.xaml", StringComparison.OrdinalIgnoreCase)
                || d.Source.OriginalString.Contains("CyanGraphiteLight.xaml", StringComparison.OrdinalIgnoreCase)));

        var nextDict = new ResourceDictionary { Source = targetUri };
        if (existingTheme is not null)
        {
            int index = dictionaries.IndexOf(existingTheme);
            dictionaries[index] = nextDict;
        }
        else
        {
            dictionaries.Insert(0, nextDict);
        }
    }

    public static IDisposable SubscribeSystemThemeChanges(Action onSystemThemeChanged)
    {
        ArgumentNullException.ThrowIfNull(onSystemThemeChanged);
        return new SystemThemeSubscription(onSystemThemeChanged);
    }

    private static bool IsWindowsAppsDarkThemeEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int intVal ? intVal == 0 : true;
        }
        catch
        {
            return true;
        }
    }

    private sealed class SystemThemeSubscription : IDisposable
    {
        private readonly Action callback;
        private bool disposed;

        public SystemThemeSubscription(Action callback)
        {
            this.callback = callback;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General)
                callback();
        }
    }
}
