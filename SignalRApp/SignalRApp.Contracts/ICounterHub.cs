namespace SignalRApp.Contracts;

public interface ICounterHub
{
    Task AddToTotal(string user, int delta);
}
