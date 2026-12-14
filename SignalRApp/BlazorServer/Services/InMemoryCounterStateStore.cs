using SignalRApp.Contracts;

namespace BlazorServer.Services;

public sealed class InMemoryCounterStateStore : ICounterStateStore
{
    private CounterSnapshot _current = new(0, "System", 0);

    public CounterSnapshot GetCurrent() => Volatile.Read(ref _current);

    public CounterSnapshot Add(string updatedBy, int delta)
    {
        // CAS over an immutable record updates total and attribution atomically without torn reads.
        while (true)
        {
            CounterSnapshot initial = Volatile.Read(ref _current);
            var next = new CounterSnapshot(checked(initial.Total + delta), updatedBy, delta);
            if (ReferenceEquals(Interlocked.CompareExchange(ref _current, next, initial), initial))
            {
                return next;
            }
        }
    }
}
