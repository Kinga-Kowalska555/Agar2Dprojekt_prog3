namespace Agar2D.Messages.Binary;

public interface IBinaryMessage
{
    MessageType Type { get; }
    int GetPayloadLength();
    void Serialize(Span<byte> destination);
}

