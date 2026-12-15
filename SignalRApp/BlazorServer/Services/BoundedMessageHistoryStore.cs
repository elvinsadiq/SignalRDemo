using BlazorServer.Options;
using Microsoft.Extensions.Options;
using SignalRApp.Contracts;

namespace BlazorServer.Services;

public sealed class BoundedMessageHistoryStore : IMessageHistoryStore
{
    private readonly int _capacity;
    private readonly int _maxRooms;
    private readonly Lock _sync = new();
    private readonly Dictionary<string, RoomEntry> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _lruOrder = new();

    public BoundedMessageHistoryStore(IOptions<RealtimeOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        int capacity = options.Value.HistoryCapacity;
        int maxRooms = options.Value.MaxRooms;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRooms);

        _capacity = capacity;
        _maxRooms = maxRooms;
    }

    public void Append(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        string room = NormalizeRoom(message.Room);

        lock (_sync)
        {
            if (!_rooms.TryGetValue(room, out RoomEntry? entry))
            {
                if (_rooms.Count >= _maxRooms)
                {
                    EvictLeastRecentlyUsedRoom();
                }

                LinkedListNode<string> node = _lruOrder.AddLast(room);
                entry = new RoomEntry(new RingBuffer(_capacity), node);
                _rooms.Add(room, entry);
            }
            else
            {
                TouchRoom(entry.LruNode);
            }

            entry.Buffer.Append(message);
        }
    }

    public IReadOnlyList<ChatMessage> GetRecent(string room = RoomNames.Lobby)
    {
        string normalizedRoom = NormalizeRoom(room);

        lock (_sync)
        {
            if (!_rooms.TryGetValue(normalizedRoom, out RoomEntry? entry))
            {
                return Array.Empty<ChatMessage>();
            }

            TouchRoom(entry.LruNode);
            return entry.Buffer.Snapshot();
        }
    }

    private void TouchRoom(LinkedListNode<string> node)
    {
        if (!ReferenceEquals(node, _lruOrder.Last))
        {
            _lruOrder.Remove(node);
            _lruOrder.AddLast(node);
        }
    }

    private void EvictLeastRecentlyUsedRoom()
    {
        // Keep the default lobby when other rooms exist so traffic spikes do not drop shared history.
        LinkedListNode<string>? candidate = _lruOrder.First;
        while (candidate is not null &&
               string.Equals(candidate.Value, RoomNames.Lobby, StringComparison.OrdinalIgnoreCase) &&
               candidate.Next is not null)
        {
            candidate = candidate.Next;
        }

        if (candidate is not null)
        {
            _lruOrder.Remove(candidate);
            _rooms.Remove(candidate.Value);
        }
    }

    private static string NormalizeRoom(string? room) =>
        string.IsNullOrWhiteSpace(room) ? RoomNames.Lobby : room.Trim();

    private sealed class RoomEntry(RingBuffer buffer, LinkedListNode<string> lruNode)
    {
        public RingBuffer Buffer { get; } = buffer;
        public LinkedListNode<string> LruNode { get; } = lruNode;
    }

    private sealed class RingBuffer(int capacity)
    {
        // Fixed ring buffer avoids per-message queue node allocations and racy count eviction under burst writes.
        private readonly ChatMessage[] _buffer = new ChatMessage[capacity];
        private int _start;
        private int _count;

        public void Append(ChatMessage message)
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

        public ChatMessage[] Snapshot()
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
