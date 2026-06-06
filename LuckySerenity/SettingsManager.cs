using System.Text.Json;

namespace LuckySerenity;

public sealed record AppSettings(string LastFolder, int WindowWidth, int WindowHeight, int WindowX, int WindowY, bool WindowMaximized, string ExtensionFilter, bool UseExtensionFilter);

public sealed class SettingsManager
{
    private readonly string _settingsPath;
    private readonly JsonSerializerOptions _serializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public SettingsManager()
    {
        var applicationFolder = AppContext.BaseDirectory;
        var candidatePath = Path.Combine(applicationFolder, "settings.json");
        if (IsWritableDirectory(applicationFolder))
        {
            _settingsPath = candidatePath;
            return;
        }

        var fallbackFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LuckySerenity");
        Directory.CreateDirectory(fallbackFolder);
        _settingsPath = Path.Combine(fallbackFolder, "settings.json");
    }

    private static bool IsWritableDirectory(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var testFilePath = Path.Combine(directory, ".settingswritecheck");
            File.WriteAllText(testFilePath, string.Empty);
            File.Delete(testFilePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_settingsPath))
        {
            return new AppSettings(string.Empty, 980, 760, 100, 100, false, ".txt", true);
        }

        try
        {
            await using var stream = File.OpenRead(_settingsPath);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, _serializerOptions, cancellationToken);
            return settings ?? new AppSettings(string.Empty, 980, 760, 100, 100, false, ".txt", true);
        }
        catch
        {
            return new AppSettings(string.Empty, 980, 760, 100, 100, false, ".txt", true);
        }
    }

    public void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = _settingsPath + ".tmp";
        var json = JsonSerializer.Serialize(settings, _serializerOptions);
        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, _settingsPath, overwrite: true);
    }

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Save(settings), cancellationToken);
    }
}
