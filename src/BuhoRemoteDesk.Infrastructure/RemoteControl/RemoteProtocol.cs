using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.RemoteControl;

internal enum PacketType : byte
{
    HandshakeRequest = 1,
    HandshakeResponse = 2,
    ScreenFrame = 3,
    InputEvent = 4,
    ChatMessage = 5
}

/// <summary>
/// Protocolo binario ligero con framing [4 bytes longitud][1 byte tipo][payload] para streaming de pantalla y eventos.
/// </summary>
internal static class RemoteProtocol
{
    private const int MaxPacketSize = 16 * 1024 * 1024; // 16 MB

    public static async Task WritePacketAsync(
        Stream stream,
        PacketType type,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        byte[] header = new byte[5];
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(0, 4), payload.Length);
        header[4] = (byte)type;

        await stream.WriteAsync(header, cancellationToken);
        if (!payload.IsEmpty)
        {
            await stream.WriteAsync(payload, cancellationToken);
        }
        await stream.FlushAsync(cancellationToken);
    }

    public static async Task<(PacketType Type, byte[] Payload)?> ReadPacketAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        byte[] header = new byte[5];
        if (!await ReadExactAsync(stream, header, cancellationToken))
        {
            return null;
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4));
        if (length < 0 || length > MaxPacketSize)
        {
            throw new InvalidDataException($"Tamaño de paquete inválido: {length}");
        }

        var type = (PacketType)header[4];
        byte[] payload = length > 0 ? new byte[length] : [];
        if (length > 0 && !await ReadExactAsync(stream, payload, cancellationToken))
        {
            return null;
        }

        return (type, payload);
    }

    public static byte[] SerializeJson<T>(T value) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));

    public static T? DeserializeJson<T>(byte[] payload) =>
        JsonSerializer.Deserialize<T>(payload);

    public static byte[] SerializeFrame(RemoteFrame frame)
    {
        byte[] buffer = new byte[16 + frame.JpegBytes.Length];
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(0, 4), frame.Width);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4, 4), frame.Height);
        BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(8, 8), frame.TimestampUnixMs);
        Buffer.BlockCopy(frame.JpegBytes, 0, buffer, 16, frame.JpegBytes.Length);
        return buffer;
    }

    public static RemoteFrame DeserializeFrame(byte[] payload)
    {
        if (payload.Length < 16)
        {
            throw new InvalidDataException("Frame corrupto.");
        }

        int width = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(0, 4));
        int height = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(4, 4));
        long timestamp = BinaryPrimitives.ReadInt64LittleEndian(payload.AsSpan(8, 8));
        byte[] jpeg = new byte[payload.Length - 16];
        Buffer.BlockCopy(payload, 16, jpeg, 0, jpeg.Length);

        return new RemoteFrame
        {
            Width = width,
            Height = height,
            TimestampUnixMs = timestamp,
            JpegBytes = jpeg
        };
    }

    public static byte[] SerializeInput(RemoteInputEvent ev)
    {
        byte[] buffer = new byte[24];
        buffer[0] = (byte)ev.InputType;
        buffer[1] = (byte)ev.MouseButton;
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(2, 2), ev.VirtualKeyCode);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(4, 4), ev.WheelDelta);
        BinaryPrimitives.WriteDoubleLittleEndian(buffer.AsSpan(8, 8), ev.NormalizedX);
        BinaryPrimitives.WriteDoubleLittleEndian(buffer.AsSpan(16, 8), ev.NormalizedY);
        return buffer;
    }

    public static RemoteInputEvent DeserializeInput(byte[] payload)
    {
        if (payload.Length < 24)
        {
            throw new InvalidDataException("Evento de entrada corrupto.");
        }

        return new RemoteInputEvent
        {
            InputType = (RemoteInputType)payload[0],
            MouseButton = (RemoteMouseButton)payload[1],
            VirtualKeyCode = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(2, 2)),
            WheelDelta = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(4, 4)),
            NormalizedX = BinaryPrimitives.ReadDoubleLittleEndian(payload.AsSpan(8, 8)),
            NormalizedY = BinaryPrimitives.ReadDoubleLittleEndian(payload.AsSpan(16, 8))
        };
    }

    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);
            if (read == 0)
            {
                return false;
            }
            offset += read;
        }
        return true;
    }
}
