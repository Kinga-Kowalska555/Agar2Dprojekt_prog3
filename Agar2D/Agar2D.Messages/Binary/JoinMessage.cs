using System.Buffers.Binary;
using System.Text;

namespace Agar2D.Messages.Binary;

public sealed class JoinMessage : IBinaryMessage
{
    public MessageType Type => MessageType.Join;
    public string Name { get; }

    public JoinMessage(string name)
    {
        Name = string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim();
        if (Name.Length > 24) Name = Name[..24];
    }

    public int GetPayloadLength()
    {
        int nameBytes = Encoding.UTF8.GetByteCount(Name);
        return 4 + nameBytes; 
    }

    public void Serialize(Span<byte> destination)
    {
        int nameLen = Encoding.UTF8.GetByteCount(Name);
        BinaryPrimitives.WriteInt32LittleEndian(destination[..4], nameLen);
        Encoding.UTF8.GetBytes(Name, destination[4..]);
    }

    public static JoinMessage Deserialize(ReadOnlySpan<byte> payload)
    {
        int nameLen = BinaryPrimitives.ReadInt32LittleEndian(payload[..4]);
        nameLen = Math.Clamp(nameLen, 0, payload.Length - 4);
        string name = Encoding.UTF8.GetString(payload.Slice(4, nameLen));
        return new JoinMessage(name);
    }
}
