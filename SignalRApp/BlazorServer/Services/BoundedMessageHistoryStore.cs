using BlazorServer.Options;
using Microsoft.Extensions.Options;
using SignalRApp.Contracts;

namespace BlazorServer.Services;

public sealed class BoundedMessageHistoryStore : IMessageHistoryStore
{
    // Fixed ring buffer avoids per-message queue node allocations and racy count eviction under burst writes.
    private readonly ChatMessage[] _buffer;
    private readonly Lock _sync = new();
    private int _start;
    private int _count;

    public BoundedMessageHistoryStore(IOptions<RealtimeOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        int capacity = options.Value.HistoryCapacity;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _buffer = new ChatMessage[capacity];
    }

    public void Append(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (_sync)
        {
            if (_count < _buffer.Length)
            {
                _buffer[(_start + _count) % _buffer.Length] = message;
                _count++;
                return;
            }

            _buffer[_start] = message;
            _start = (_start + 1) % _buffer.Length;
        }
    }

    public IReadOnlyList<ChatMessage> GetRecent()
    {
        lock (_sync)
        {
            if (_count == 0)
            {
                return Array.Empty<ChatMessage>();
            }

            var snapshot = new ChatMessage[_count];
            for (int i = 0; i < _count; i++)
            {
                snapshot[i] = _buffer[(_start + i) % _buffer.Length];
            }

            return snapshot;
        }
    }
}
