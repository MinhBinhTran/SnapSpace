using System.Text;
using System.Text.Json;
using SnapSpace.Core.Settings;

namespace SnapSpace.Windows.Storage;

public enum SettingsLoadStatus
{
    Loaded,
    DefaultCreated,
    RecoveredFromBackup,
    FallbackToDefaults,
    NewerSchemaVersion
}

public sealed record SettingsLoadResult(
    AppSettings Settings,
    SettingsLoadStatus Status,
    string? WarningMessage,
    bool IsWriteProtectedForNewerSchema);

public sealed record SettingsSaveResult(
    bool Succeeded,
    string? ErrorMessage);

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string directoryPath;
    private readonly string settingsFilePath;
    private readonly string backupFilePath;
    private readonly SemaphoreSlim ioLock = new(1, 1);

    public SettingsStore(string? directoryPath = null)
    {
        this.directoryPath = string.IsNullOrWhiteSpace(directoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SnapSpace")
            : directoryPath;

        settingsFilePath = Path.Combine(this.directoryPath, "settings.json");
        backupFilePath = Path.Combine(this.directoryPath, "settings.json.bak");
    }

    public string SettingsFilePath => settingsFilePath;

    public async Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        await ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(settingsFilePath))
            {
                AppSettings defaults = AppSettings.CreateDefault();
                return new SettingsLoadResult(defaults, SettingsLoadStatus.DefaultCreated, null, false);
            }

            try
            {
                AppSettings? loaded = await ReadSettingsFileAsync(settingsFilePath, cancellationToken).ConfigureAwait(false);
                if (loaded is not null)
                {
                    if (loaded.SchemaVersion > AppSettings.CurrentSchemaVersion)
                    {
                        AppSettings safeDefaults = AppSettings.CreateDefault();
                        return new SettingsLoadResult(
                            safeDefaults,
                            SettingsLoadStatus.NewerSchemaVersion,
                            $"Tệp cấu hình có phiên bản mới hơn (v{loaded.SchemaVersion}); SnapSpace giữ nguyên tệp hiện có và dùng mặc định tạm thời.",
                            true);
                    }

                    loaded.ValidateAndNormalize();
                    return new SettingsLoadResult(loaded, SettingsLoadStatus.Loaded, null, false);
                }
            }
            catch (Exception)
            {
                PreserveCorruptCopy();
            }

            if (File.Exists(backupFilePath))
            {
                try
                {
                    AppSettings? recovered = await ReadSettingsFileAsync(backupFilePath, cancellationToken).ConfigureAwait(false);
                    if (recovered is not null && recovered.SchemaVersion <= AppSettings.CurrentSchemaVersion)
                    {
                        recovered.ValidateAndNormalize();
                        return new SettingsLoadResult(
                            recovered,
                            SettingsLoadStatus.RecoveredFromBackup,
                            "Tệp cấu hình bị hỏng; đã khôi phục từ bản sao lưu gần nhất.",
                            false);
                    }
                }
                catch
                {
                    // Fall through to defaults.
                }
            }

            return new SettingsLoadResult(
                AppSettings.CreateDefault(),
                SettingsLoadStatus.FallbackToDefaults,
                "Không thể đọc tệp cấu hình; đã nạp giá trị mặc định an toàn.",
                false);
        }
        finally
        {
            ioLock.Release();
        }
    }

    public async Task<SettingsSaveResult> SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(settingsFilePath))
            {
                try
                {
                    AppSettings? existing = await ReadSettingsFileAsync(settingsFilePath, cancellationToken).ConfigureAwait(false);
                    if (existing is not null && existing.SchemaVersion > AppSettings.CurrentSchemaVersion)
                    {
                        return new SettingsSaveResult(
                            false,
                            $"Không ghi đè tệp cấu hình phiên bản mới hơn (v{existing.SchemaVersion}).");
                    }
                }
                catch
                {
                    // Allow overwriting corrupt file after load/recovery.
                }
            }

            settings.ValidateAndNormalize();
            Directory.CreateDirectory(directoryPath);

            string tempPath = Path.Combine(directoryPath, $"settings.{Guid.NewGuid():N}.tmp");
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            byte[] utf8 = Encoding.UTF8.GetBytes(json);

            try
            {
                using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: false))
                {
                    fs.Write(utf8, 0, utf8.Length);
                    fs.Flush(flushToDisk: true);
                }

                if (File.Exists(settingsFilePath))
                    File.Replace(tempPath, settingsFilePath, backupFilePath, ignoreMetadataErrors: true);
                else
                    File.Move(tempPath, settingsFilePath);

                return new SettingsSaveResult(true, null);
            }
            catch (Exception ex)
            {
                TryDeleteTemp(tempPath);
                return new SettingsSaveResult(false, $"Không thể lưu cấu hình: {ex.Message}");
            }
        }
        finally
        {
            ioLock.Release();
        }
    }

    private static async Task<AppSettings?> ReadSettingsFileAsync(string path, CancellationToken cancellationToken)
    {
        await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return await JsonSerializer.DeserializeAsync<AppSettings>(fs, JsonOptions, cancellationToken).ConfigureAwait(false);
    }

    private void PreserveCorruptCopy()
    {
        try
        {
            if (!File.Exists(settingsFilePath))
                return;

            string corruptPath = Path.Combine(directoryPath, $"settings.corrupt.{DateTime.UtcNow:yyyyMMddHHmmss}.json");
            File.Copy(settingsFilePath, corruptPath, overwrite: true);
        }
        catch
        {
            // Best-effort diagnostic preservation only.
        }
    }

    private static void TryDeleteTemp(string tempPath)
    {
        try
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
        catch
        {
            // Ignore cleanup failure.
        }
    }
}
