using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.Extensions.Options;
using SignalRApp.IntegrationTests.Infrastructure;
using Xunit;

namespace SignalRApp.IntegrationTests;

public sealed class SlidingWindowHubRateLimiterTests
{
    private static SlidingWindowHubRateLimiter Create(int max, int windowSeconds, TimeProvider clock) =>
        new(Options.Create(new RealtimeOptions
        {
            RateLimitMaxInvocations = max,
            RateLimitWindowSeconds = windowSeconds
        }), clock);

    [Theory]
    [InlineData(0, 10)]
    [InlineData(5, 0)]
    [InlineData(-1, -1)]
    public void Constructor_RejectsNonPositiveLimits(int max, int windowSeconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(max, windowSeconds, TimeProvider.System));
    }

    [Fact]
    public void TryAcquire_RejectsOnceWindowIsFull_AndRecoversExactlyAtWindowBoundary()
    {
        var clock = new ManualTimeProvider();
        SlidingWindowHubRateLimiter limiter = Create(3, 10, clock);

        Assert.True(limiter.TryAcquire("c1"));
        Assert.True(limiter.TryAcquire("c1"));
        Assert.True(limiter.TryAcquire("c1"));
        Assert.False(limiter.TryAcquire("c1"));

        clock.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromTicks(1));
        Assert.False(limiter.TryAcquire("c1"));

        clock.Advance(TimeSpan.FromTicks(1));
        Assert.True(limiter.TryAcquire("c1"));
    }

    [Fact]
    public void TryAcquire_TracksConnectionsIndependently()
    {
        SlidingWindowHubRateLimiter limiter = Create(1, 60, new ManualTimeProvider());

        Assert.True(limiter.TryAcquire("a"));
        Assert.False(limiter.TryAcquire("a"));
        Assert.True(limiter.TryAcquire("b"));
    }

    [Fact]
    public void Release_ClearsConnectionBudget()
    {
        SlidingWindowHubRateLimiter limiter = Create(1, 60, new ManualTimeProvider());

        Assert.True(limiter.TryAcquire("a"));
        Assert.False(limiter.TryAcquire("a"));

        limiter.Release("a");
        Assert.True(limiter.TryAcquire("a"));
    }

    [Fact]
    public async Task TryAcquire_NeverAdmitsMoreThanLimitUnderContention()
    {
        const int limit = 25;
        SlidingWindowHubRateLimiter limiter = Create(limit, 60, new ManualTimeProvider());
        int admitted = 0;

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            for (int i = 0; i < 50; i++)
            {
                if (limiter.TryAcquire("shared"))
                {
                    Interlocked.Increment(ref admitted);
                }
            }
        })));

        Assert.Equal(limit, admitted);
    }
}
