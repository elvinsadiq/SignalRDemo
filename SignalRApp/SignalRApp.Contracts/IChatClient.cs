namespace SignalRApp.Contracts;

public interface IChatClient
{
    Task ReceiveMessage(ChatMessage message);
}
