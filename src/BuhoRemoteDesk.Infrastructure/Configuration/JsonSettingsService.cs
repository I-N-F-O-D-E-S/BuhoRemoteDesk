using System.Security.Cryptography;
using System.Text.Json;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.Configuration;

/// <summary>
/// Persiste la configuración de BuhoRemoteDesk en %AppData%\BuhoRemoteDesk\settings.json.
/// </summary>
public sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public string SettingsFilePath { get; }

    public JsonSettingsService()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string folder = Path.Combine(appData, "BuhoRemoteDesk");
        Directory.CreateDirectory(folder);
        SettingsFilePath = Path.Combine(folder, "settings.json");
    }

    public AppSettings Load()
    {
        AppSettings? settings = null;
        if (File.Exists(SettingsFilePath))
        {
            try
            {
                string json = File.ReadAllText(SettingsFilePath);
                settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            }
            catch
            {
                settings = null;
            }
        }

        bool needsSave = settings is null;
        settings ??= new AppSettings();

        if (string.IsNullOrWhiteSpace(settings.SessionId))
        {
            settings.SessionId = GenerateSessionId();
            needsSave = true;
        }

        if (string.IsNullOrWhiteSpace(settings.DisplayName))
        {
            settings.DisplayName = Environment.MachineName;
            needsSave = true;
        }

        if (string.IsNullOrWhiteSpace(settings.PermanentPin))
        {
            settings.PermanentPin = GeneratePin();
            needsSave = true;
        }

        if (needsSave)
        {
            Save(settings);
        }

        return settings;
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string? dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    public static string GenerateSessionId()
    {
        int part1 = RandomNumberGenerator.GetInt32(100, 999);
        int part2 = RandomNumberGenerator.GetInt32(100, 999);
        int part3 = RandomNumberGenerator.GetInt32(100, 999);
        return $"{part1} {part2} {part3}";
    }

    public static string GeneratePin()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> pin = stackalloc char[6];
        for (int i = 0; i < pin.Length; i++)
        {
            pin[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(pin);
    }
}
