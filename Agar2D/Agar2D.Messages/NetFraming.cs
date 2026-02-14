using System.Buffers.Binary;

namespace Agar2D.Messages;

public static class NetFraming
{
    public const int HeaderSize = 5;
    public const int MaxPayloadBytes = 256 * 1024;

    public static void WriteHeader(Span<byte> header, int payloadLen, MessageType type)
    {
        BinaryPrimitives.WriteInt32LittleEndian(header[..4], payloadLen);
        header[4] = (byte)type;
    }

    public static (int payloadLen, MessageType type) ReadHeader(ReadOnlySpan<byte> header)
    {
        int len = BinaryPrimitives.ReadInt32LittleEndian(header[..4]);
        var type = (MessageType)header[4];
        return (len, type);
    }
}
