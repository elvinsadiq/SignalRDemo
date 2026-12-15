using System.Threading.Channels;
using BlazorServer.Options;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using SignalRApp.Contracts;
using SignalRApp.IntegrationTests.Infrastructure;
using Xunit;

namespace SignalRApp.IntegrationTests;

public sealed class ChatHubIntegrationTests
{
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task SendMessage_TrimsPayloadAndBroadcastsToAllConnectedClients()
    {
        await using var factory = new RealtimeWebAppFactory();
        await using HubConnection sender = factory.CreateHubConnection(HubRoutes.Chat);
        await using HubConnection listener = factory.CreateHubConnection(HubRoutes.Chat);

        var senderInbox = Channel.CreateUnbounded<ChatMessage>();
        var listenerInbox = Channel.CreateUnbounded<ChatMessage>();

        sender.On<ChatMessage>(nameof(IChatClient.ReceiveMessage), msg => senderInbox.Writer.TryWrite(msg));
        listener.On<ChatMessage>(nameof(IChatClient.ReceiveMessage), msg => listenerInbox.Writer.TryWrite(msg));

        await sender.StartAsync();
        await listener.StartAsync();

        DateTimeOffset beforeSend = DateTimeOffset.UtcNow.AddSeconds(-1);
        await sender.InvokeAsync(nameof(IChatHub.SendMessage), "  alice  ", "  hello from integration test  ");

        ChatMessage receivedBySender = await senderInbox.Reader.ReadAsync().AsTask().WaitAsync(EventTimeout);
        ChatMessage receivedByListener = await listenerInbox.Reader.ReadAsync().AsTask().WaitAsync(EventTimeout);

        Assert.Equal("alice", receivedBySender.User);
        Assert.Equal("hello from integration test", receivedBySender.Text);
        Assert.True(receivedBySender.SentAtUtc >= beforeSend);
        Assert.Equal(receivedBySender, receivedByListener);
    }

    [Fact]
    public async Task OnConnected_ReplaysBoundedRecentHistoryInChronologicalOrder()
    {
        await using var factory = new RealtimeWebAppFactory(new RealtimeOptions { HistoryCapacity = 3 });
        await using HubConnection publisher = factory.CreateHubConnection(HubRoutes.Chat);
        await publisher.StartAsync();

        for (int i = 1; i <= 5; i++)
        {
            await publisher.InvokeAsync(nameof(IChatHub.SendMessage), "alice", $"msg-{i}");
        }

        await using HubConnection lateJoiner = factory.CreateHubConnection(HubRoutes.Chat);
        var historyTcs = new TaskCompletionSource<IReadOnlyList<ChatMessage>>(TaskCreationOptions.RunContinuationsAsynchronously);
        lateJoiner.On<IReadOnlyList<ChatMessage>>(
            nameof(IChatClient.ReceiveHistory),
            history => historyTcs.TrySetResult(history));

        await lateJoiner.StartAsync();

        IReadOnlyList<ChatMessage> replayed = await historyTcs.Task.WaitAsync(EventTimeout);
        Assert.Equal(["msg-3", "msg-4", "msg-5"], replayed.Select(m => m.Text).ToArray());
    }

    [Theory]
    [InlineData("", "valid message")]
    [InlineData("   ", "valid message")]
    [InlineData("alice", "")]
    [InlineData("alice", "    ")]
    [InlineData("username-exceeding-limit", "valid message")]
    [InlineData("alice", "message-body-that-exceeds-configured-thirty-char-cap")]
    public async Task SendMessage_RejectsBlankOrOversizedInputs(string user, string text)
    {
        await using var factory = new RealtimeWebAppFactory(new RealtimeOptions
        {
            MaxUserLength = 12,
            MaxMessageLength = 30
        });

        await using HubConnection client = factory.CreateHubConnection(HubRoutes.Chat);
        await client.StartAsync();

        await Assert.ThrowsAsync<HubException>(() =>
            client.InvokeAsync(nameof(IChatHub.SendMessage), user, text));
    }
}
