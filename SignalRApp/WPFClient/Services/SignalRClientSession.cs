using Microsoft.AspNetCore.SignalR.Client;
using SignalRApp.Contracts;
using WPFClient.Configuration;

namespace WPFClient.Services;

public sealed class SignalRClientSession : ISignalRClientSession
{
    private readonly ClientOptions _options;
    private readonly HubConnection _chatConnection;
    private readonly HubConnection _counterConnection;
    private int _disposed;

    public SignalRClientSession(ClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;

        _chatConnection = new HubConnectionBuilder()
            .WithUrl(options.BuildHubUri(HubRoutes.Chat))
            .WithAutomaticReconnect()
            .Build();

        _counterConnection = new HubConnectionBuilder()
            .WithUrl(options.BuildHubUri(HubRoutes.Counter))
            .WithAutomaticReconnect()
            .Build();

        // Register hub callbacks once at construction so reconnects never stack duplicate handlers.
        _chatConnection.On<IReadOnlyList<ChatMessage>>(
            nameof(IChatClient.ReceiveHistory),
            history => HistoryReceived?.Invoke(history));
        _chatConnection.On<ChatMessage>(
            nameof(IChatClient.ReceiveMessage),
            message => MessageReceived?.Invoke(message));
        _counterConnection.On<CounterSnapshot>(
            nameof(ICounterClient.CounterUpdated),
            snapshot => CounterUpdated?.Invoke(snapshot));

        _chatConnection.Reconnecting += OnReconnecting;
        _chatConnection.Reconnected += OnReconnected;
        _chatConnection.Closed += OnChatClosed;
        _counterConnection.Closed += OnCounterClosed;
    }

    public bool IsChatConnected => _chatConnection.State == HubConnectionState.Connected;
    public bool IsCounterConnected => _counterConnection.State == HubConnectionState.Connected;

    public event Action<IReadOnlyList<ChatMessage>>? HistoryReceived;
    public event Action<ChatMessage>? MessageReceived;
    public event Action<CounterSnapshot>? CounterUpdated;
    public event Action<string>? ConnectionStatusChanged;

    public Task ConnectChatAsync(CancellationToken cancellationToken = default) =>
        _chatConnection.State == HubConnectionState.Disconnected
            ? _chatConnection.StartAsync(cancellationToken)
            : Task.CompletedTask;

    public Task SendMessageAsync(string text, CancellationToken cancellationToken = default)
    {
        string trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Task.CompletedTask;
        }

        return _chatConnection.InvokeAsync(
            nameof(IChatHub.SendMessage),
            _options.ClientName,
            trimmed,
            cancellationToken);
    }

    public Task ConnectCounterAsync(CancellationToken cancellationToken = default) =>
        _counterConnection.State == HubConnectionState.Disconnected
            ? _counterConnection.StartAsync(cancellationToken)
            : Task.CompletedTask;

    public Task IncrementCounterAsync(int delta, CancellationToken cancellationToken = default) =>
        _counterConnection.InvokeAsync(
            nameof(ICounterHub.AddToTotal),
            _options.ClientName,
            delta,
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _chatConnection.Reconnecting -= OnReconnecting;
        _chatConnection.Reconnected -= OnReconnected;
        _chatConnection.Closed -= OnChatClosed;
        _counterConnection.Closed -= OnCounterClosed;

        try
        {
            await _chatConnection.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            await _counterConnection.DisposeAsync().ConfigureAwait(false);
        }
    }

    private Task OnReconnecting(Exception? ex)
    {
        ConnectionStatusChanged?.Invoke(
            ex is null ? "Attempting to reconnect..." : $"Attempting to reconnect: {ex.Message}");
        return Task.CompletedTask;
    }

    private Task OnReconnected(string? connectionId)
    {
        ConnectionStatusChanged?.Invoke("Reconnected to the server.");
        return Task.CompletedTask;
    }

    private Task OnChatClosed(Exception? ex)
    {
        ConnectionStatusChanged?.Invoke(
            ex is null ? "Chat connection closed." : $"Chat connection closed: {ex.Message}");
        return Task.CompletedTask;
    }

    private Task OnCounterClosed(Exception? ex)
    {
        ConnectionStatusChanged?.Invoke(
            ex is null ? "Counter connection closed." : $"Counter connection closed: {ex.Message}");
        return Task.CompletedTask;
    }
}
