namespace SignalRApp.Contracts;

public interface IChatHub
{
    Task JoinRoom(string room);
    Task SendMessage(string user, string message);
}
