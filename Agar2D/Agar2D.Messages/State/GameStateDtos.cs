namespace Agar2D.Messages.State;

public sealed class PlayerCellState
{
    public int Id { get; set; }
    public string Name { get; set; } = "Player";
    public float X { get; set; }
    public float Y { get; set; }
    public float Radius { get; set; }
}

public sealed class FoodState
{
    public int Id { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Radius { get; set; }
}
