using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Agar2D.Messages;
using Agar2D.Messages.Binary;
using Agar2D.Messages.Json;
using Agar2D.Networking;

namespace Agar2D.ServerApp;

public sealed class GameServer
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly World _world = new(worldSize: 2000f);

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _nextPlayerId = 1;

    private readonly List<ClientConnection> _clients = new();

    private readonly ConcurrentQueue<ClientConnection> _pendingDisconnects = new();

    public GameServer(string host, int port)
    {
        _listener = new TcpListener(IPAddress.Parse(host), port);
    }

    public async Task RunAsync()
    {
        _listener.Start();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; _cts.Cancel(); };

        var acceptTask = AcceptLoopAsync(_cts.Token);
        var tickTask = TickLoopAsync(_cts.Token);

        await Task.WhenAll(acceptTask, tickTask);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await _listener.AcceptTcpClientAsync(ct);
            }
            catch
            {
                break;
            }

            tcp.NoDelay = true;

            var conn = new NetworkConnection(tcp.GetStream());
            var client = new ClientConnection(tcp, conn);

            client.Disconnected += () => _pendingDisconnects.Enqueue(client);

            client.Joined += (name) => OnClientJoined(client, name);
            client.InputReceived += (dx, dy) => OnClientInput(client, dx, dy);

            lock (_clients) _clients.Add(client);

            _ = client.StartAsync(ct);

            Console.WriteLine("Client connected.");
        }
    }

    private async Task TickLoopAsync(CancellationToken ct)
    {
        const int tickHz = 30;
        const int snapshotHz = 15;
        var tickDt = TimeSpan.FromSeconds(1.0 / tickHz);
        var snapDt = TimeSpan.FromSeconds(1.0 / snapshotHz);

        var nextTick = _clock.Elapsed;
        var nextSnap = _clock.Elapsed;

        _world.EnsureFoodCount(600);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                ProcessPendingDisconnects();

                var now = _clock.Elapsed;

                if (now >= nextTick)
                {
                    float dt = (float)tickDt.TotalSeconds;
                    _world.Update(dt);
                    nextTick += tickDt;
                }

                if (now >= nextSnap)
                {
                    await BroadcastSnapshotAsync(ct);
                    nextSnap += snapDt;
                }

                await Task.Delay(1, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TickLoop] {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    private void ProcessPendingDisconnects()
    {
        while (_pendingDisconnects.TryDequeue(out var client))
        {
            bool removed;
            lock (_clients)
                removed = _clients.Remove(client);

            if (!removed)
                continue;

            if (client.PlayerId != 0)
            {
                _world.RemovePlayer(client.PlayerId);
                Console.WriteLine($"Player disconnected: id={client.PlayerId}");
            }
            else
            {
                Console.WriteLine("Client disconnected (before join).");
            }

            try { client.Dispose(); } catch { }
        }
    }

    private void OnClientJoined(ClientConnection client, string name)
    {
        if (client.PlayerId != 0) return;

        int id = _nextPlayerId++;
        client.PlayerId = id;

        _world.SpawnPlayer(id, name);

        Console.WriteLine($"Player joined: id={id}, name={name}");

        var welcome = new WelcomeMessage { PlayerId = id, WorldSize = _world.WorldSize };
        _ = client.SendWelcomeAsync(welcome, _cts.Token);
    }

    private void OnClientInput(ClientConnection client, float dx, float dy)
    {
        if (client.PlayerId == 0) return;

        dx = Math.Clamp(dx, -1f, 1f);
        dy = Math.Clamp(dy, -1f, 1f);
        if (float.IsNaN(dx) || float.IsNaN(dy) || float.IsInfinity(dx) || float.IsInfinity(dy))
        {
            dx = 0f; dy = 0f;
        }

        _world.SetPlayerInput(client.PlayerId, dx, dy);
    }

    private async Task BroadcastSnapshotAsync(CancellationToken ct)
    {
        var snapshot = _world.BuildSnapshot(serverTimeMs: _clock.ElapsedMilliseconds);

        byte[] payload;
        try
        {
            payload = JsonSerializer.SerializeToUtf8Bytes(snapshot);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Broadcast] snapshot serialize failed: {ex.GetType().Name} - {ex.Message}");
            return;
        }

        List<ClientConnection> clientsCopy;
        lock (_clients) clientsCopy = _clients.ToList();

        var tasks = new List<Task>(clientsCopy.Count);

        foreach (var c in clientsCopy)
        {
            if (c.PlayerId == 0) continue;

            tasks.Add(Task.Run(async () =>
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(100); 

                try
                {
                    await c.SendSnapshotPayloadAsync(payload, timeoutCts.Token);
                }
                catch
                {
                    _pendingDisconnects.Enqueue(c);
                }
            }, ct));
        }

        try
        {
            await Task.WhenAll(tasks);
        }
        catch
        {

        }
    }

}
