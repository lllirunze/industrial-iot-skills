# MQTT Message Mapping Between Backend and Edge

In existing projects, first locate the same version's topic construction and parsing, message types, authorization policies, client return values, and validity-period definitions. Reuse existing fields and semantics, and choose the observation or command path according to the current task.

## MQTT Module Responsibilities

Backend and Edge each organize their code under `Communication/Mqtt/` according to the following responsibilities.

| File | Responsibility |
|---|---|
| `Config/MqttConfig.cs` | Binds the MQTT configuration for this instance |
| `Interface/IMqttService.cs` | Defines the publish and subscribe methods that other modules can call |
| `Model/MqttPublishResult.cs` | Represents the in-process publish result and isolates client library types |
| `Service/MqttService.cs` | Implements the public interface and coordinates the three services below |
| `Service/MqttConnectionService.cs` | Manages this instance's connection and reconnection, and notifies the subscription service whether the session has recovered |
| `Service/MqttPublishService.cs` | Handles sending, serialization, and client return results |
| `Service/MqttSubscribeService.cs` | Manages topic subscriptions, callback registration, message receipt, and dispatch |

The three internal services share this instance's MQTT client. Callers use `IMqttService`; client types and publish results stay local. For new projects, Backend and Edge each use a `ProjectReference` to `src/Contracts/`, never to one another. Publish them independently with their own copy of the library. Share only wire types and related enums, not clients, business logic, entities or internal state.

- `Contracts/Enum/DeviceType.cs`: explicitly pair `Unknown = 0`, `Scraper = 1`, `ShipLoader = 2`, `Discharger = 3` in this example. Send names, not numbers. Reject unknown or unbound types; never guess a handler.
- `Contracts/Mqtt/MqttMessage.cs`: one `MqttMessage<T>` envelope for all MQTT functions. `Contracts/Mqtt/Common/` holds common payloads such as `HeartbeatMessage`; `Contracts/Mqtt/ShipLoader/` holds `ShipLoaderTelemetryMessage`. Use a separate typed `*TelemetryMessage` for each machine type.
- Edge owns one strongly typed `Model/*State` per machine type. Use the owning module's single Mapperly mapper to map ordinary fields; handle invalid values and other business rules explicitly. Never serialize the internal state, reuse a REST or SignalR type, or convert objects via JSON round trips.

**Offline verification**: Use a mock client to reconnect twice in succession, covering session recovery and a new session respectively. Inject one matching message into the same topic and verify that each expected handler is called only once. This check validates callback registration only; it does not guarantee that network messages are delivered only once.

**JSON fields and enums**: Configure System.Text.Json separately at each boundary. Use `JsonNamingPolicy.CamelCase` for PascalCase properties, `JsonStringEnumConverter(allowIntegerValues: false)` for stable PascalCase enum names, and `JsonIgnoreCondition.Never` to retain nulls and defaults. Format instants with a UTC converter that always emits three fractional digits and `Z`; default DateTimeOffset serialization alone does not guarantee this. Localize labels only for display.

Serialize samples from all three channels separately and inspect the raw JSON: `DeviceId` and `TaskStatus` should be emitted as `{"deviceId":"D01","taskStatus":"Running"}`, not `TaskStatus` or `"running"`. Do not rely solely on successful deserialization to judge whether casing is correct, and do not assume the REST configuration automatically applies to other channels.

PLC sends are encoded separately by Edge machine-type protocols. For new protocols, number enums explicitly starting at `0`; do not rely on declaration order. For example, a fictional single-byte mode field specifies `Manual = 0, Auto = 1`; an offline assertion checks that `Auto` encodes as `0x01`, not as the text `"1"` or `"Auto"`. Actual code values, bit widths, and endianness follow the confirmed point table; unknown values must not be sent as a fallback of `0`.

## First Establish a Single Read-Only Observation Path

Use `{direction}/{version}/{function}/{deviceId}`. `e2b` means Edge → Backend and `b2e` means Backend → Edge. One lowercase function selects the message family; do not add `messageType`. Keep the case-sensitive device ID unique in the topic namespace; reject empty segments, `/`, `+` and `#` in IDs. Isolate overlapping sites. Check authenticated source, direction, version, topic ID, envelope ID and registered device type against the site binding before dispatch. Resolve `(function, deviceType)` through an allowlist of closed generic types, not arbitrary runtime type names.

Each envelope has exactly six fields: `messageId` (`Guid.NewGuid().ToString("N")` per message), `deviceId`, `deviceType`, `traceId` (W3C `Activity.TraceId`; start an activity if none exists), `timestamp` (message creation, not sampling or receipt), and strongly typed `data`. Correlate related messages by trace, not by reusing the message ID. No REST wrapper. Keep only the outer time by default; explicit evidence or expiry requirements may need additional business times.

Collect periodically into memory without calling the publisher. An independent reporter reads one coherent snapshot; default to a separately configured periodic report even when unchanged, adapting the trigger to the project. Always send the full flat data object. Keep sampling time, quality and sample identity internally; do not treat a newly created report as fresh evidence. Send `null` for unavailable, invalid or stale readings, never a last good value disguised as current. Keep `0` and `false`. Do not add unit suffixes, unit fields or telemetry quality fields. If the receiver requires sample freshness or order for a decision, agree on evidence first; the outer timestamp cannot prove it.

