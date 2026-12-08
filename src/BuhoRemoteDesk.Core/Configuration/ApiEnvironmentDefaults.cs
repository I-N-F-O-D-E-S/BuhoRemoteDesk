namespace BuhoRemoteDesk.Core.Configuration;

/// <summary>
/// Configuración centralizada de URLs y API Key según entorno (#if DEBUG vs Release/PROD).
/// Reemplaza los valores en la sección #else con la URL y API Key de producción en CapRover.
/// </summary>
public static class ApiEnvironmentDefaults
{
#if DEBUG
    public const string BaseUrl = "http://localhost:8000";
    public const string ApiKey = "";
#else
    public const string BaseUrl = "https://buho-api.tu-dominio-caprover.com";
    public const string ApiKey = "REEMPLAZAR_CON_API_KEY_PROD";
#endif

    public const string PeersRegisterEndpoint = "/api/peers/register";
    public const string PeersResolveEndpointFormat = "/api/peers/{0}";
    public const string TelemetryEndpoint = "/api/telemetry";
    public const string SessionEventsWebhookEndpoint = "/api/sessions/events";
    public const string ChatEndpoint = "/api/chat";

    public static string GetTelemetryUrl(string? baseUrl = null) =>
        $"{(string.IsNullOrWhiteSpace(baseUrl) ? BaseUrl : baseUrl).TrimEnd('/')}{TelemetryEndpoint}";
}
