# Offline checks for changed communication contracts

Use these project defaults for new interfaces, not as a reason to break a deployed contract. Select the affected boundaries. Compare real serializer output with an independently authored example, then feed that example into the receiving code. A round trip through the same mapper can hide two matching mistakes. Keep short JSON inline; use one shared fixture for complex or cross-project examples.

## One device across three channels

Use this fictional one-property ShipLoader contract on `e2b/v1/telemetry/D03` (position in meters per the field documentation):

```json
{
  "messageId": "550e8400e29b41d4a716446655440000",
  "deviceId": "D03",
  "deviceType": "ShipLoader",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "timestamp": "2026-12-29T12:00:00.123Z",
  "data": { "position": 12.3 }
}
```

1. Capture a fake Edge publish and compare keys, JSON types and values, not property order. Check the GUID in `N` format and W3C trace independently. The topic determines the function; match its device with the envelope, authorized binding and enum before applying the machine payload. Wrong topic device, unknown type or wrong account must not mutate any device.
2. Query the Backend and inspect the fake authorized `ShipLoaderStateChanged` delivery. Expect D03, `ShipLoader` and 12.3 in both business objects, not an MQTT envelope inside either. Change only an internal audit field: no external shape changes. Do not reuse cross-channel classes or map via JSON round trips.
3. Repeat with `position: 0`, then `position: null`. Assert valid zero, then unavailable **current** position, not zero or the last trusted reading. Test missing keys separately: omitted fields cannot silently become valid defaults in a full state. No unit suffix, unit field or per-property quality field. Check `false` and empty collections `[]` on applicable samples.

## Change-specific assertions

| Boundary | Verify offline |
|---|---|
| JSON | Exercise each System.Text.Json configuration independently. Check camelCase, stable PascalCase enum strings and explicit number/name mappings, UTC `yyyy-MM-ddTHH:mm:ss.fffZ`, large integer IDs as strings and finite numeric measurements. Compare physical units in XML comments and the contract, not just key names. |
| REST | Check `success`, `code` equal to HTTP status, localized `message` with configured fallback, `data`, `traceId`, `timestamp`. Failures have `data: null`; validation details belong only in sanitized, correlated logs. Empty success lists use `[]`; no JSON body on 204. A 202 is not device acceptance. |
| Query and mutation | Verify GET `list` vs POST `page` with nested `filter`, flat `pageIndex`, `pageSize`, `sortBy`, `sortOrder`, configured defaults and cap, and `items`, `total`, `pageIndex`, `pageSize`, `totalPages` in `data`. Verify DELETE JSON body binding through the supported client and gateway; a controller-only test cannot prove forwarding. Verify the documented batch policy, not rollback of physical actions. |
| Liveness | Fake time around the configured timeout (defaults: 5 s send, 15 s timeout). Only valid heartbeats at Backend receipt refresh Edge liveness. `isPlcConnected: false` is distinct from missing heartbeat; neither heartbeat nor fresh envelope proves fresh measurements. Test loss and reconnection in the [matrix](matrix.md). |
| SignalR | At `/hubs/v1/realtime`, check `SubscribeDevices` and `UnsubscribeDevices` with `deviceIds` even for one ID. Invocation results have `success`, `message`, `data`; pushes have `timestamp`, `data` with one complete device, including `deviceId` and `deviceType`. Reject unauthorized delivery and Hub control methods. Check the chosen push and recovery policy, not one push per MQTT receipt. |
| Upgrade | Publish Backend and Edge independently with their own Contracts build. Cross-test old/new producers and consumers in both directions. Test added optional fields and unknown enum names explicitly. Breaking field, unit or semantic changes require a new affected API, topic or Hub path version; compatible additions do not. |

Compare the OpenAPI output and the project's concise `docs/mqtt.md` and `docs/signalr.md` against actual samples. Report untested gateway, client and site combinations separately; a fake transport does not prove delivery.
