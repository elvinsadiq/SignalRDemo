using SignalRApp.Contracts;

namespace BlazorServer.Services;

public sealed class InMemoryPresenceTracker : IPresenceTracker
{
    private readonly Lock _sync = new();
    private readonly Dictionary<string, string> _connectionRooms = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _roomMembers = new(StringComparer.OrdinalIgnoreCase);

    public PresenceTransition JoinRoom(string connectionId, string room)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(room);

        lock (_sync)
        {
            RoomPresence? previousPresence = null;

            if (_connectionRooms.TryGetValue(connectionId, out string? previousRoom))
            {
                if (string.Equals(previousRoom, room, StringComparison.OrdinalIgnoreCase))
                {
                    int unchangedCount = _roomMembers.TryGetValue(previousRoom, out HashSet<string>? sameMembers)
                        ? sameMembers.Count
                        : 0;
                    return new PresenceTransition(null, new RoomPresence(previousRoom, unchangedCount), false);
                }

                if (_roomMembers.TryGetValue(previousRoom, out HashSet<string>? previousMembers))
                {
                    previousMembers.Remove(connectionId);
                    if (previousMembers.Count == 0)
                    {
                        _roomMembers.Remove(previousRoom);
                    }

                    previousPresence = new RoomPresence(previousRoom, previousMembers.Count);
                }
            }

            if (!_roomMembers.TryGetValue(room, out HashSet<string>? currentMembers))
            {
                currentMembers = new HashSet<string>(StringComparer.Ordinal);
                _roomMembers[room] = currentMembers;
            }

            currentMembers.Add(connectionId);
            _connectionRooms[connectionId] = room;

            return new PresenceTransition(previousPresence, new RoomPresence(room, currentMembers.Count), true);
        }
    }

    public RoomPresence? RemoveConnection(string connectionId)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return null;
        }

        lock (_sync)
        {
            if (!_connectionRooms.Remove(connectionId, out string? room))
            {
                return null;
            }

            int remaining = 0;
            if (_roomMembers.TryGetValue(room, out HashSet<string>? members))
            {
                members.Remove(connectionId);
                remaining = members.Count;
                if (remaining == 0)
                {
                    _roomMembers.Remove(room);
                }
            }

            return new RoomPresence(room, remaining);
        }
    }

    public string? GetRoom(string connectionId)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return null;
        }

        lock (_sync)
        {
            return _connectionRooms.TryGetValue(connectionId, out string? room) ? room : null;
        }
    }

    public RoomPresence GetPresence(string room)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(room);

        lock (_sync)
        {
            int count = _roomMembers.TryGetValue(room, out HashSet<string>? members) ? members.Count : 0;
            return new RoomPresence(room, count);
        }
    }
}
