using System.Net.Sockets;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.RemoteControl;

/// <summary>
/// Cliente TCP visor: se conecta al anfitrión remoto, recibe frames de pantalla,
/// envía eventos de mouse/teclado y soporta chat en tiempo real.
/// </summary>
public sealed class TcpRemoteViewerClient : IRemoteViewerClient
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoopTask;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public bool IsConnected { get; private set; }

    public event EventHandler<RemoteFrame>? FrameReceived;
    public event EventHandler<ChatMessageDto>? ChatMessageReceived;
    public event EventHandler<string>? Disconnected;

    public async Task<RemoteHandshakeResponse> ConnectAsync(
        string hostAddress,
        int port,
        RemoteHandshakeRequest request,
        CancellationToken cancellationToken = default)
    {
        await DisconnectAsync();

        _client = new TcpClient
        {
            NoDelay = true,
            SendBufferSize = 262144,
            ReceiveBufferSize = 262144
        };
        await _client.ConnectAsync(hostAddress.Trim(), port, cancellationToken);
        _stream = _client.GetStream();

        await RemoteProtocol.WritePacketAsync(
            _stream,
            PacketType.HandshakeRequest,
            RemoteProtocol.SerializeJson(request),
            cancellationToken);

        var responsePacket = await RemoteProtocol.ReadPacketAsync(_stream, cancellationToken);
        if (responsePacket is null || responsePacket.Value.Type != PacketType.HandshakeResponse)
        {
            await DisconnectAsync();
            return new RemoteHandshakeResponse
            {
                Accepted = false,
                Message = "Respuesta inválida del equipo remoto."
            };
        }

        var response = RemoteProtocol.DeserializeJson<RemoteHandshakeResponse>(responsePacket.Value.Payload)
                       ?? new RemoteHandshakeResponse { Accepted = false, Message = "Handshake vacío." };

        if (!response.Accepted)
        {
            await DisconnectAsync();
            return response;
        }

        IsConnected = true;
        _cts = new CancellationTokenSource();
        _receiveLoopTask = Task.Run(() => ReceiveLoopAsync(_cts.Token), _cts.Token);
        return response;
    }

    public async Task SendInputAsync(RemoteInputEvent inputEvent, CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _stream is null)
        {
            return;
        }

        byte[] payload = RemoteProtocol.SerializeInput(inputEvent);
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            if (_stream is not null && IsConnected)
            {
                await RemoteProtocol.WritePacketAsync(_stream, PacketType.InputEvent, payload, cancellationToken);
            }
        }
        catch
        {
            await DisconnectAsync();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task SendChatMessageAsync(
        string sessionId,
        string senderName,
        string message,
        CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _stream is null)
        {
            return;
        }

        var dto = new ChatMessageDto
        {
            SessionId = sessionId,
            SenderName = senderName,
            Message = message,
            SentAtUtc = DateTimeOffset.UtcNow
        };

        byte[] payload = RemoteProtocol.SerializeJson(dto);
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            if (_stream is not null && IsConnected)
            {
                await RemoteProtocol.WritePacketAsync(_stream, PacketType.ChatMessage, payload, cancellationToken);
            }
        }
        catch
        {
            await DisconnectAsync();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        bool wasConnected = IsConnected;
        IsConnected = false;

        _cts?.Cancel();
        try { _stream?.Close(); } catch { }
        try { _client?.Close(); } catch { }

        if (_receiveLoopTask is not null)
        {
            try { await _receiveLoopTask; } catch { }
        }

        _stream = null;
        _client = null;
        _cts?.Dispose();
        _cts = null;

        if (wasConnected)
        {
            Disconnected?.Invoke(this, "Desconectado del equipo remoto.");
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _stream is not null)
            {
                var packet = await RemoteProtocol.ReadPacketAsync(_stream, ct);
                if (packet is null)
                {
                    break;
                }

                switch (packet.Value.Type)
                {
                    case PacketType.ScreenFrame:
                        var frame = RemoteProtocol.DeserializeFrame(packet.Value.Payload);
                        FrameReceived?.Invoke(this, frame);
                        break;

                    case PacketType.ChatMessage:
                        var chat = RemoteProtocol.DeserializeJson<ChatMessageDto>(packet.Value.Payload);
                        if (chat is not null)
                        {
                            ChatMessageReceived?.Invoke(this, chat);
                        }
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Desconexión normal
        }
        catch (Exception ex)
        {
            Disconnected?.Invoke(this, $"Conexión perdida: {ex.Message}");
            IsConnected = false;
            return;
        }

        if (IsConnected)
        {
            IsConnected = false;
            Disconnected?.Invoke(this, "El equipo remoto cerró la sesión.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _writeLock.Dispose();
    }
}
