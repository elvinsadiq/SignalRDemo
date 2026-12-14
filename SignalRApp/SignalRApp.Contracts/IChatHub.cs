namespace SignalRApp.Contracts;

public interface IChatHub
{
    Task SendMessage(string user, string message);
}
