using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.Extensions.Options;
using SignalRApp.Contracts;
using Xunit;

namespace SignalRApp.IntegrationTests;

public sealed class BoundedMessageHistoryStoreTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void Constructor_ThrowsWhenCapacityIsZeroOrNegative(int invalidCapacity)
    {
        IOptions<RealtimeOptions> options = Options.Create(new RealtimeOptions
        {
            HistoryCapacity = invalidCapacity
        });

        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedMessageHistoryStore(options));
    }

    [Fact]
    public void Append_EvictsOldestEntriesAcrossMultipleRingWraparounds()
    {
        var store = new BoundedMessageHistoryStore(Options.Create(new RealtimeOptions
        {
            HistoryCapacity = 4
        }));

        for (int i = 1; i <= 11; i++)
        {
            store.Append(new ChatMessage("tester", $"entry-{i}", DateTimeOffset.UtcNow));
        }

        IReadOnlyList<ChatMessage> snapshot = store.GetRecent();
        Assert.Equal(["entry-8", "entry-9", "entry-10", "entry-11"], snapshot.Select(m => m.Text).ToArray());
    }

    [Fact]
    public async Task AppendAndGetRecent_RemainConsistentUnderConcurrentAccess()
    {
        const int capacity = 16;
        var store = new BoundedMessageHistoryStore(Options.Create(new RealtimeOptions
        {
            HistoryCapacity = capacity
        }));

        Task[] writers = Enumerable.Range(0, 4)
            .Select(worker => Task.Run(() =>
            {
                for (int i = 0; i < 200; i++)
                {
                    store.Append(new ChatMessage($"w-{worker}", $"m-{i}", DateTimeOffset.UtcNow));
                }
            }))
            .ToArray();

        Task[] readers = Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() =>
            {
                for (int i = 0; i < 200; i++)
                {
                    IReadOnlyList<ChatMessage> recent = store.GetRecent();
                    Assert.InRange(recent.Count, 0, capacity);
                    Assert.All(recent, item => Assert.NotNull(item));
                }
            }))
            .ToArray();

        await Task.WhenAll([.. writers, .. readers]);
        Assert.Equal(capacity, store.GetRecent().Count);
    }
}
