using Microsoft.Win32;

namespace SnapSpace.Windows.Integration;

public interface IStartupRegistryBackend
{
    string? GetValue(string valueName);
    void SetValue(string valueName, string value);
    void DeleteValue(string valueName);
}

public sealed class WindowsStartupRegistryBackend : IStartupRegistryBackend
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? GetValue(string valueName)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(valueName) as string;
    }

    public void SetValue(string valueName, string value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        key.SetValue(valueName, value, RegistryValueKind.String);
    }

    public void DeleteValue(string valueName)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }
}

public sealed class StartupRegistrationService
{
    public const string ValueName = "SnapSpace";
    private readonly IStartupRegistryBackend backend;

    public StartupRegistrationService(IStartupRegistryBackend? backend = null)
    {
        this.backend = backend ?? new WindowsStartupRegistryBackend();
    }

    public bool IsEnabled()
    {
        string? raw = backend.GetValue(ValueName);
        return !string.IsNullOrWhiteSpace(raw);
    }

    public static string BuildCommandLine(string executablePath, bool startMinimized)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("Executable path cannot be empty.", nameof(executablePath));

        string trimmed = executablePath.Trim().Trim('"');
        return startMinimized
            ? $"\"{trimmed}\" --minimized"
            : $"\"{trimmed}\"";
    }

    public void Enable(string executablePath, bool startMinimized = true)
    {
        string cmd = BuildCommandLine(executablePath, startMinimized);
        backend.SetValue(ValueName, cmd);
    }

    public void Disable() => backend.DeleteValue(ValueName);
}
