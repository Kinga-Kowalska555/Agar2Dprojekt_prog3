using System.Buffers.Binary;

namespace Agar2D.Messages.Binary;

public sealed class InputMessage : IBinaryMessage
{
    public MessageType Type => MessageType.Input;

    public float DirX { get; }
    public float DirY { get; }

    public InputMessage(float dirX, float dirY)
    {
        DirX = dirX;
        DirY = dirY;
    }

    public int GetPayloadLength() => 8;

    public void Serialize(Span<byte> destination)
    {
        BinaryPrimitives.WriteSingleLittleEndian(destination[..4], DirX);
        BinaryPrimitives.WriteSingleLittleEndian(destination[4..8], DirY);
    }

    public static InputMessage Deserialize(ReadOnlySpan<byte> payload)
    {
        float x = BinaryPrimitives.ReadSingleLittleEndian(payload[..4]);
        float y = BinaryPrimitives.ReadSingleLittleEndian(payload[4..8]);
        return new InputMessage(x, y);
    }
}
