# Backend push to Web and Unity

Default to implementing Backend only. Keep queries, history and business operations (including control) on REST. SignalR manages subscriptions and pushes display events; no periodic GET polling, direct MQTT subscriptions by the UI, or control methods on the Hub. Preserve already published contracts.

## One strongly typed Hub per major version

Use `Backend/Communication/SignalR/` for `RealtimeHub : Hub<IRealtimeClient>` and its pusher. Map `/hubs/v1/realtime` once for all clients. Use `System.Text.Json` via `AddSignalR().AddJsonProtocol(...)`; apply the same wire settings as REST and MQTT explicitly to `PayloadSerializerOptions`, not the Hub protocol framing. For example, use `Example.Contracts.WireJson.Configure` on each channel's options. Register authentication and authorization before exposing the Hub.

| Direction | Contract | Example |
|---|---|---|
| Client → Hub | `SubscribeDevices(SubscribeDevicesRequest)` or `UnsubscribeDevices(UnsubscribeDevicesRequest)`; one typed argument each | `{"deviceIds":["D03"]}` even for one device |
| Hub invocation result | `SignalRResult<T>` with `success`, `message`, `data`; no HTTP status wrapper | `{"success":true,"message":"Subscribed","data":null}` |
| Server → client | One `SignalRMessage<T>` argument with `timestamp` (UTC milliseconds) and `data` | `ShipLoaderStateChanged` below |

Use `List<string> DeviceIds` initialized to `[]`. Check the authenticated principal and each requested resource before joining any group; reject unauthorized requests without claiming success. Generate group names on the server, isolate sites and remove revoked memberships. Never accept arbitrary group names. Use [groups and users](https://learn.microsoft.com/aspnet/core/signalr/groups) according to the audience: device subscribers for state, authorized areas for alarms, permitted users for task or command progress. Broadcast only genuinely public notices within an authorized audience.

## Independent event contracts

Name `IRealtimeClient` methods in PascalCase after the business object and change. Define a distinct typed `*Event` under the owning module's `Event/` for each machine type. Example interface signatures (add XML comments in project code):

```csharp
public interface IRealtimeClient
{
    Task ScraperStateChanged(SignalRMessage<ScraperStateChangedEvent> message);
    Task ShipLoaderStateChanged(SignalRMessage<ShipLoaderStateChangedEvent> message);
    Task DischargerStateChanged(SignalRMessage<DischargerStateChangedEvent> message);
}
```

Use [IHubContext](https://learn.microsoft.com/aspnet/core/signalr/hubcontext) typed as `IHubContext<RealtimeHub, IRealtimeClient>` outside the Hub. For example, `await hub.Clients.Group(groupName).ShipLoaderStateChanged(message);`. Use the module's Mapperly mapper for ordinary fields, never a shared REST DTO, MQTT message, entity or raw frame. Each state event carries one device's complete visible state, including `deviceId` and `deviceType` inside `data`. Do not batch devices or send patches.

- The MQTT handler updates Backend state, not the Hub. Push independently after an accepted in-memory change by default, without waiting for history storage. Choose timing to suit the project; don't require a timer or extra bus. Backfills and rejected duplicates do not trigger live updates.
- Push `AlarmCreated`, `AlarmRecovered`, `TaskStatusChanged` or `CommandProgressChanged` only after the corresponding business change commits. Do not push rolled-back changes. A failed push does not roll back state or trigger a device command.
- On connect or reconnect, register handlers, restore authorized subscriptions and establish current state according to the project. Examples: read a REST snapshot once or send an initial full event after subscription. Until refreshed, mark old values stale. If snapshots can race pushes, buffer events and reconcile by a shared Backend revision per site/device (or another proven ordering rule). Revisions are optional; timestamps or session-reset PLC counters alone are not order guarantees.

## Offline acceptance

Reuse the [ship loader observation](receipts.md) with a fake pusher. Only authorized D03 subscribers receive `ShipLoaderStateChanged`. The following is the event argument, not a SignalR transport frame; the fictional device exposes only boom extension (`position`, meters).

```json
{
  "timestamp": "2026-12-29T12:00:00.123Z",
  "data": {
    "deviceId": "D03",
    "deviceType": "ShipLoader",
    "position": 12.3
  }
}
```

Assert the exact event name, audience and complete argument. Repeat with zero and unavailable position (`null`); neither may disappear. Check unauthorized subscription, cancellation, revocation and reconnect. In a revisioned project, a late snapshot at 41 must not overwrite event 42. For T37/C42 with local write and only echo 16 while waiting for 17, stage stays `WrittenLocally`; successful push is not PLC acceptance or mechanical completion.

After approval, maintain one concise `docs/signalr.md`. Describe the common shapes once; record each method/event, purpose, direction, trigger, field names, types, nullability, meaning, units and complete JSON examples. Add XML comments to contract types and fields in the project language (English by default). Test key contracts against independent samples. Keep compatible additions on v1; introduce `/hubs/v2/realtime` only for breaking changes.
