using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SignalRApp.Contracts;

namespace BlazorServer.Hubs;

public sealed class ChatHub : Hub<IChatClient>, IChatHub
{
    private readonly IMessageHistoryStore _historyStore;
    private readonly RealtimeOptions _options;

    public ChatHub(IMessageHistoryStore historyStore, IOptions<RealtimeOptions> options)
    {
        _historyStore = historyStore;
        _options = options.Value;
    }

    public override async Task OnConnectedAsync()
    {
        IReadOnlyList<ChatMessage> recent = _historyStore.GetRecent();
        if (recent.Count > 0)
        {
            await Clients.Caller.ReceiveHistory(recent);
        }

        await base.OnConnectedAsync();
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

        var payload = new ChatMessage(normalizedUser, normalizedText, DateTimeOffset.UtcNow);
        _historyStore.Append(payload);

        return Clients.All.ReceiveMessage(payload);
    }
}
