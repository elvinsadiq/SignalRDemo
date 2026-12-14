using SignalRApp.Contracts;

namespace BlazorServer.Services;

public interface ICounterStateStore
{
    CounterSnapshot GetCurrent();
    CounterSnapshot Add(string updatedBy, int delta);
}
