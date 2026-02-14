using System.Net.Sockets;
using System.Threading;
using Agar2D.Messages.Binary;
using Agar2D.Messages.Json;
using Agar2D.Networking;

namespace Agar2D.ServerApp;

public sealed class ClientConnection : IDisposable
{
    private readonly TcpClient _tcp;
    private readonly NetworkConnection _conn;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public int PlayerId { get; set; } = 0;

    public event Action<string>? Joined;
    public event Action<float, float>? InputReceived;
    public event Action? Disconnected;

    public ClientConnection(TcpClient tcp, NetworkConnection conn)
    {
        _tcp = tcp;
        _conn = conn;

        _conn.MessageReceived += OnMessage;
        _conn.Disconnected += () => Disconnected?.Invoke();
    }

    public Task StartAsync(CancellationToken ct) => _conn.StartReadingAsync(ct);

    private void OnMessage(Agar2D.Messages.MessageType type, object msg)
    {
        switch (msg)
        {
            case JoinMessage join:
                Joined?.Invoke(join.Name);
                break;

            case InputMessage input:
                InputReceived?.Invoke(input.DirX, input.DirY);
                break;
        }
    }

    public async Task SendWelcomeAsync(WelcomeMessage welcome, CancellationToken ct)
    {
        await _sendLock.WaitAsync(ct);
        try
        {
            await _conn.SendJsonAsync(Agar2D.Messages.MessageType.Welcome, welcome, ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task SendSnapshotPayloadAsync(ReadOnlyMemory<byte> payload, CancellationToken ct)
    {
        await _sendLock.WaitAsync(ct);
        try
        {
            await _conn.SendFramedAsync(Agar2D.Messages.MessageType.Snapshot, payload, ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }
    private int _disposedFlag = 0;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposedFlag, 1) != 0) return;

        try { _conn.Dispose(); } catch { }
        try { _tcp.Dispose(); } catch { }
        try { _sendLock.Dispose(); } catch { }
    }


   
}
