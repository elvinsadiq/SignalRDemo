namespace BlazorServer.Options;

public sealed class RealtimeOptions
{
    public const string SectionName = "Realtime";

    public int HistoryCapacity { get; init; } = 50;
    public int MaxUserLength { get; init; } = 32;
    public int MaxMessageLength { get; init; } = 500;
    public int MaxCounterDelta { get; init; } = 1_000;
    public int MaxRoomNameLength { get; init; } = 32;
    public int MaxRooms { get; init; } = 100;
    public int RateLimitMaxInvocations { get; init; } = 60;
    public int RateLimitWindowSeconds { get; init; } = 10;
    public int ShutdownTimeoutSeconds { get; init; } = 15;
}
