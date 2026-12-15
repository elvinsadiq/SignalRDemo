using System.Windows;
using SignalRApp.Contracts;
using WPFClient.Configuration;
using WPFClient.Services;

namespace WPFClient;

public partial class MainWindow : Window
{
    private readonly ISignalRClientSession _session;
    private readonly CancellationTokenSource _shutdownCts = new();

    public MainWindow()
        : this(new SignalRClientSession(ClientOptions.FromEnvironment()))
    {
    }

    public MainWindow(ISignalRClientSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        InitializeComponent();
        SubscribeSessionEvents();
    }

    protected override async void OnClosed(EventArgs e)
    {
        UnsubscribeSessionEvents();
        _shutdownCts.Cancel();
        base.OnClosed(e);

        try
        {
            await _session.DisposeAsync();
        }
        catch (Exception)
        {
            // Suppress transport teardown errors while window is closing.
        }
        finally
        {
            _shutdownCts.Dispose();
        }
    }

    private void SubscribeSessionEvents()
    {
        _session.HistoryReceived += OnHistoryReceived;
        _session.MessageReceived += OnMessageReceived;
        _session.PresenceUpdated += OnPresenceUpdated;
        _session.CounterUpdated += OnCounterUpdated;
        _session.ConnectionStatusChanged += OnConnectionStatusChanged;
    }

    private void UnsubscribeSessionEvents()
    {
        _session.HistoryReceived -= OnHistoryReceived;
        _session.MessageReceived -= OnMessageReceived;
        _session.PresenceUpdated -= OnPresenceUpdated;
        _session.CounterUpdated -= OnCounterUpdated;
        _session.ConnectionStatusChanged -= OnConnectionStatusChanged;
    }

    private void OnHistoryReceived(IReadOnlyList<ChatMessage> history) =>
        RunOnUiThread(() =>
        {
            messages.Items.Clear();
            foreach (ChatMessage item in history)
            {
                messages.Items.Add(FormatMessage(item));
            }
        });

    private void OnMessageReceived(ChatMessage message) =>
        RunOnUiThread(() => messages.Items.Add(FormatMessage(message)));

    private void OnPresenceUpdated(RoomPresence presence) =>
        RunOnUiThread(() =>
            presenceStatus.Text = $"Room: {presence.Room} ({presence.ConnectedCount} online)");

    private void OnCounterUpdated(CounterSnapshot snapshot) =>
        RunOnUiThread(() =>
        {
            counterStatus.Text = snapshot.Delta == 0
                ? $"Counter: {snapshot.Total}"
                : $"Counter: {snapshot.Total} ({snapshot.Delta:+#;-#;0} by {snapshot.UpdatedBy})";
        });

    private void OnConnectionStatusChanged(string status) =>
        RunOnUiThread(() =>
        {
            messages.Items.Add(status);
            SyncButtonStates();
        });

    private void RunOnUiThread(Action update)
    {
        // Async dispatch prevents blocking SignalR transport threads on window shutdown.
        Dispatcher.InvokeAsync(() =>
        {
            if (!_shutdownCts.IsCancellationRequested)
            {
                update();
            }
        });
    }

    private void SyncButtonStates()
    {
        openConnection.IsEnabled = !_session.IsChatConnected;
        joinRoom.IsEnabled = _session.IsChatConnected;
        sendMessage.IsEnabled = _session.IsChatConnected;
        openCounter.IsEnabled = !_session.IsCounterConnected;
        incrementCounter.IsEnabled = _session.IsCounterConnected;
    }

    private static string FormatMessage(ChatMessage message) =>
        $"[{message.SentAtUtc.ToLocalTime():HH:mm:ss}] {message.User}: {message.Text}";

    private async void openConnection_Click(object sender, RoutedEventArgs e)
    {
        openConnection.IsEnabled = false;
        try
        {
            await _session.ConnectChatAsync(_shutdownCts.Token);
            messages.Items.Add("Chat connection started.");
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            messages.Items.Add(ex.Message);
        }
        finally
        {
            SyncButtonStates();
        }
    }

    private async void joinRoom_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(roomInput.Text))
        {
            return;
        }

        try
        {
            await _session.JoinRoomAsync(roomInput.Text, _shutdownCts.Token);
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            messages.Items.Add(ex.Message);
        }
    }

    private async void sendMessage_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(messageInput.Text))
        {
            return;
        }

        try
        {
            await _session.SendMessageAsync(messageInput.Text, _shutdownCts.Token);
            messageInput.Clear();
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            messages.Items.Add(ex.Message);
        }
    }

    private async void openCounter_Click(object sender, RoutedEventArgs e)
    {
        openCounter.IsEnabled = false;
        try
        {
            await _session.ConnectCounterAsync(_shutdownCts.Token);
            messages.Items.Add("Counter connection started.");
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            messages.Items.Add(ex.Message);
        }
        finally
        {
            SyncButtonStates();
        }
    }

    private async void incrementCounter_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _session.IncrementCounterAsync(3, _shutdownCts.Token);
        }
        catch (OperationCanceledException) when (_shutdownCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            messages.Items.Add(ex.Message);
        }
    }
}