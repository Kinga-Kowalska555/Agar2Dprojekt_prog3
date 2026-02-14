using System.Numerics;
using Agar2D.Messages.Json;
using Agar2D.Messages.State;

namespace Agar2D.ServerApp;

public sealed class World
{
    public float WorldSize { get; }
    private const int TargetFoodCount = 600;

    private readonly Random _rng = new();

    private readonly Dictionary<int, Player> _players = new();
    private readonly Dictionary<int, Food> _foods = new();
    private int _nextFoodId = 1;

    public World(float worldSize)
    {
        WorldSize = worldSize;
    }

    public void SpawnPlayer(int id, string name)
    {
        var p = new Player
        {
            Id = id,
            Name = name,
            Pos = RandomPos(),
            Radius = 30f
        };
        _players[id] = p;
    }

    public void RemovePlayer(int id) => _players.Remove(id);

    public void SetPlayerInput(int id, float dx, float dy)
    {
        if (!_players.TryGetValue(id, out var p))
            return;

        p.InputDir = new Vector2(dx, dy);

        float len2 = p.InputDir.LengthSquared();
        if (len2 < 0.0001f)
        {
            p.InputDir = Vector2.Zero;
        }
        else if (len2 > 1.0001f)
        {
            p.InputDir = Vector2.Normalize(p.InputDir);
        }
    }

    public void EnsureFoodCount(int target)
    {
        while (_foods.Count < target)
            SpawnFood();
    }

    private void SpawnFood()
    {
        int id = _nextFoodId++;
        _foods[id] = new Food
        {
            Id = id,
            Pos = RandomPos(),
            Radius = 6f + (float)_rng.NextDouble() * 4f
        };
    }

    public void Update(float dt)
    {
        EnsureFoodCount(TargetFoodCount);

        foreach (var p in _players.Values)
        {
            float speed = SpeedFromRadius(p.Radius);
            p.Pos += p.InputDir * speed * dt;

            p.Pos.X = Math.Clamp(p.Pos.X, -WorldSize, WorldSize);
            p.Pos.Y = Math.Clamp(p.Pos.Y, -WorldSize, WorldSize);
        }

        var eatenFood = new HashSet<int>();

        foreach (var p in _players.Values)
        {
            foreach (var kv in _foods)
            {
                int fid = kv.Key;
                if (eatenFood.Contains(fid)) continue;

                var f = kv.Value;

                float rr = p.Radius + f.Radius;
                if (Vector2.DistanceSquared(p.Pos, f.Pos) < rr * rr)
                {
                    eatenFood.Add(fid);

                    float p2 = p.Radius * p.Radius;
                    float f2 = f.Radius * f.Radius;
                    p.Radius = MathF.Sqrt(p2 + f2 * 0.8f);
                }
            }
        }

        foreach (var fid in eatenFood)
            _foods.Remove(fid);

        var playersToRemove = new HashSet<int>();
        var ids = _players.Keys.ToList();

        for (int i = 0; i < ids.Count; i++)
            for (int j = i + 1; j < ids.Count; j++)
            {
                var a = _players[ids[i]];
                var b = _players[ids[j]];

                if (playersToRemove.Contains(a.Id) || playersToRemove.Contains(b.Id))
                    continue;

                float dist2 = Vector2.DistanceSquared(a.Pos, b.Pos);

                float aMin = a.Radius - b.Radius;
                if (a.Radius > b.Radius * 1.01f && aMin > 0f && dist2 < aMin * aMin)
                {
                    playersToRemove.Add(b.Id);
                    a.Radius = MathF.Sqrt(a.Radius * a.Radius + b.Radius * b.Radius);
                    continue;
                }

                float bMin = b.Radius - a.Radius;
                if (b.Radius > a.Radius * 1.01f && bMin > 0f && dist2 < bMin * bMin)
                {
                    playersToRemove.Add(a.Id);
                    b.Radius = MathF.Sqrt(b.Radius * b.Radius + a.Radius * a.Radius);
                }
            }

        foreach (var id in playersToRemove)
            _players.Remove(id);
    }

    public SnapshotMessage BuildSnapshot(long serverTimeMs)
    {
        return new SnapshotMessage
        {
            ServerTimeMs = serverTimeMs,
            Players = _players.Values.Select(p => new PlayerCellState
            {
                Id = p.Id,
                Name = p.Name,
                X = p.Pos.X,
                Y = p.Pos.Y,
                Radius = p.Radius
            }).ToList(),
            Foods = _foods.Values.Select(f => new FoodState
            {
                Id = f.Id,
                X = f.Pos.X,
                Y = f.Pos.Y,
                Radius = f.Radius
            }).ToList()
        };
    }

    private Vector2 RandomPos()
    {
        float x = (float)(_rng.NextDouble() * 2 - 1) * WorldSize;
        float y = (float)(_rng.NextDouble() * 2 - 1) * WorldSize;
        return new Vector2(x, y);
    }


    private static float SpeedFromRadius(float r)
    {
        const float baseSpeed = 520f;

        float slow = 1f / (1f + (r / 260f));

        float speed = baseSpeed * slow;

        return MathF.Max(speed, 220f);
    }



    private sealed class Player
    {
        public int Id;
        public string Name = "Player";
        public Vector2 Pos;
        public Vector2 InputDir;
        public float Radius;
    }

    private sealed class Food
    {
        public int Id;
        public Vector2 Pos;
        public float Radius;
    }
}
