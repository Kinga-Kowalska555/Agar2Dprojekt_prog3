namespace Agar2D.Messages.Json;

public sealed class WelcomeMessage : IJsonMessage
{
    public MessageType Type => MessageType.Welcome;
    public int PlayerId { get; set; }
    public float WorldSize { get; set; }
}
