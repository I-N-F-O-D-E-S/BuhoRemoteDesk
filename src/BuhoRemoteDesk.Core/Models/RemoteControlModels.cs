namespace BuhoRemoteDesk.Core.Models;

public enum RemoteInputType : byte
{
    MouseMove = 1,
    MouseDown = 2,
    MouseUp = 3,
    MouseWheel = 4,
    KeyDown = 5,
    KeyUp = 6
}

public enum RemoteMouseButton : byte
{
    None = 0,
    Left = 1,
    Right = 2,
    Middle = 3
}

/// <summary>
/// Frame de pantalla comprimido en JPEG capturado por el anfitrión.
/// </summary>
public sealed class RemoteFrame
{
    public int Width { get; set; }
    public int Height { get; set; }
    public byte[] JpegBytes { get; set; } = [];
    public long TimestampUnixMs { get; set; }
}

/// <summary>
/// Evento de entrada (mouse o teclado) enviado desde el visor hacia el anfitrión.
/// </summary>
public sealed class RemoteInputEvent
{
    public RemoteInputType InputType { get; set; }
    /// <summary>Coordenada X normalizada entre 0.0 y 1.0 respecto al monitor remoto.</summary>
    public double NormalizedX { get; set; }
    /// <summary>Coordenada Y normalizada entre 0.0 y 1.0 respecto al monitor remoto.</summary>
    public double NormalizedY { get; set; }
    public RemoteMouseButton MouseButton { get; set; }
    public int WheelDelta { get; set; }
    public ushort VirtualKeyCode { get; set; }
}

public sealed class RemoteHandshakeRequest
{
    public string SessionId { get; set; } = string.Empty;
    public string Pin { get; set; } = string.Empty;
    public string ViewerMachineName { get; set; } = string.Empty;
}

public sealed class RemoteHandshakeResponse
{
    public bool Accepted { get; set; }
    public string Message { get; set; } = string.Empty;
    public string HostMachineName { get; set; } = string.Empty;
    public int ScreenWidth { get; set; }
    public int ScreenHeight { get; set; }
}

public sealed class ChatMessageDto
{
    public string SessionId { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset SentAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SessionEventWebhookDto
{
    public string SessionId { get; set; } = string.Empty;
    public string HostDisplayName { get; set; } = string.Empty;
    public string ViewerDisplayName { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty; // "connected" | "disconnected"
    public string RemoteEndPoint { get; set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
