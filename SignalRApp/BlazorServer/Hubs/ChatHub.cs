using Microsoft.AspNetCore.SignalR;
using SignalRApp.Contracts;

namespace BlazorServer.Hubs;

public sealed class ChatHub : Hub<IChatClient>, IChatHub
{
    public Task SendMessage(string user, string message)
    {
        var payload = new ChatMessage(user, message, DateTimeOffset.UtcNow);
        return Clients.All.ReceiveMessage(payload);
    }
}
