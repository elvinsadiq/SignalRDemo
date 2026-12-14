using BlazorServer.Options;
using BlazorServer.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SignalRApp.Contracts;

namespace BlazorServer.Hubs;

public sealed class CounterHub : Hub<ICounterClient>, ICounterHub
{
    private readonly ICounterStateStore _counterStore;
    private readonly RealtimeOptions _options;

    public CounterHub(ICounterStateStore counterStore, IOptions<RealtimeOptions> options)
    {
        _counterStore = counterStore;
        _options = options.Value;
    }

    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.CounterUpdated(_counterStore.GetCurrent());
        await base.OnConnectedAsync();
    }

    public Task AddToTotal(string user, int delta)
    {
        string normalizedUser = user?.Trim() ?? string.Empty;

        if (normalizedUser.Length == 0 || normalizedUser.Length > _options.MaxUserLength)
        {
            throw new HubException($"User name must be between 1 and {_options.MaxUserLength} characters.");
        }

        if (delta == 0 || Math.Abs((long)delta) > _options.MaxCounterDelta)
        {
            throw new HubException($"Delta must be non-zero and within +/-{_options.MaxCounterDelta}.");
        }

        CounterSnapshot snapshot = _counterStore.Add(normalizedUser, delta);
        return Clients.All.CounterUpdated(snapshot);
    }
}
