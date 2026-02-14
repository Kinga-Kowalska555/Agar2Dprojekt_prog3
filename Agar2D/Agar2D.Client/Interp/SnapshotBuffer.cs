using Agar2D.Messages.Json;
using Agar2D.Messages.State;

namespace Agar2D.ClientApp.Interp;

public sealed class SnapshotBuffer
{
    private readonly object _lock = new();

    private readonly Queue<(double localTime, SnapshotMessage snap)> _queue = new();

    private const double InterpDelaySec = 0.10;
    private const int MaxSnapshots = 30;

    public void Push(SnapshotMessage snap, double localTime)
    {
        lock (_lock)
        {
            _queue.Enqueue((localTime, snap));
            while (_queue.Count > MaxSnapshots)
                _queue.Dequeue();
        }
    }

    public RenderState Sample(double localTime)
    {
        (double localTime, SnapshotMessage snap)[] snapshotCopy;

        lock (_lock)
        {
            if (_queue.Count == 0)
                return RenderState.Empty();

            snapshotCopy = _queue.ToArray();
        }

        double targetTime = localTime - InterpDelaySec;

        SnapshotMessage? s0 = null;
        double t0 = 0;

        SnapshotMessage? s1 = null;
        double t1 = 0;

        foreach (var (t, s) in snapshotCopy)
        {
            if (t <= targetTime || s0 == null)
            {
                s0 = s;
                t0 = t;
            }

            if (t >= targetTime)
            {
                s1 = s;
                t1 = t;
                break;
            }
        }

        if (s0 == null)
            return RenderState.Empty();

        if (s1 == null || t1 <= t0)
            return RenderState.FromSnapshot(s0);

        float alpha = (float)((targetTime - t0) / (t1 - t0));
        alpha = Math.Clamp(alpha, 0f, 1f);

        return RenderState.Lerp(s0, s1, alpha);
    }
}

public sealed class RenderState
{
    public Dictionary<int, PlayerCellState> Players { get; } = new();
    public Dictionary<int, FoodState> Foods { get; } = new();

    public static RenderState Empty() => new();

    public static RenderState FromSnapshot(SnapshotMessage s)
    {
        var r = new RenderState();

        foreach (var p in s.Players)
            r.Players[p.Id] = p;

        foreach (var f in s.Foods)
            r.Foods[f.Id] = f;

        return r;
    }

    public static RenderState Lerp(SnapshotMessage a, SnapshotMessage b, float t)
    {
        var r = new RenderState();

        var bPlayers = b.Players.ToDictionary(x => x.Id);

        foreach (var pa in a.Players)
        {
            if (bPlayers.TryGetValue(pa.Id, out var pb))
            {
                r.Players[pa.Id] = new PlayerCellState
                {
                    Id = pa.Id,
                    Name = pa.Name,
                    X = L(pa.X, pb.X, t),
                    Y = L(pa.Y, pb.Y, t),
                    Radius = L(pa.Radius, pb.Radius, t),
                };
            }
            else
            {
                r.Players[pa.Id] = pa;
            }
        }

        foreach (var pb in b.Players)
        {
            if (!r.Players.ContainsKey(pb.Id))
                r.Players[pb.Id] = pb;
        }

        foreach (var f in b.Foods)
            r.Foods[f.Id] = f;

        return r;
    }

    private static float L(float x, float y, float t) => x + (y - x) * t;
}
