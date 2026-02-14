using System.Numerics;
using System.Net.Sockets;
using System.Threading;
using Agar2D.Messages;
using Agar2D.Messages.Binary;
using Agar2D.Messages.Json;
using Agar2D.Networking;
using Agar2D.ClientApp.Interp;
using Agar2D.ClientApp.Render;
using Raylib_cs;

namespace Agar2D.ClientApp;

public sealed class GameClient
{
    private readonly string _host;
    private readonly int _port;

    private TcpClient? _tcp;
    private NetworkConnection? _conn;
    private readonly CancellationTokenSource _cts = new();

    private int _myId = 0;
    private float _worldSize = 2000f;

    private readonly SnapshotBuffer _buffer = new();
    private readonly Camera2DController _camera = new();

    private readonly object _inputLock = new();
    private Vector2 _latestDir = Vector2.Zero;

    private const int InputSendHz = 30;

    public GameClient(string host, int port)
    {
        _host = host;
        _port = port;
    }

    public async Task RunAsync()
    {
        Console.Write("Name: ");
        string name = Console.ReadLine() ?? "Player";

        Task? inputLoopTask = null;

        try
        {
            _tcp = new TcpClient();
            await _tcp.ConnectAsync(_host, _port);
            _tcp.NoDelay = true;

            _conn = new NetworkConnection(_tcp.GetStream());
            _conn.MessageReceived += OnMessage;
            _conn.Disconnected += () => _cts.Cancel();

            _ = _conn.StartReadingAsync(_cts.Token);

            await _conn.SendBinaryAsync(new JoinMessage(name), _cts.Token);

            Raylib.InitWindow(1280, 720, "Agar2D (raylib-cs) - Client");
            Raylib.SetTargetFPS(60);

            inputLoopTask = Task.Run(() => InputSendLoopAsync(_cts.Token));

            while (!Raylib.WindowShouldClose() && !_cts.IsCancellationRequested)
            {
                float dt = Raylib.GetFrameTime();

                var render = _buffer.Sample(Raylib.GetTime());

                if (_myId != 0 && render.Players.TryGetValue(_myId, out var me))
                {
                    _camera.TargetWorld = new Vector2(me.X, me.Y);
                    _camera.TargetZoom = Math.Clamp(1.6f * (40f / Math.Max(20f, me.Radius)), 0.3f, 1.6f);
                }

                _camera.Update(dt);

                if (_myId != 0)
                {
                    var mouse = Raylib.GetMousePosition();
                    var worldMouse = _camera.ScreenToWorld(mouse);

                    Vector2 dir = worldMouse - _camera.TargetWorld;
                    if (dir.LengthSquared() > 1e-6f) dir = Vector2.Normalize(dir);
                    else dir = Vector2.Zero;

                    lock (_inputLock) _latestDir = dir;
                }
                else
                {
                    lock (_inputLock) _latestDir = Vector2.Zero;
                }

                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Black);

                _camera.BeginMode2D();

                DrawWorldBounds(_worldSize);

                foreach (var f in render.Foods.Values)
                    Raylib.DrawCircleV(new Vector2(f.X, f.Y), f.Radius, Color.Yellow);



                foreach (var p in render.Players.Values.OrderBy(x => x.Radius))
                {
                    var pos = new Vector2(p.X, p.Y);
                    var col = (p.Id == _myId) ? Color.Green : Color.Red;

                    Raylib.DrawCircleV(pos, p.Radius, col);
                    Raylib.DrawCircleLines((int)pos.X, (int)pos.Y, p.Radius, Color.White);
                    Raylib.DrawText(p.Name, (int)(pos.X - p.Radius), (int)(pos.Y - p.Radius - 16), 16, Color.White);
                }

                _camera.EndMode2D();

                DrawMinimap(render, _myId, _worldSize);

                Raylib.DrawText($"MyId: {_myId} | Players: {render.Players.Count}",
                    10, 10, 20, Color.RayWhite);
                Raylib.DrawText("ESC to close", 10, 36, 18, Color.Gray);

                Raylib.EndDrawing();
            }

            _cts.Cancel();

            try
            {
                if (Raylib.IsWindowReady())
                    Raylib.CloseWindow();
            }
            catch { }

            if (inputLoopTask != null)
            {
                try { await inputLoopTask; } catch { }
            }

        }
        finally
        {
            try { _cts.Cancel(); } catch { }
            try { _tcp?.Close(); } catch { }
        }
    }

    private async Task InputSendLoopAsync(CancellationToken ct)
    {
        var delay = TimeSpan.FromMilliseconds(1000.0 / InputSendHz);
        Vector2 lastSent = new(float.NaN, float.NaN);

        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(delay, ct); }
            catch { break; }

            var conn = _conn;
            if (conn == null) continue;
            if (_myId == 0) continue;

            Vector2 dir;
            lock (_inputLock) dir = _latestDir;

            if (ApproximatelyEqual(dir, lastSent))
                continue;

            lastSent = dir;

            try
            {
                await conn.SendBinaryAsync(new InputMessage(dir.X, dir.Y), ct);
            }
            catch
            {
                break;
            }
        }
    }

    private static bool ApproximatelyEqual(Vector2 a, Vector2 b)
    {
        if (float.IsNaN(b.X) || float.IsNaN(b.Y)) return false;
        return MathF.Abs(a.X - b.X) < 1e-4f && MathF.Abs(a.Y - b.Y) < 1e-4f;
    }

    private void OnMessage(MessageType type, object obj)
    {
        switch (obj)
        {
            case WelcomeMessage w:
                _myId = w.PlayerId;
                _worldSize = w.WorldSize;
                Console.WriteLine($"Welcome! id={_myId}");
                break;

            case SnapshotMessage s:
                _buffer.Push(s, Raylib.GetTime());
                break;
        }
    }

    private static void DrawWorldBounds(float size)
    {
        float s = size;
        Raylib.DrawRectangleLines((int)-s, (int)-s, (int)(2 * s), (int)(2 * s), Color.DarkGray);
    }

    private static void DrawMinimap(RenderState render, int myId, float worldSize)
    {
        const int pad = 12;
        const int size = 220;

        int x0 = Raylib.GetScreenWidth() - size - pad;
        int y0 = Raylib.GetScreenHeight() - size - pad;

        var bg = new Color(0, 0, 0, 140);
        var border = new Color(255, 255, 255, 160);

        Raylib.DrawRectangle(x0, y0, size, size, bg);
        Raylib.DrawRectangleLines(x0, y0, size, size, border);

        Vector2 Map(float wx, float wy)
        {
            float nx = (wx + worldSize) / (2f * worldSize);
            float ny = (wy + worldSize) / (2f * worldSize);
            float sx = x0 + nx * size;
            float sy = y0 + ny * size;
            return new Vector2(sx, sy);
        }

        foreach (var f in render.Foods.Values)
        {
            var p = Map(f.X, f.Y);
            Raylib.DrawPixel((int)p.X, (int)p.Y, Color.Yellow);
        }

        foreach (var pState in render.Players.Values)
        {
            var p = Map(pState.X, pState.Y);
            var col = (pState.Id == myId) ? Color.Green : Color.Red;
            int r = (int)Math.Clamp(pState.Radius / 25f, 2f, 6f);

            Raylib.DrawCircle((int)p.X, (int)p.Y, r, col);
            Raylib.DrawCircleLines((int)p.X, (int)p.Y, r, Color.White);
        }

        Raylib.DrawText("MINIMAP", x0 + 8, y0 + 6, 16, Color.RayWhite);
    }

}
