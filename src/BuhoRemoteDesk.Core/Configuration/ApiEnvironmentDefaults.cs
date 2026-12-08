using System.Reflection;
using System.Text.Json;

namespace BuhoRemoteDesk.Core.Configuration;

/// <summary>
/// Configuración centralizada de URLs y API Key según entorno (#if DEBUG vs Release/PROD).
/// La API Key de producción se carga desde la variable de entorno BUHO_API_KEY o desde
/// el archivo local ignorado por git (secrets.local.json) embebido al compilar.
/// </summary>
public static class ApiEnvironmentDefaults
{
#if DEBUG
    public const string BaseUrl = "http://localhost:8000";
    public static string ApiKey => Environment.GetEnvironmentVariable("BUHO_API_KEY") ?? string.Empty;
#else
    public const string BaseUrl = "https://remote-control-api.apps.mrapy.com";
    public static string ApiKey => LoadProdApiKey();
#endif

    public const string PeersRegisterEndpoint = "/api/peers/register";
    public const string PeersResolveEndpointFormat = "/api/peers/{0}";
    public const string TelemetryEndpoint = "/api/telemetry";
    public const string SessionEventsWebhookEndpoint = "/api/sessions/events";
    public const string ChatEndpoint = "/api/chat";

    public static string GetTelemetryUrl(string? baseUrl = null) =>
        $"{(string.IsNullOrWhiteSpace(baseUrl) ? BaseUrl : baseUrl).TrimEnd('/')}{TelemetryEndpoint}";

    private static string LoadProdApiKey()
    {
        string? envKey = Environment.GetEnvironmentVariable("BUHO_API_KEY");
        if (!string.IsNullOrWhiteSpace(envKey))
        {
            return envKey.Trim();
        }

        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("BuhoRemoteDesk.Core.secrets.local.json");
            if (stream is not null)
            {
                using var doc = JsonDocument.Parse(stream);
                if (doc.RootElement.TryGetProperty("apiKey", out var prop))
                {
                    return prop.GetString()?.Trim() ?? string.Empty;
                }
            }
        }
        catch
        {
            // Ignorar si no existe recurso embebido
        }

        return string.Empty;
    }
}
