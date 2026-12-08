using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.Rest;

/// <summary>
/// Capa de servicio REST encargada de serializar y enviar toda la información de la PC hacia un endpoint HTTP/REST.
/// </summary>
public sealed class RestTelemetryService : IRestTelemetryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    private readonly HttpClient _httpClient;

    public RestTelemetryService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient();
    }

    public async Task<TelemetrySendResult> SendSystemInfoAsync(
        PcSystemInfo systemInfo,
        RestTelemetryConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(systemInfo);
        ArgumentNullException.ThrowIfNull(config);

        if (string.IsNullOrWhiteSpace(config.EndpointUrl) ||
            !Uri.TryCreate(config.EndpointUrl, UriKind.Absolute, out var endpointUri))
        {
            return new TelemetrySendResult
            {
                Success = false,
                StatusCode = 0,
                ErrorMessage = "La URL del servicio REST no es válida.",
                SentAtUtc = DateTimeOffset.UtcNow
            };
        }

        var sw = Stopwatch.StartNew();
        try
        {
            string jsonPayload = JsonSerializer.Serialize(systemInfo, JsonOptions);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpointUri)
            {
                Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
            };

            if (!string.IsNullOrWhiteSpace(config.BearerToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.BearerToken.Trim());
            }

            if (!string.IsNullOrWhiteSpace(config.ApiKey) && !string.IsNullOrWhiteSpace(config.ApiKeyHeaderName))
            {
                request.Headers.TryAddWithoutValidation(config.ApiKeyHeaderName.Trim(), config.ApiKey.Trim());
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(config.TimeoutSeconds, 3, 120)));

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token);
            string responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            sw.Stop();

            return new TelemetrySendResult
            {
                Success = response.IsSuccessStatusCode,
                StatusCode = (int)response.StatusCode,
                ResponseBody = responseBody,
                ErrorMessage = response.IsSuccessStatusCode ? string.Empty : $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})",
                SentAtUtc = DateTimeOffset.UtcNow,
                DurationMs = sw.ElapsedMilliseconds
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return new TelemetrySendResult
            {
                Success = false,
                ErrorMessage = $"Tiempo de espera agotado ({config.TimeoutSeconds}s).",
                SentAtUtc = DateTimeOffset.UtcNow,
                DurationMs = sw.ElapsedMilliseconds
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new TelemetrySendResult
            {
                Success = false,
                ErrorMessage = ex.Message,
                SentAtUtc = DateTimeOffset.UtcNow,
                DurationMs = sw.ElapsedMilliseconds
            };
        }
    }
}
