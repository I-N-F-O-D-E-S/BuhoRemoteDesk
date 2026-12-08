using BuhoRemoteDesk.Core.Configuration;

namespace BuhoRemoteDesk.Core.Models;

/// <summary>
/// Configuración persistente de BuhoRemoteDesk (identidad, seguridad, inicio automático y REST).
/// </summary>
public sealed class AppSettings
{
    public string SessionId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = Environment.MachineName;
    public string PermanentPin { get; set; } = string.Empty;
    public bool UsePermanentPin { get; set; } = true;

    public int HostPort { get; set; } = 7070;
    public int JpegQuality { get; set; } = 55;
    public int TargetFps { get; set; } = 24;

    public bool AutoStartHostOnLaunch { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool ProtectWithPin { get; set; } = false;

    public string DirectoryBaseUrl { get; set; } = ApiEnvironmentDefaults.BaseUrl;
    public string DirectoryApiKey { get; set; } = ApiEnvironmentDefaults.ApiKey;

    public RestTelemetryConfig RestConfig { get; set; } = new();
}
