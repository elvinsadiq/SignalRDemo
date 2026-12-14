namespace SignalRApp.Contracts;

public interface ICounterClient
{
    Task CounterUpdated(CounterSnapshot snapshot);
}
