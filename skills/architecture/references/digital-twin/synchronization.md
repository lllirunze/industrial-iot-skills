# How one property becomes trusted state

Separate the model (which properties, units, and capabilities exist), the instance (which physical unit), and the binding (who collects from which point). IP address, display name, and scene node are not asset primary keys. Distinguish "the device belongs to a warehouse" from "a task temporarily occupies a warehouse"; relationships have validity intervals, and replacing a machine does not inherit the old machine's identity.

Offline example of internal evidence, not a transmitted DTO. Position is in meters by contract. Quality is derived locally; session, sequence and source time are available in this example, not implied by the [default MQTT envelope](../data-and-contracts/evidence.md).

```json
{"site":"A","asset":"D1","property":"Position","value":12.3,"quality":"Good","source":"sim","session":"b7","sequence":105,"observedAt":"2026-01-01T08:00:00.000Z","receivedAt":"2026-01-01T08:00:01.000Z","mappingVersion":2,"mode":"Simulation"}
```

1. Validate the source and instance binding. If the source time is missing, leave it blank and separately record the collection time, receive time, and clock trustworthiness. Define the allowed display latency, the maximum age required for control, and the maximum time skew between multiple signals separately; do not substitute refresh rate for timeliness.
2. Advance in order within the same source, session, stream, and property. A duplicate 105 does not advance; a late 104 only backfills history. For a new session, confirm the switch first; do not compare the new sequence 1 with the old 105. When there are no sequence numbers, state the scope of ordering that can be proven.
3. Store the latest quality, the last valid value, and the validity time separately. After bad frame 106, display "last 12.3 m, currently invalid" and do not replace the value with zero; alarms that are independently valid in the same frame are still processed. Even if no more frames arrive, expire the value according to the clock; a heartbeat does not refresh the position. When a result depends on an expired value, mark that result as unknown.
4. Actual measurements are updated only by qualified observations; long-term desired configuration requires version confirmation; prediction, interpolation, and playback each use a separate view. A start command is not a desired value that can be synchronized automatically. Isolate simulation from production by credentials and write endpoints, not by a mode field.

The 3D coordinates are maintained by the scene mapping: two points determine direction and scale, a third point independently verifies the error, and the mapping version in effect at the time is retained. On subscription or leaving playback, recover current state through a snapshot or fresh full push. Use versions where ordering requires them; never treat the last playback frame as current field state.

**Acceptance**: Using a controllable clock, first send a valid zero value, then a missing measurement, and then heartbeats only. The UI should distinguish zero, missing, and expired, and the task module must not infer from these that the equipment has stopped.

## Decide what to display after disconnection by site and property

By default, retain the last trusted value and its original sampling time, and mark the value offline or currently invalid. Adjust this item by item according to its on-site use. For example, a 3D dashboard may retain the last position with an offline marker, while a speed field may show "--" to avoid treating stale speed as continued motion. When there is no trusted record, show unknown. Regardless of the display choice, an invalid value must never be used as the basis for a new start.

Use position samples from the same device to check the default display in sequence. The times in the table are sampling times.

| Input | Expected display |
|---|---|
| Valid position 12.3 m received at 10:30:20 | Current 12.3 m, sampled at 10:30:20 |
| Disconnection | Offline, last 12.3 m, still at 10:30:20 |
| After reconnection, only a heartbeat is received | Communication restored, position pending update, original value and time retained |
| The old session's 11 m arrives late, then the new session reports a missing position | Reject the overwrite by the old value. The current value is missing; the last remains 12.3 m at 10:30:20 |
| Valid 0 m received at 10:31:05 from the local new session | Current 0 m, sampled at 10:31:05, with each other property evaluated separately |
