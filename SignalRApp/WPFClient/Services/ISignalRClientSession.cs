using SignalRApp.Contracts;

namespace WPFClient.Services;

public interface ISignalRClientSession : IAsyncDisposable
{
    bool IsChatConnected { get; }
    bool IsCounterConnected { get; }

    event Action<IReadOnlyList<ChatMessage>>? HistoryReceived;
    event Action<ChatMessage>? MessageReceived;
    event Action<CounterSnapshot>? CounterUpdated;
    event Action<string>? ConnectionStatusChanged;

    Task ConnectChatAsync(CancellationToken cancellationToken = default);
    Task SendMessageAsync(string text, CancellationToken cancellationToken = default);
    Task ConnectCounterAsync(CancellationToken cancellationToken = default);
    Task IncrementCounterAsync(int delta, CancellationToken cancellationToken = default);
}
