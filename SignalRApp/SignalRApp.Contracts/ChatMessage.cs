namespace SignalRApp.Contracts;

public sealed record ChatMessage(
    string User,
    string Text,
    DateTimeOffset SentAtUtc,
    string Room = RoomNames.Lobby);
