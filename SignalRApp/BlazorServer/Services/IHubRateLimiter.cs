namespace BlazorServer.Services;

public interface IHubRateLimiter
{
    bool TryAcquire(string connectionId);
    void Release(string connectionId);
}
