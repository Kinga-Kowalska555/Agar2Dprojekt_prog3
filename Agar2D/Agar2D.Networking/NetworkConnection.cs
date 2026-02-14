using System.Buffers;
using System.Text.Json;
using Agar2D.Messages;
using Agar2D.Messages.Binary;
using Agar2D.Messages.Json;

namespace Agar2D.Networking;

public sealed class NetworkConnection : IDisposable
{
    private readonly Stream _stream;
    private readonly byte[] _header = new byte[NetFraming.HeaderSize];
    private bool _disposed;

    public event Action<MessageType, object>? MessageReceived;
    public event Action? Disconnected;

    public NetworkConnection(Stream stream)
    {
        _stream = stream;
    }

    public async Task StartReadingAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                bool ok = await ReadExactlyAsync(_header, ct).ConfigureAwait(false);
                if (!ok) break;

                var (len, type) = NetFraming.ReadHeader(_header);

                if (len < 0 || len > NetFraming.MaxPayloadBytes) break;

                byte[] payload = ArrayPool<byte>.Shared.Rent(Math.Max(1, len));
                try
                {
                    if (len > 0)
                    {
                        bool ok2 = await ReadExactlyAsync(payload.AsMemory(0, len), ct).ConfigureAwait(false);
                        if (!ok2) break;
                    }

                    object msgObj = Deserialize(type, payload.AsSpan(0, len));
                    MessageReceived?.Invoke(type, msgObj);
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(payload);
                }
            }
        }
        catch
        {
    
        }
        finally
        {
            Disconnected?.Invoke();
        }
    }

    public async Task SendBinaryAsync(IBinaryMessage msg, CancellationToken ct)
    {
        int len = msg.GetPayloadLength();
        if (len < 0 || len > NetFraming.MaxPayloadBytes) throw new InvalidOperationException("Payload too large.");

        byte[] buffer = ArrayPool<byte>.Shared.Rent(NetFraming.HeaderSize + len);
        try
        {
            NetFraming.WriteHeader(buffer.AsSpan(0, NetFraming.HeaderSize), len, msg.Type);
            msg.Serialize(buffer.AsSpan(NetFraming.HeaderSize, len));

            await _stream.WriteAsync(buffer.AsMemory(0, NetFraming.HeaderSize + len), ct).ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public async Task SendFramedAsync(MessageType type, ReadOnlyMemory<byte> payload, CancellationToken ct)
    {
        int len = payload.Length;
        if (len < 0 || len > NetFraming.MaxPayloadBytes) throw new InvalidOperationException("Payload too large.");

        byte[] buffer = ArrayPool<byte>.Shared.Rent(NetFraming.HeaderSize + len);
        try
        {
            NetFraming.WriteHeader(buffer.AsSpan(0, NetFraming.HeaderSize), len, type);
            if (len > 0)
                payload.Span.CopyTo(buffer.AsSpan(NetFraming.HeaderSize, len));

            await _stream.WriteAsync(buffer.AsMemory(0, NetFraming.HeaderSize + len), ct).ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public async Task SendJsonAsync<T>(MessageType type, T obj, CancellationToken ct)
        where T : IJsonMessage
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(obj);
        if (payload.Length > NetFraming.MaxPayloadBytes) throw new InvalidOperationException("Payload too large.");

        await SendFramedAsync(type, payload, ct).ConfigureAwait(false);
    }

    private static object Deserialize(MessageType type, ReadOnlySpan<byte> payload)
    {

        return type switch
        {
            MessageType.Join => JoinMessage.Deserialize(payload),
            MessageType.Input => InputMessage.Deserialize(payload),

            MessageType.Welcome => JsonSerializer.Deserialize<WelcomeMessage>(payload)!,
            MessageType.Snapshot => JsonSerializer.Deserialize<SnapshotMessage>(payload)!,

            _ => payload.ToArray()
        };
    }

    private async Task<bool> ReadExactlyAsync(Memory<byte> buffer, CancellationToken ct)
    {
        int readTotal = 0;
        while (readTotal < buffer.Length)
        {
            int r = await _stream.ReadAsync(buffer.Slice(readTotal), ct).ConfigureAwait(false);
            if (r <= 0) return false;
            readTotal += r;
        }
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stream.Dispose();
    }
}
