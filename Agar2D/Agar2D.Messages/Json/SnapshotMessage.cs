using Agar2D.Messages.State;

namespace Agar2D.Messages.Json;

public sealed class SnapshotMessage : IJsonMessage
{
    public MessageType Type => MessageType.Snapshot;

    public long ServerTimeMs { get; set; }
    public List<PlayerCellState> Players { get; set; } = new();
    public List<FoodState> Foods { get; set; } = new();
}
