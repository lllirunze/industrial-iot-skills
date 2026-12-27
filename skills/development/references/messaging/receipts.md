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

The three internal services share this instance's MQTT client. MQTT business payloads are defined by each business module in `Message/`, for example `Edge/Machines/Scraper/Message/ScraperTelemetryMessage.cs`. Publish results from the communication layer are for in-process use only and are not reported with payloads. Callers use only public types declared by the interface; internal messages and client library types stay inside the module. Business modules use communication capabilities through `IMqttService`, while business rules remain in the owning module.

**Offline verification**: Use a mock client to reconnect twice in succession, covering session recovery and a new session respectively. Inject one matching message into the same topic and verify that each expected handler is called only once. This check validates callback registration only; it does not guarantee that network messages are delivered only once.

**JSON fields and enums**: For new projects, JSON fields in REST APIs, SignalR, and MQTT uniformly use `camelCase`, while C# properties retain `PascalCase`. Reuse a serialization component to convert property names automatically, for example setting `PropertyNamingPolicy = JsonNamingPolicy.CamelCase` in System.Text.Json. Enum values retain their English spelling; localizable, human-readable display labels are handled by the presentation layer. Do not silently rename fields or change code values in existing contracts.

Serialize samples from all three channels separately and inspect the raw JSON: `DeviceId` and `TaskStatus` should be emitted as `{"deviceId":"D01","taskStatus":"Running"}`, not `TaskStatus` or `"running"`. Do not rely solely on successful deserialization to judge whether casing is correct, and do not assume the REST configuration automatically applies to other channels.

PLC sends are encoded separately by Edge machine-type protocols. For new protocols, number enums explicitly starting at `0`; do not rely on declaration order. For example, a fictional single-byte mode field specifies `Manual = 0, Auto = 1`; an offline assertion checks that `Auto` encodes as `0x01`, not as the text `"1"` or `"Auto"`. Actual code values, bit widths, and endianness follow the confirmed point table; unknown values must not be sent as a fallback of `0`.

## First Establish a Single Read-Only Observation Path

Backend and Edge each keep connection, topics, serialization, and subscriptions in `Communication/Mqtt/`. For the first version, use the MQTT client adapter directly; there is no need to create another message queue, generic bus, or shared class library. Pin down the message contract using the project's topic table and JSON samples. If Contracts already exist, reuse their stable message types.

The new-project example uses `{direction}/{version}/{function}[/{deviceId}]`: `e2b` means Edge → Backend and `b2e` means Backend → Edge; the function is one lowercase English word. Fix the hierarchy by function, and omit the device segment only for functions that are not per-device, such as the common notice `b2e/v1/notice`. Device IDs must be unique within the same topic namespace; preserve case, and reject empty segments, `/`, `+`, and `#`. When device names collide across sites, confirm the isolation approach first.

Ordinary state is reported in full on a fixed schedule. Each reporting cycle reads all properties defined by the message contract from the same snapshot version, preserving each property's sample time and quality. There is no need to compare against previously sent values. Resending the same sample must not refresh its sample time or trigger business processing again. When a value is numerically unchanged but has actually been resampled, retain the new sample identifier. Command receipts are sent independently.

Use a simulated clock to trigger three reporting cycles in succession. The first two cycles use the same snapshot, and the third changes only the quality. A fake publisher should receive three complete reports; the sample identifier is identical for the first two, and the quality change is visible in the third. There are no additional change reports between cycles.

The fictional ship loader E03 / D03 example below specifies only one observed property. The driver reads `00 7B`; ShipLoaderV1 decodes it to 12.3 m using the [position decoding sample](../device-integration/drivers.md), and the machine type object updates the boom extension. The Edge publisher builds the following message from the snapshot and sends it to `e2b/v1/telemetry/D03`. Backend can subscribe to `e2b/v1/telemetry/+` to aggregate authorized device observations.

```json
{
  "site": "A", "device": "D03", "session": "sim-1", "sequence": 105,
  "property": "BoomExtension", "value": 12.3, "unit": "m", "quality": "Good",
  "observedAt": "2026-01-01T08:00:00Z"
}
```

The v1 in the topic denotes the message major version. After verifying the source, device binding, and fields, the Backend subscriber passes the message to the corresponding twin object. After the in-memory snapshot changes, Backend pushes the change through [SignalR](signalr.md) to clients authorized to subscribe; observation history is stored only according to [long-term retention requirements](../persistence/transactions.md). Point addresses, raw frames, and MQTT client types remain in their respective adapters.

Offline tests use a fake publisher to capture the topic and payload and compare them field by field against the fixed sample. Then independently feed the sample into the Backend entry point and assert that D03 displays 12.3 m while D01 remains unchanged. Changing the topic device to D01 while the payload still names D03 must reject the update. Represent a missing measurement with `value: null` and the agreed invalid quality code; do not treat a valid zero as a missing measurement.

## When Commands Are Involved, Check Commands and Command Receipts

Continuing this example, D03 subscribes to exactly `b2e/v1/command/D03` and publishes command receipts to `e2b/v1/receipt/D03`, with the command number in the payload. Offline, pass the following to D03's entry point: a command with no target (`b2e/v1/command`), a command with reversed direction (`e2b/v1/command/D03`), and a command targeting D01. Assert that none invoke the driver. A missing device segment is not a broadcast.

1. **Publishing**: Use named methods to accept authorized, registered commands. Check the target, version, unit, and deadline. Only use a bounded live dispatch queue; reject when offline or full. Recheck connection, session and deadline before sending. Prohibit retained actions, offline command queues and automatic replay. Report enqueue, publish, broker acknowledgment, and peer receipt separately. Choose QoS and session parameters by message class, not by default. QoS cannot guarantee that machinery moves only once, and non-retained messages can still form a backlog in a persistent session.
2. **Subscription**: The host manages long-lived connections and callback lifetimes. Isolate client identity and permissions per instance, and subscribe to the exact commands for this machine. On reconnection, check the session, subscriptions, and granted QoS, and do not attach callbacks again. Validate source, topic, retained flag, length, and format, then check the payload's site, device, binding to this machine, capability, mode, version, range, and freshness. Log the reason for bad messages and continue with the next message.
3. **Deduplication**: Atomically register the content digest and state by site, device, and command number. Repeated arrivals of the same intent return the existing state; the same number with different parameters reports a conflict. A new message number does not represent a new intent. If enqueueing fails after registration, record the outcome. Before execution, recheck on-site authorization, occupancy, and the deadline; after a restart, if a write may have occurred, reconcile first.
4. **Adoption**: Check the task, step, command, and current version, and update according to permitted transition conditions. A late acceptance must not overwrite a terminal state. Short action numbers must be uniquely correlated within the device and session; when they wrap or their mapping is lost, keep the state unconfirmed.

## Example: Judge Only the Echo, Not Mechanical Completion

Call this at the end of the wait window. Assume the upstream has verified the target, task, and command mapping; `isUsable` means the echo is from the same session, unique, fresh, and of acceptable quality; `expected` comes from the current write record. During the wait, non-matching frames are observations only and must not end the wait early.

```csharp
public enum EchoResult { Unconfirmed, EchoMatched }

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
