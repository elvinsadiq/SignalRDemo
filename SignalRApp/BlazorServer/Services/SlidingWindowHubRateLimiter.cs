using System.Collections.Concurrent;
using BlazorServer.Options;
using Microsoft.Extensions.Options;

namespace BlazorServer.Services;

public sealed class SlidingWindowHubRateLimiter : IHubRateLimiter
{
    private readonly int _maxInvocations;
    private readonly TimeSpan _window;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, ConnectionWindow> _windows = new(StringComparer.Ordinal);

    public SlidingWindowHubRateLimiter(IOptions<RealtimeOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        int maxInvocations = options.Value.RateLimitMaxInvocations;
        int windowSeconds = options.Value.RateLimitWindowSeconds;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxInvocations);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSeconds);

        _maxInvocations = maxInvocations;
        _window = TimeSpan.FromSeconds(windowSeconds);
        _timeProvider = timeProvider;
    }

    public bool TryAcquire(string connectionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);

        ConnectionWindow bucket = _windows.GetOrAdd(
            connectionId,
            static (_, capacity) => new ConnectionWindow(capacity),
            _maxInvocations);

        return bucket.TryAcquire(_timeProvider, _window);
    }

    public void Release(string connectionId)
    {
        if (!string.IsNullOrWhiteSpace(connectionId))
        {
            _windows.TryRemove(connectionId, out _);
        }
    }

    private sealed class ConnectionWindow(int capacity)
    {
        private readonly long[] _timestamps = new long[capacity];
        private readonly Lock _sync = new();
        private int _head;
        private int _count;

        public bool TryAcquire(TimeProvider clock, TimeSpan window)
        {
            lock (_sync)
            {
                // Acquire timestamp inside the lock so queued threads preserve monotonic ordering.
                long now = clock.GetTimestamp();

                while (_count > 0 && clock.GetElapsedTime(_timestamps[_head], now) >= window)
                {
                    _head = (_head + 1) % _timestamps.Length;
                    _count--;
                }

                if (_count >= _timestamps.Length)
                {
                    return false;
                }

                int tail = (_head + _count) % _timestamps.Length;
                _timestamps[tail] = now;
                _count++;
                return true;
            }
        }
    }
}
