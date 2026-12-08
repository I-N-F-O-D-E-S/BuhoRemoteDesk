using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using BuhoRemoteDesk.Core.Configuration;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.PeerDirectory;

/// <summary>
/// Cliente REST para registrar el ID del equipo anfitrión y resolver IP/Puerto por ID desde la API Python/CapRover.
/// </summary>
public sealed class RestPeerDirectoryService : IPeerDirectoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public RestPeerDirectoryService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public string GetLocalLanIpAddress()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var addr in nic.GetIPProperties().UnicastAddresses)
                {
                    if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(addr.Address))
                    {
                        return addr.Address.ToString();
                    }
                }
            }
        }
        catch
        {
            // Fallback a loopback si no hay interfaz activa
        }

        return "127.0.0.1";
    }

    public async Task<PeerDirectoryEntry?> RegisterPeerAsync(
        string baseUrl,
        string apiKey,
        PeerRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return null;
        }

        string url = $"{baseUrl.TrimEnd('/')}{ApiEnvironmentDefaults.PeersRegisterEndpoint}";
        using var msg = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(request, JsonOptions), Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            msg.Headers.TryAddWithoutValidation("X-Api-Key", apiKey.Trim());
        }

        using var response = await _httpClient.SendAsync(msg, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<PeerDirectoryEntry>(body, JsonOptions);
    }

    public async Task<PeerDirectoryEntry?> ResolvePeerByIdAsync(
        string baseUrl,
        string apiKey,
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        string cleanId = Uri.EscapeDataString(sessionId.Replace(" ", string.Empty).Trim());
        string path = string.Format(ApiEnvironmentDefaults.PeersResolveEndpointFormat, cleanId);
        string url = $"{baseUrl.TrimEnd('/')}{path}";
        using var msg = new HttpRequestMessage(HttpMethod.Get, url);

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            msg.Headers.TryAddWithoutValidation("X-Api-Key", apiKey.Trim());
        }

        using var response = await _httpClient.SendAsync(msg, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<PeerDirectoryEntry>(body, JsonOptions);
    }

    public async Task SendSessionEventWebhookAsync(
        string baseUrl,
        string apiKey,
        SessionEventWebhookDto webhookEvent,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return;

        string url = $"{baseUrl.TrimEnd('/')}{ApiEnvironmentDefaults.SessionEventsWebhookEndpoint}";
        using var msg = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(webhookEvent, JsonOptions), Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            msg.Headers.TryAddWithoutValidation("X-Api-Key", apiKey.Trim());
        }

        using var _ = await _httpClient.SendAsync(msg, cancellationToken);
    }

    public async Task PersistChatMessageAsync(
        string baseUrl,
        string apiKey,
        ChatMessageDto chatMessage,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return;

        string url = $"{baseUrl.TrimEnd('/')}{ApiEnvironmentDefaults.ChatEndpoint}";
        using var msg = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(chatMessage, JsonOptions), Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            msg.Headers.TryAddWithoutValidation("X-Api-Key", apiKey.Trim());
        }

        using var _ = await _httpClient.SendAsync(msg, cancellationToken);
    }
}
