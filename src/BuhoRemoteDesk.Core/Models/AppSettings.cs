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
    public int JpegQuality { get; set; } = 65;
    public int TargetFps { get; set; } = 18;

    public bool AutoStartHostOnLaunch { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool ProtectWithPin { get; set; } = false;

    public string DirectoryBaseUrl { get; set; } = "http://localhost:8000";
    public string DirectoryApiKey { get; set; } = string.Empty;

    public RestTelemetryConfig RestConfig { get; set; } = new();
}
