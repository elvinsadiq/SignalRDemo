namespace SignalRApp.Contracts;

public sealed record CounterSnapshot(long Total, string UpdatedBy, int Delta);
