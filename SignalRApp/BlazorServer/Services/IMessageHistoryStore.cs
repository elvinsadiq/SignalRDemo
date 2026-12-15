using SignalRApp.Contracts;

namespace BlazorServer.Services;

public interface IMessageHistoryStore
{
    void Append(ChatMessage message);
    IReadOnlyList<ChatMessage> GetRecent(string room = RoomNames.Lobby);
}
