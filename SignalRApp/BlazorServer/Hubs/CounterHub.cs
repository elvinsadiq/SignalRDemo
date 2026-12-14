using Microsoft.AspNetCore.SignalR;
using SignalRApp.Contracts;

namespace BlazorServer.Hubs;

public sealed class CounterHub : Hub<ICounterClient>, ICounterHub
{
    public Task AddToTotal(string user, int delta)
    {
        var snapshot = new CounterSnapshot(delta, user, delta);
        return Clients.All.CounterUpdated(snapshot);
    }
}
