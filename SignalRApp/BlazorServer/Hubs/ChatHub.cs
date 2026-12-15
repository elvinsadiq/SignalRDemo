using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SignalRApp.Contracts;

namespace BlazorServer.Hubs;

public sealed class ChatHub : Hub<IChatClient>, IChatHub
{
    private readonly IMessageHistoryStore _historyStore;
    private readonly IPresenceTracker _presenceTracker;
    private readonly RealtimeOptions _options;

    public ChatHub(
        IMessageHistoryStore historyStore,
        IPresenceTracker presenceTracker,
        IOptions<RealtimeOptions> options)
    {
        _historyStore = historyStore;
        _presenceTracker = presenceTracker;
        _options = options.Value;
    }

    public override async Task OnConnectedAsync()
    {
        PresenceTransition transition = _presenceTracker.JoinRoom(Context.ConnectionId, RoomNames.Lobby);
        await Groups.AddToGroupAsync(Context.ConnectionId, RoomNames.Lobby);

        IReadOnlyList<ChatMessage> recent = _historyStore.GetRecent(RoomNames.Lobby);
        if (recent.Count > 0)
        {
            await Clients.Caller.ReceiveHistory(recent);
        }

        await Clients.Group(RoomNames.Lobby).PresenceUpdated(transition.CurrentRoom);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        RoomPresence? departure = _presenceTracker.RemoveConnection(Context.ConnectionId);
        if (departure is not null)
        {
            await Clients.Group(departure.Room).PresenceUpdated(departure);
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinRoom(string room)
    {
        string normalizedRoom = NormalizeAndValidateRoom(room);
        PresenceTransition transition = _presenceTracker.JoinRoom(Context.ConnectionId, normalizedRoom);

        if (transition.RoomChanged)
        {
            if (transition.PreviousRoom is { } previous)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, previous.Room);
                await Clients.Group(previous.Room).PresenceUpdated(previous);
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, transition.CurrentRoom.Room);
        }

        // Send room history even when empty so the caller resets its message list on room switches.
        await Clients.Caller.ReceiveHistory(_historyStore.GetRecent(transition.CurrentRoom.Room));

        if (transition.RoomChanged)
        {
            await Clients.Group(transition.CurrentRoom.Room).PresenceUpdated(transition.CurrentRoom);
        }
        else
        {
            await Clients.Caller.PresenceUpdated(transition.CurrentRoom);
        }
    }

    public Task SendMessage(string user, string message)
    {
        string normalizedUser = user?.Trim() ?? string.Empty;
        string normalizedText = message?.Trim() ?? string.Empty;

        if (normalizedUser.Length == 0 || normalizedUser.Length > _options.MaxUserLength)
        {
            throw new HubException($"User name must be between 1 and {_options.MaxUserLength} characters.");
        }

        if (normalizedText.Length == 0 || normalizedText.Length > _options.MaxMessageLength)
        {
            throw new HubException($"Message must be between 1 and {_options.MaxMessageLength} characters.");
        }

        string room = _presenceTracker.GetRoom(Context.ConnectionId) ?? RoomNames.Lobby;
        var payload = new ChatMessage(normalizedUser, normalizedText, DateTimeOffset.UtcNow, room);
        _historyStore.Append(payload);

        return Clients.Group(room).ReceiveMessage(payload);
    }

    private string NormalizeAndValidateRoom(string room)
    {
        string normalized = room?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length == 0 || normalized.Length > _options.MaxRoomNameLength)
        {
            throw new HubException($"Room name must be between 1 and {_options.MaxRoomNameLength} characters.");
        }

        foreach (char ch in normalized)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch != '-' && ch != '_')
            {
                throw new HubException("Room name may only contain letters, digits, '-' and '_'.");
            }
        }

        return normalized;
    }
}
