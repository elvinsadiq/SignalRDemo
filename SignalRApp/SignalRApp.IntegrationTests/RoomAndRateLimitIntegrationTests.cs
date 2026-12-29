using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using BlazorServer.Options;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using SignalRApp.Contracts;
using SignalRApp.IntegrationTests.Infrastructure;
using Xunit;

namespace SignalRApp.IntegrationTests;

public sealed class RoomAndRateLimitIntegrationTests
{
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    private static async Task<RoomPresence> WaitForPresenceAsync(
        ChannelReader<RoomPresence> reader,
        Func<RoomPresence, bool> predicate)
    {
        using var cts = new CancellationTokenSource(EventTimeout);
        while (true)
        {
            RoomPresence presence = await reader.ReadAsync(cts.Token);
            if (predicate(presence))
            {
                return presence;
            }
        }
    }

    [Fact]
    public async Task SendMessage_IsDeliveredOnlyToMembersOfTheSendersRoom()
    {
        await using var factory = new RealtimeWebAppFactory();
        await using HubConnection alice = factory.CreateHubConnection(HubRoutes.Chat);
        await using HubConnection bob = factory.CreateHubConnection(HubRoutes.Chat);

        var aliceMessages = Channel.CreateUnbounded<ChatMessage>();
        var bobMessages = Channel.CreateUnbounded<ChatMessage>();
        var alicePresence = Channel.CreateUnbounded<RoomPresence>();
        alice.On<ChatMessage>(nameof(IChatClient.ReceiveMessage), m => aliceMessages.Writer.TryWrite(m));
        bob.On<ChatMessage>(nameof(IChatClient.ReceiveMessage), m => bobMessages.Writer.TryWrite(m));
        alice.On<RoomPresence>(nameof(IChatClient.PresenceUpdated), p => alicePresence.Writer.TryWrite(p));

        await alice.StartAsync();
        await bob.StartAsync();
        await alice.InvokeAsync(nameof(IChatHub.JoinRoom), "dev");
        await WaitForPresenceAsync(alicePresence.Reader, p => p.Room == "dev" && p.ConnectedCount == 1);

        await alice.InvokeAsync(nameof(IChatHub.SendMessage), "alice", "only for dev");

        ChatMessage delivered = await aliceMessages.Reader.ReadAsync().AsTask().WaitAsync(EventTimeout);
        Assert.Equal("dev", delivered.Room);
        Assert.False(await WaitToReadAsync(bobMessages.Reader, TimeSpan.FromMilliseconds(400)));
    }

    [Fact]
    public async Task JoinRoom_ReplaysOnlyThatRoomsHistory()
    {
        await using var factory = new RealtimeWebAppFactory();
        await using HubConnection writer = factory.CreateHubConnection(HubRoutes.Chat);
        await writer.StartAsync();
        await writer.InvokeAsync(nameof(IChatHub.SendMessage), "w", "lobby-msg");
        await writer.InvokeAsync(nameof(IChatHub.JoinRoom), "dev");
        await writer.InvokeAsync(nameof(IChatHub.SendMessage), "w", "dev-msg");

        await using HubConnection reader = factory.CreateHubConnection(HubRoutes.Chat);
        var histories = Channel.CreateUnbounded<IReadOnlyList<ChatMessage>>();
        reader.On<IReadOnlyList<ChatMessage>>(nameof(IChatClient.ReceiveHistory), h => histories.Writer.TryWrite(h));
        await reader.StartAsync();
        await histories.Reader.ReadAsync().AsTask().WaitAsync(EventTimeout);

        await reader.InvokeAsync(nameof(IChatHub.JoinRoom), "dev");
        IReadOnlyList<ChatMessage> devHistory = await histories.Reader.ReadAsync().AsTask().WaitAsync(EventTimeout);

        Assert.Equal(["dev-msg"], devHistory.Select(m => m.Text).ToArray());
    }

    [Fact]
    public async Task Disconnect_BroadcastsReducedPresenceToRemainingMembers()
    {
        await using var factory = new RealtimeWebAppFactory();
        await using HubConnection stayer = factory.CreateHubConnection(HubRoutes.Chat);
        HubConnection leaver = factory.CreateHubConnection(HubRoutes.Chat);
        var presence = Channel.CreateUnbounded<RoomPresence>();
        stayer.On<RoomPresence>(nameof(IChatClient.PresenceUpdated), p => presence.Writer.TryWrite(p));

        await stayer.StartAsync();
        await leaver.StartAsync();
        await WaitForPresenceAsync(presence.Reader, p => p.ConnectedCount == 2);

        await leaver.DisposeAsync();

        RoomPresence after = await WaitForPresenceAsync(presence.Reader, p => p.ConnectedCount == 1);
        Assert.Equal(RoomNames.Lobby, after.Room);
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("semi;colon")]
    [InlineData("room-name-that-is-longer-than-the-limit")]
    public async Task JoinRoom_RejectsInvalidRoomNames(string room)
    {
        await using var factory = new RealtimeWebAppFactory();
        await using HubConnection client = factory.CreateHubConnection(HubRoutes.Chat);
        await client.StartAsync();

        await Assert.ThrowsAsync<HubException>(() => client.InvokeAsync(nameof(IChatHub.JoinRoom), room));
    }

    [Fact]
    public async Task Hub_RejectsInvocationsBeyondRateLimit_AndOtherConnectionsStayUnaffected()
    {
        await using var factory = new RealtimeWebAppFactory(new RealtimeOptions
        {
            RateLimitMaxInvocations = 3,
            RateLimitWindowSeconds = 60
        });
        await using HubConnection flooder = factory.CreateHubConnection(HubRoutes.Counter);
        await using HubConnection bystander = factory.CreateHubConnection(HubRoutes.Counter);
        await flooder.StartAsync();
        await bystander.StartAsync();

        for (int i = 0; i < 3; i++)
        {
            await flooder.InvokeAsync(nameof(ICounterHub.AddToTotal), "flood", 1);
        }

        HubException rejected = await Assert.ThrowsAsync<HubException>(() =>
            flooder.InvokeAsync(nameof(ICounterHub.AddToTotal), "flood", 1));
        Assert.Contains("Rate limit", rejected.Message);

        await bystander.InvokeAsync(nameof(ICounterHub.AddToTotal), "calm", 1);
    }

    [Fact]
    public async Task Healthz_ReturnsHealthyJson()
    {
        await using var factory = new RealtimeWebAppFactory();
        using HttpClient http = factory.CreateClient();

        using HttpResponseMessage response = await http.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
    }

    private static async Task<bool> WaitToReadAsync(ChannelReader<ChatMessage> reader, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            return await reader.WaitToReadAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
