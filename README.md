# SignalRDemo

Real-time chat and shared counter synchronization built with ASP.NET Core SignalR on .NET 10. A single Blazor Server host exposes strongly typed chat and counter hubs consumed concurrently by a Blazor web UI and a WPF desktop client through shared contracts.

## Problem Statement

Multi-client SignalR samples often drift into untyped method-name strings, unmanaged client subscriptions across reconnects, and unbounded in-memory lists. This repository structures a real-time host and desktop client around shared typed hub contracts, bounded thread-safe state stores, explicit input validation, and end-to-end integration tests.

## Architecture

```
+-------------------+                    +-------------------+
|  Blazor Web UI    |                    |    WPF Client     |
|  (Index, Counter) |                    | (ClientSession)   |
+---------+---------+                    +---------+---------+
          |                                        |
          +------------+--------------+------------+
                       |              |
                       v              v
              +--------+---+    +-----+--------+
              |  ChatHub   |    |  CounterHub  |   SignalRApp.Contracts
              | (/chathub) |    |(/counterhub) |   (IChatHub, IChatClient,
              +-----+------+    +------+-------+    ICounterHub, ICounterClient)
                    |                  |
                    v                  v
     +--------------+-------+   +------+--------------------+
     | IMessageHistoryStore |   | ICounterStateStore        |
     | (Fixed Ring Buffer)  |   | (Lock-free CAS Snapshot)  |
     +----------------------+   +---------------------------+
```

### Solution Layout

- `SignalRApp/SignalRApp.Contracts`: Shared DTOs (`ChatMessage`, `CounterSnapshot`, `RoomPresence`), hub route constants (`HubRoutes`), and typed hub/client interfaces (`IChatHub`, `IChatClient`, `ICounterHub`, `ICounterClient`).
- `SignalRApp/BlazorServer`: ASP.NET Core host serving the Blazor Server UI, `/chathub`, `/counterhub`, `/healthz`, options binding (`RealtimeOptions`), lock-free counter state (`InMemoryCounterStateStore`), per-room ring-buffer chat history (`BoundedMessageHistoryStore`), connection presence (`InMemoryPresenceTracker`), and a per-connection sliding window rate limiter applied as a hub filter (`SlidingWindowRateLimitFilter`).
- `SignalRApp/WPFClient`: Windows desktop client encapsulating connection lifecycle, automatic reconnects, and event dispatch inside `ISignalRClientSession` / `SignalRClientSession`, configured via environment variables (`ClientOptions`).
- `SignalRApp/SignalRApp.IntegrationTests`: `WebApplicationFactory`-backed integration tests and unit tests using real SignalR hub connections.

## Design Trade-offs and Non-Goals

- **In-memory state over external dependencies**: `InMemoryCounterStateStore` uses lock-free CAS (`Interlocked.CompareExchange`) over an immutable `CounterSnapshot` record, and `BoundedMessageHistoryStore` uses a `System.Threading.Lock`-guarded circular buffer to avoid per-message queue node allocations. This keeps latency low on a single node, with the trade-off that state resets on process restart and horizontal scaling requires a SignalR backplane (such as Redis) plus durable storage.
- **Bounded replay history**: Replaying `Realtime:HistoryCapacity` recent messages (default `50`) on client connect avoids unbounded memory growth and oversized initial payloads under burst traffic.
- **Fail-fast validation**: Hubs normalize whitespace and throw `HubException` for blank/oversized usernames, empty/oversized messages, invalid room names, or zero/out-of-bounds counter deltas rather than silently truncating or ignoring invalid calls.
- **Rooms over SignalR groups**: Every connection starts in `lobby` and can switch rooms with `JoinRoom`. History is kept per room and the number of rooms is capped (`Realtime:MaxRooms`), evicting the least recently used room but keeping `lobby`. Presence counts are tracked in-process, so they are accurate for a single node only.
- **Per-connection rate limiting**: A sliding window limiter (`Realtime:RateLimitMaxInvocations` per `Realtime:RateLimitWindowSeconds`) is registered as a hub filter on the chat and counter hubs only, so Blazor circuit traffic is never throttled. Buckets are released on disconnect.
- **Non-goals**: User authentication/authorization, durable message persistence, and multi-node state replication.

## Configuration

Server limits are bound from the `Realtime` section in `SignalRApp/BlazorServer/appsettings.json` (and environment overrides), and desktop client settings are read from process environment variables. See `.env.example` for defaults.

| Variable | Component | Default | Description |
| --- | --- | --- | --- |
| `Realtime__HistoryCapacity` | BlazorServer | `50` | Maximum chat messages retained in the ring buffer |
| `Realtime__MaxUserLength` | BlazorServer | `32` | Maximum normalized username length accepted by hubs |
| `Realtime__MaxMessageLength` | BlazorServer | `500` | Maximum normalized chat message length accepted by `ChatHub` |
| `Realtime__MaxCounterDelta` | BlazorServer | `1000` | Maximum absolute delta accepted per `CounterHub.AddToTotal` call |
| `Realtime__MaxRoomNameLength` | BlazorServer | `32` | Maximum room name length (letters, digits, `-`, `_`) |
| `Realtime__MaxRooms` | BlazorServer | `100` | Rooms with retained history before least recently used eviction |
| `Realtime__RateLimitMaxInvocations` | BlazorServer | `60` | Hub invocations allowed per connection per window |
| `Realtime__RateLimitWindowSeconds` | BlazorServer | `10` | Sliding window length for rate limiting |
| `Realtime__ShutdownTimeoutSeconds` | BlazorServer | `15` | Graceful shutdown timeout for the host |
| `SIGNALR_SERVER_URL` | WPFClient | `https://localhost:7239` | Base URL of the `BlazorServer` host |
| `SIGNALR_CLIENT_NAME` | WPFClient | `WPF Client` | Sender name sent with messages and counter updates |

## Quickstart

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows OS to run `WPFClient` interactively (the full solution builds on Linux and macOS via `EnableWindowsTargeting`)
- Docker (optional, for containerized server execution)

### Build, Test, and Run Locally

```bash
make restore
make build
make test
make run
```

Once `BlazorServer` is listening (default `https://localhost:7239` and `http://localhost:5216` via `launchSettings.json`), launch the WPF desktop client on Windows:

```powershell
$env:SIGNALR_SERVER_URL = "https://localhost:7239"
$env:SIGNALR_CLIENT_NAME = "Desktop User"
dotnet run --project SignalRApp/WPFClient/WPFClient.csproj
```

### Run Server with Docker

```bash
make docker-build
make docker-run
```

The container serves `BlazorServer` on port `8080` (`http://localhost:8080`).

## Testing

Run the test suite in `Release` configuration:

```bash
dotnet test SignalRApp/SignalRApp.IntegrationTests/SignalRApp.IntegrationTests.csproj -c Release
```

The suite covers:
- Chat broadcast payload trimming, server timestamping, and delivery across connected clients.
- Bounded chronological history replay for late-joining chat clients.
- Ring-buffer wraparound eviction and concurrent reader/writer consistency.
- Late-joiner counter snapshot sync and multi-connection atomic summation under concurrency.
- `HubException` rejection for blank, zero, or out-of-bounds inputs and invalid room names.
- Room isolation of broadcasts and history replay, and presence updates after disconnects.
- Presence tracker transitions and cleanup under concurrent joins and leaves.
- Rate limiter window boundary, per-connection isolation, and contention behaviour using a manual clock, plus end-to-end rejection over a real hub connection.
- `GET /healthz` returning `{"status":"Healthy"}`.

## License

Licensed under the [MIT License](LICENSE).
