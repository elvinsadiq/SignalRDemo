using SignalRApp.Contracts;

namespace BlazorServer.Services;

public readonly record struct PresenceTransition(
    RoomPresence? PreviousRoom,
    RoomPresence CurrentRoom,
    bool RoomChanged);

public interface IPresenceTracker
{
    PresenceTransition JoinRoom(string connectionId, string room);
    RoomPresence? RemoveConnection(string connectionId);
    string? GetRoom(string connectionId);
    RoomPresence GetPresence(string room);
}
