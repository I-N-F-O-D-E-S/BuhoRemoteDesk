using BuhoRemoteDesk.Core.Configuration;

namespace BuhoRemoteDesk.Core.Models;

/// <summary>
/// Configuración para el envío de telemetría de la PC hacia un servicio REST externo.
/// </summary>
public sealed class RestTelemetryConfig
{
    public string EndpointUrl { get; set; } = ApiEnvironmentDefaults.GetTelemetryUrl();
    public string ApiKeyHeaderName { get; set; } = "X-Api-Key";
    public string ApiKey { get; set; } = ApiEnvironmentDefaults.ApiKey;
    public string BearerToken { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 15;
    public int AutoSendIntervalSeconds { get; set; } = 0;
}

/// <summary>
/// Resultado de una operación de envío hacia el servicio REST.
/// </summary>
public sealed class TelemetrySendResult
{
    public bool Success { get; set; }
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public long DurationMs { get; set; }
}
