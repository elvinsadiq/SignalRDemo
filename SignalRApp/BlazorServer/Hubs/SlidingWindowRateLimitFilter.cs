using BlazorServer.Services;
using Microsoft.AspNetCore.SignalR;

namespace BlazorServer.Hubs;

public sealed class SlidingWindowRateLimitFilter : IHubFilter
{
    private readonly IHubRateLimiter _rateLimiter;
    private readonly ILogger<SlidingWindowRateLimitFilter> _logger;

    public SlidingWindowRateLimitFilter(
        IHubRateLimiter rateLimiter,
        ILogger<SlidingWindowRateLimitFilter> logger)
    {
        _rateLimiter = rateLimiter;
        _logger = logger;
    }

    public ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        string connectionId = invocationContext.Context.ConnectionId;
        if (!_rateLimiter.TryAcquire(connectionId))
        {
            _logger.LogWarning(
                "Rate limit exceeded for connection {ConnectionId} on {Hub}.{Method}",
                connectionId,
                invocationContext.Hub.GetType().Name,
                invocationContext.HubMethodName);

            throw new HubException("Rate limit exceeded. Slow down and try again.");
        }

        return next(invocationContext);
    }

    public async Task OnDisconnectedAsync(
        HubLifetimeContext context,
        Exception? exception,
        Func<HubLifetimeContext, Exception?, Task> next)
    {
        try
        {
            await next(context, exception);
        }
        finally
        {
            _rateLimiter.Release(context.Context.ConnectionId);
        }
    }
}
