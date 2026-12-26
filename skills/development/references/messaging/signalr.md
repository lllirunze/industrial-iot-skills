# Backend Pushes Real-Time Changes to the Frontend and Unity

By default, implement only the Backend side; client behavior is an integration contract. Use REST to submit business requests and read snapshots and history. While online, clients receive actual changes through SignalR, with no periodic GET polling and no requirement for clients to subscribe to MQTT.

## Expose Only Events That Need to Be Displayed

Organize the Hub and pusher in `Backend/Communication/SignalR/`. The names below are examples; existing projects keep their original contracts.

| Event | Trigger condition | Payload and receiving scope |
|---|---|---|
| `DeviceStateChanged` | A current property or its quality changes in the in-memory snapshot | Site, device, property, value, unit, quality, sample time, and version, sent to device subscribers with read permission |
| `CommandProgressChanged` | Backend adopts evidence and commits a new command stage | Site, device, command number, stage, and version, sent only to users authorized to view that command |

1. The Hub verifies user identity and resource permissions; the server generates group identifiers. Do not accept arbitrary group names directly or broadcast to all connections. When permissions are revoked, remove the corresponding connections from their groups. See [SignalR users and groups](https://learn.microsoft.com/aspnet/core/signalr/groups).
2. Ordinary device state is pushed after the in-memory snapshot updates, without waiting for history to be persisted. Alarms and command progress are still pushed after the business transaction commits. The pusher sends to the target group or user through [IHubContext](https://learn.microsoft.com/aspnet/core/signalr/hubcontext). Business objects do not hold the Hub, and MQTT callbacks do not forward raw frames directly. Backfilled history does not trigger real-time pushes, and a rolled-back business transaction does not push that business change.
   Ordinary device state is pushed immediately each time it is adopted and changes the in-memory snapshot, with no additional fixed-interval coalescing or throttling; the same version is not pushed again when rejected or duplicated. Evaluate coalescing only when pressure from the actual device count or reporting frequency materializes.
3. On the first connection or when reconnecting, register event handlers and complete authorized subscriptions first, then read a REST snapshot once. Buffer pushes received while the snapshot request is in flight and coalesce them by version for the same object. Compare device properties by site, device, and property, and commands by site and command number. Use backend versions consistent with the snapshot; avoid using PLC sequence numbers directly, since they reset across sessions.

## Offline Acceptance

Reuse the [ship loader observation](receipts.md) example. The fake pusher emits the following event only to authorized D03 subscribers; the client already has the fields needed for display and does not need to request details again.

```json
{
  "site": "A", "device": "D03", "property": "BoomExtension",
  "value": 12.3, "unit": "m", "quality": "Good",
  "observedAt": "2026-01-01T08:00:00Z", "revision": 42
}
```

Simulate a snapshot at version 41 returning after event 42; the final display still shows 12.3 m. A failed push does not roll back the already-updated in-memory state, and the device command is not resent. If C42 confirms only a local write, the push stage remains `WrittenLocally`; do not infer that the action is complete from successful sending.
