namespace SignalRApp.Contracts;

public interface IChatClient
{
    Task ReceiveMessage(ChatMessage message);
    Task ReceiveHistory(IReadOnlyList<ChatMessage> messages);
    Task PresenceUpdated(RoomPresence presence);
}
