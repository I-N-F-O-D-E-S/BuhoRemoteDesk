using System.Net;
using System.Net.Sockets;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.RemoteControl;

/// <summary>
/// Servidor TCP de control remoto: autentica visores por ID/PIN, transmite frames de pantalla y ejecuta eventos de entrada.
/// </summary>
public sealed class TcpRemoteHostServer : IRemoteHostServer
{
    private readonly IScreenCaptureService _screenCapture;
    private readonly IInputInjectorService _inputInjector;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoopTask;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; }
    public string SessionId { get; private set; } = string.Empty;
    public string DisplayName { get; set; } = Environment.MachineName;
    public string Pin { get; set; } = string.Empty;
    public int JpegQuality { get; set; } = 60;
    public int TargetFps { get; set; } = 18;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<string>? ClientConnected;
    public event EventHandler<string>? ClientDisconnected;

    public TcpRemoteHostServer(IScreenCaptureService screenCapture, IInputInjectorService inputInjector)
    {
        _screenCapture = screenCapture;
        _inputInjector = inputInjector;
    }

    public Task StartAsync(int port, string sessionId, string pin, CancellationToken cancellationToken = default)
    {
        if (IsRunning)
        {
            return Task.CompletedTask;
        }

        Port = port;
        SessionId = sessionId;
        Pin = pin;

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        IsRunning = true;

        StatusChanged?.Invoke(this, $"Escuchando en puerto {port} (ID: {sessionId})");
        _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_cts.Token), _cts.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        _cts?.Cancel();
        _listener?.Stop();

        if (_acceptLoopTask is not null)
        {
            try
            {
                await _acceptLoopTask;
            }
            catch
            {
                // Ignorar cancelación esperada
            }
        }

        StatusChanged?.Invoke(this, "Servidor detenido");
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is not null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke(this, $"Error aceptando conexión: {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken serverCt)
    {
        string remoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "Desconocido";
        using (client)
        using (var stream = client.GetStream())
        using (var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(serverCt))
        {
            try
            {
                client.NoDelay = true;

                var firstPacket = await RemoteProtocol.ReadPacketAsync(stream, sessionCts.Token);
                if (firstPacket is null || firstPacket.Value.Type != PacketType.HandshakeRequest)
                {
                    return;
                }

                var req = RemoteProtocol.DeserializeJson<RemoteHandshakeRequest>(firstPacket.Value.Payload);
                bool validPin = req is not null &&
                                string.Equals(req.Pin?.Trim(), Pin?.Trim(), StringComparison.Ordinal);
                bool validSession = req is not null &&
                                    (string.IsNullOrWhiteSpace(req.SessionId) ||
                                     string.Equals(
                                         req.SessionId.Replace(" ", string.Empty),
                                         SessionId.Replace(" ", string.Empty),
                                         StringComparison.OrdinalIgnoreCase));

                string hostLabel = string.IsNullOrWhiteSpace(DisplayName) ? Environment.MachineName : DisplayName;
                if (!validPin || !validSession)
                {
                    var rejected = new RemoteHandshakeResponse
                    {
                        Accepted = false,
                        Message = "ID de sesión o PIN incorrecto.",
                        HostMachineName = hostLabel
                    };
                    await RemoteProtocol.WritePacketAsync(
                        stream,
                        PacketType.HandshakeResponse,
                        RemoteProtocol.SerializeJson(rejected),
                        sessionCts.Token);
                    StatusChanged?.Invoke(this, $"Intento rechazado desde {remoteEndPoint}");
                    return;
                }

                var (width, height) = _screenCapture.GetPrimaryScreenSize();
                var accepted = new RemoteHandshakeResponse
                {
                    Accepted = true,
                    Message = "Conexión autorizada.",
                    HostMachineName = hostLabel,
                    ScreenWidth = width,
                    ScreenHeight = height
                };
                await RemoteProtocol.WritePacketAsync(
                    stream,
                    PacketType.HandshakeResponse,
                    RemoteProtocol.SerializeJson(accepted),
                    sessionCts.Token);

                string viewerName = string.IsNullOrWhiteSpace(req?.ViewerMachineName)
                    ? remoteEndPoint
                    : $"{req.ViewerMachineName} ({remoteEndPoint})";

                ClientConnected?.Invoke(this, viewerName);

                using var writeLock = new SemaphoreSlim(1, 1);
                var sendFramesTask = StreamFramesLoopAsync(stream, writeLock, sessionCts.Token);
                var receiveInputTask = ReceiveInputLoopAsync(stream, sessionCts.Token);

                await Task.WhenAny(sendFramesTask, receiveInputTask);
                sessionCts.Cancel();
            }
            catch (OperationCanceledException)
            {
                // Desconexión normal
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke(this, $"Sesión finalizada ({remoteEndPoint}): {ex.Message}");
            }
            finally
            {
                ClientDisconnected?.Invoke(this, remoteEndPoint);
            }
        }
    }

    private async Task StreamFramesLoopAsync(NetworkStream stream, SemaphoreSlim writeLock, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            int delayMs = Math.Clamp(1000 / Math.Clamp(TargetFps, 1, 30), 33, 1000);
            try
            {
                var frame = _screenCapture.CapturePrimaryScreen(JpegQuality);
                byte[] payload = RemoteProtocol.SerializeFrame(frame);

                await writeLock.WaitAsync(ct);
                try
                {
                    await RemoteProtocol.WritePacketAsync(stream, PacketType.ScreenFrame, payload, ct);
                }
                finally
                {
                    writeLock.Release();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                break;
            }

            await Task.Delay(delayMs, ct);
        }
    }

    private async Task ReceiveInputLoopAsync(NetworkStream stream, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var packet = await RemoteProtocol.ReadPacketAsync(stream, ct);
            if (packet is null)
            {
                break;
            }

            if (packet.Value.Type == PacketType.InputEvent)
            {
                var ev = RemoteProtocol.DeserializeInput(packet.Value.Payload);
                _inputInjector.InjectInput(ev);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _cts?.Dispose();
    }
}
