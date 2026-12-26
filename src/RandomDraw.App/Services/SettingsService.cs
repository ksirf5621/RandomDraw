using System.Text.Json;
using RandomDraw_App.Models;

namespace RandomDraw_App.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path = AppStoragePaths.ForFile("settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new AppSettings();
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions);
            if (settings is null || !Enum.IsDefined(settings.QualityPreference))
            {
                return new AppSettings();
            }

            return new AppSettings
            {
                QualityPreference = settings.QualityPreference,
                ReduceMotion = settings.ReduceMotion,
            };
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            // Preference persistence is helpful, never essential to drawing safely.
        }
    }
}
