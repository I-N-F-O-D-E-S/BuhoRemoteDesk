using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Core.Interfaces;

/// <summary>
/// Servicio encargado de recolectar toda la información de hardware, SO y red de la PC local.
/// </summary>
public interface ISystemInfoCollector
{
    Task<PcSystemInfo> CollectAsync(string sessionId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Capa de comunicación REST para enviar la información de la PC a un servicio externo.
/// </summary>
public interface IRestTelemetryService
{
    Task<TelemetrySendResult> SendSystemInfoAsync(
        PcSystemInfo systemInfo,
        RestTelemetryConfig config,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Servicio de captura de pantalla del equipo anfitrión.
/// </summary>
public interface IScreenCaptureService
{
    (int Width, int Height) GetPrimaryScreenSize();
    RemoteFrame CapturePrimaryScreen(int jpegQuality = 65);
}

/// <summary>
/// Servicio de inyección de eventos de mouse y teclado en el equipo anfitrión.
/// </summary>
public interface IInputInjectorService
{
    void InjectInput(RemoteInputEvent inputEvent);
}

/// <summary>
/// Servidor de control remoto que acepta conexiones entrantes y transmite la pantalla.
/// </summary>
public interface IRemoteHostServer : IAsyncDisposable
{
    bool IsRunning { get; }
    int Port { get; }
    string SessionId { get; }
    string DisplayName { get; set; }
    string Pin { get; set; }
    int JpegQuality { get; set; }
    int TargetFps { get; set; }

    event EventHandler<string>? StatusChanged;
    event EventHandler<string>? ClientConnected;
    event EventHandler<string>? ClientDisconnected;
    event EventHandler<ChatMessageDto>? ChatMessageReceived;

    Task StartAsync(int port, string sessionId, string pin, CancellationToken cancellationToken = default);
    Task SendChatMessageAsync(string senderName, string message, CancellationToken cancellationToken = default);
    Task StopAsync();
}

/// <summary>
/// Cliente visor que se conecta a un anfitrión remoto, recibe frames y envía eventos de entrada.
/// </summary>
public interface IRemoteViewerClient : IAsyncDisposable
{
    bool IsConnected { get; }

    event EventHandler<RemoteFrame>? FrameReceived;
    event EventHandler<ChatMessageDto>? ChatMessageReceived;
    event EventHandler<string>? Disconnected;

    Task<RemoteHandshakeResponse> ConnectAsync(
        string hostAddress,
        int port,
        RemoteHandshakeRequest request,
        CancellationToken cancellationToken = default);

    Task SendInputAsync(RemoteInputEvent inputEvent, CancellationToken cancellationToken = default);
    Task SendChatMessageAsync(string sessionId, string senderName, string message, CancellationToken cancellationToken = default);
    Task DisconnectAsync();
}

/// <summary>
/// Servicio de persistencia de configuración local de la aplicación.
/// </summary>
public interface ISettingsService
{
    string SettingsFilePath { get; }
    AppSettings Load();
    void Save(AppSettings settings);
}

/// <summary>
/// Servicio de integración con Windows: inicio automático con el sistema e instalación local.
/// </summary>
public interface IWindowsIntegrationService
{
    string InstallDirectory { get; }
    bool IsStartupEnabled();
    void SetStartupEnabled(bool enabled, string? executablePath = null);
    bool IsInstalled();
    string InstallApplication(bool enableStartup);
    void UninstallApplication();
}

/// <summary>
/// Servicio de directorio para registrar equipos y resolver IP/Puerto a partir de su ID de sesión.
/// </summary>
public interface IPeerDirectoryService
{
    string GetLocalLanIpAddress();

    Task<PeerDirectoryEntry?> RegisterPeerAsync(
        string baseUrl,
        string apiKey,
        PeerRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task<PeerDirectoryEntry?> ResolvePeerByIdAsync(
        string baseUrl,
        string apiKey,
        string sessionId,
        CancellationToken cancellationToken = default);

    Task SendSessionEventWebhookAsync(
        string baseUrl,
        string apiKey,
        SessionEventWebhookDto webhookEvent,
        CancellationToken cancellationToken = default);

    Task PersistChatMessageAsync(
        string baseUrl,
        string apiKey,
        ChatMessageDto chatMessage,
        CancellationToken cancellationToken = default);
}