Use QoS 0 and `Retain = false` for all functions, no Last Will, offline cache or automatic replay. Loss is possible; a successful publish is not peer receipt. Disable client/session backlog. While disconnected, keep collecting; on reconnect publish the latest state, not missed frames, commands or receipts. If loss is unacceptable, resolve that requirement separately before deployment.

Send `e2b/v1/heartbeat/D03` with `data` equal to `{"isPlcConnected":true}` when the PLC link is up. Authorize this topic explicitly; telemetry permission alone is insufficient. Configure Edge `Heartbeat.Interval` (default 5000) and Backend `Heartbeat.Timeout` (default 15000) independently in milliseconds. Use elapsed local time since the last valid heartbeat, not remote wall time. Timeout means communication unknown, not a stopped machine; PLC connectivity proves neither good measurements nor action completion.

The fictional ship loader E03 / D03 example below specifies only one observed property. The driver reads `00 7B`; ShipLoaderV1 decodes it to 12.3 m using the [position decoding sample](../device-integration/drivers.md), and the machine type object updates the boom extension. The Edge publisher builds the following message from the snapshot and sends it to `e2b/v1/telemetry/D03`. Backend can subscribe to `e2b/v1/telemetry/+` to aggregate authorized device observations.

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

The v1 in the topic denotes the message major version. After verifying the source, device binding, and fields, the Backend subscriber passes the message to the corresponding twin object. After the in-memory snapshot changes, Backend pushes the change through [SignalR](signalr.md) to clients authorized to subscribe; observation history is stored only according to [long-term retention requirements](../persistence/transactions.md). Point addresses, raw frames, and MQTT client types remain in their respective adapters.

Offline, capture the fake publish and compare with the fixed example, then independently inject it into Backend. Only D03 displays 12.3 m. Reject a D01 topic or a `Scraper` type for this D03 binding. Simulate two unchanged reports then a missing sample: expect three full reports ending in `{"position":null}`. Pause sending, advance collection twice and verify only the latest snapshot resumes. Test heartbeat expiry without refreshing any property.

Maintain one concise `docs/mqtt.md` after approval. Describe the envelope once, then each topic, purpose, direction, trigger, field names/types/nullability/meaning/units and complete JSON example. Add XML comments to all contract types and fields in the project language (English by default). Check old producer/new consumer and the reverse with fixed samples. Keep compatible additions on v1; use v2 for breaking changes, including changed units or required fields. Never silently replace a deployed v1 shape with this example.

## When Commands Are Involved, Check Commands and Command Receipts

Continuing this example, D03 subscribes to exactly `b2e/v1/command/D03` and publishes command receipts to `e2b/v1/receipt/D03`, with the command number in the payload. Offline, pass the following to D03's entry point: a command with no target (`b2e/v1/command`), a command with reversed direction (`e2b/v1/command/D03`), and a command targeting D01. Assert that none invoke the driver. A missing device segment is not a broadcast.

1. **Publishing**: Use named methods to accept authorized, registered commands. Check the target, version, agreed units and deadline. Reject offline or full dispatch; any live queue must be bounded. Recheck connection, session and deadline before sending. Record only observed stages: QoS 0 has no publish acknowledgment. Missing receipts prove neither success nor failure. Never automatically resend a command.
2. **Subscription**: The host manages long-lived connections and callback lifetimes. Isolate client identity and permissions per instance, and subscribe to the exact commands for this machine. On reconnection, check the session, subscriptions, and granted QoS, and do not attach callbacks again. Validate source, topic, retained flag, length, and format, then check site binding, device ID and type, capability, mode, version, range and freshness. Log the reason for bad messages and continue with the next message.
3. **Deduplication**: Atomically register the content digest and state by site, device, and command number. Repeated arrivals of the same intent return the existing state; the same number with different parameters reports a conflict. A new message number does not represent a new intent. If enqueueing fails after registration, record the outcome. Before execution, recheck on-site authorization, occupancy, and the deadline; after a restart, if a write may have occurred, reconcile first.
4. **Adoption**: Check the task, step, command, and current version, and update according to permitted transition conditions. A late acceptance must not overwrite a terminal state. Short action numbers must be uniquely correlated within the device and session; when they wrap or their mapping is lost, keep the state unconfirmed.

## Example: Judge Only the Echo, Not Mechanical Completion

Call this at the end of the wait window. Assume the upstream has verified the target, task, and command mapping; `isUsable` means the echo is from the same session, unique, fresh, and of acceptable quality; `expected` comes from the current write record. During the wait, non-matching frames are observations only and must not end the wait early.

```csharp
public enum EchoResult { Unconfirmed = 0, EchoMatched = 1 }

public static class EchoRules
{
    public static EchoResult Evaluate(int expected, int? observed, bool isUsable)
    {
        if (!isUsable || observed != expected)
        {
            return EchoResult.Unconfirmed;
        }

        // An echo proves only that the action number matches; it cannot replace in-position or stop feedback from the mechanism.
        return EchoResult.EchoMatched;
    }
}
```

Offline assertions: `Evaluate(17, 17, true)` returns a match; for C42, `Evaluate(17, 16, true)`, missing echoes, and echoes from an old session are all unconfirmed. Then inject C42 twice through the consumption entry point and simulate reconnection: D1 performs at most one start write, D2 performs zero writes, and same-warehouse occupancy is not released. Compare the registered records, command receipt results, and simulated write count; do not look only at whether the subscription call succeeded.
