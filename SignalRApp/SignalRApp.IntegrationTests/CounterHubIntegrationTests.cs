using System.Threading.Channels;
using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using SignalRApp.Contracts;
using SignalRApp.IntegrationTests.Infrastructure;
using Xunit;

namespace SignalRApp.IntegrationTests;

public sealed class CounterHubIntegrationTests
{
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task OnConnected_PushesCurrentSnapshotToLateJoiningClient()
    {
        await using var factory = new RealtimeWebAppFactory();
        await using HubConnection updater = factory.CreateHubConnection(HubRoutes.Counter);
        await updater.StartAsync();

        await updater.InvokeAsync(nameof(ICounterHub.AddToTotal), "worker-1", 10);
        await updater.InvokeAsync(nameof(ICounterHub.AddToTotal), "worker-2", -3);

        await using HubConnection lateJoiner = factory.CreateHubConnection(HubRoutes.Counter);
        var snapshotInbox = Channel.CreateUnbounded<CounterSnapshot>();
        lateJoiner.On<CounterSnapshot>(
            nameof(ICounterClient.CounterUpdated),
            snapshot => snapshotInbox.Writer.TryWrite(snapshot));

        await lateJoiner.StartAsync();

        CounterSnapshot initialSnapshot = await snapshotInbox.Reader.ReadAsync().AsTask().WaitAsync(EventTimeout);
        Assert.Equal(7, initialSnapshot.Total);
        Assert.Equal("worker-2", initialSnapshot.UpdatedBy);
        Assert.Equal(-3, initialSnapshot.Delta);
    }

    [Fact]
    public async Task AddToTotal_PreservesExactSumAcrossConcurrentConnections()
    {
        const int clientCount = 8;
        const int incrementsPerClient = 25;

        await using var factory = new RealtimeWebAppFactory();
        var clients = new List<HubConnection>(clientCount);

        try
        {
            for (int i = 0; i < clientCount; i++)
            {
                HubConnection connection = factory.CreateHubConnection(HubRoutes.Counter);
                await connection.StartAsync();
                clients.Add(connection);
            }

            Task[] workers = clients
                .Select((client, index) => Task.Run(async () =>
                {
                    string user = $"client-{index}";
                    for (int step = 0; step < incrementsPerClient; step++)
                    {
                        await client.InvokeAsync(nameof(ICounterHub.AddToTotal), user, 1);
                    }
                }))
                .ToArray();

            await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(15));

            var store = factory.Services.GetRequiredService<ICounterStateStore>();
            Assert.Equal(clientCount * incrementsPerClient, store.GetCurrent().Total);
        }
        finally
        {
            foreach (HubConnection client in clients)
            {
                await client.DisposeAsync();
            }
        }
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("   ", 1)]
    [InlineData("user-exceeding-limit", 1)]
    [InlineData("alice", 0)]
    [InlineData("alice", 101)]
    [InlineData("alice", -101)]
    public async Task AddToTotal_RejectsInvalidUserOrOutOfBoundsDelta(string user, int delta)
    {
        await using var factory = new RealtimeWebAppFactory(new RealtimeOptions
        {
            MaxUserLength = 12,
            MaxCounterDelta = 100
        });

        await using HubConnection client = factory.CreateHubConnection(HubRoutes.Counter);
        await client.StartAsync();

        await Assert.ThrowsAsync<HubException>(() =>
            client.InvokeAsync(nameof(ICounterHub.AddToTotal), user, delta));
    }
}
