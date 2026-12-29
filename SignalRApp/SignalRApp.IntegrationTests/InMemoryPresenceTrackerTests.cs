using BlazorServer.Services;
using SignalRApp.Contracts;
using Xunit;

namespace SignalRApp.IntegrationTests;

public sealed class InMemoryPresenceTrackerTests
{
    [Fact]
    public void JoinRoom_MovesConnectionAndReportsBothRoomCounts()
    {
        var tracker = new InMemoryPresenceTracker();
        tracker.JoinRoom("c1", "lobby");
        tracker.JoinRoom("c2", "lobby");

        PresenceTransition move = tracker.JoinRoom("c1", "dev");

        Assert.True(move.RoomChanged);
        Assert.Equal(new RoomPresence("lobby", 1), move.PreviousRoom);
        Assert.Equal(new RoomPresence("dev", 1), move.CurrentRoom);
        Assert.Equal("dev", tracker.GetRoom("c1"));
    }

    [Fact]
    public void JoinRoom_SameRoomIsNoOp_AndIgnoresCase()
    {
        var tracker = new InMemoryPresenceTracker();
        tracker.JoinRoom("c1", "dev");

        PresenceTransition again = tracker.JoinRoom("c1", "DEV");

        Assert.False(again.RoomChanged);
        Assert.Equal(1, again.CurrentRoom.ConnectedCount);
    }

    [Fact]
    public void RemoveConnection_IsIdempotent_AndDropsEmptyRooms()
    {
        var tracker = new InMemoryPresenceTracker();
        tracker.JoinRoom("c1", "dev");

        Assert.Equal(new RoomPresence("dev", 0), tracker.RemoveConnection("c1"));
        Assert.Null(tracker.RemoveConnection("c1"));
        Assert.Null(tracker.GetRoom("c1"));
        Assert.Equal(0, tracker.GetPresence("dev").ConnectedCount);
    }

    [Theory]
    [InlineData("", "lobby")]
    [InlineData("c1", " ")]
    public void JoinRoom_RejectsBlankArguments(string connectionId, string room)
    {
        var tracker = new InMemoryPresenceTracker();
        Assert.ThrowsAny<ArgumentException>(() => tracker.JoinRoom(connectionId, room));
    }

    [Fact]
    public async Task ConcurrentJoinsAndLeaves_LeaveNoResidualMembers()
    {
        var tracker = new InMemoryPresenceTracker();
        string[] rooms = ["a", "b", "c"];

        await Task.WhenAll(Enumerable.Range(0, 16).Select(worker => Task.Run(() =>
        {
            string id = $"conn-{worker}";
            for (int i = 0; i < 200; i++)
            {
                tracker.JoinRoom(id, rooms[i % rooms.Length]);
            }

            tracker.RemoveConnection(id);
        })));

        Assert.All(rooms, room => Assert.Equal(0, tracker.GetPresence(room).ConnectedCount));
    }
}
