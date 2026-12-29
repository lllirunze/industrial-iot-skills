# Derive the contract from outcome semantics

Start with one sentence of page copy. Which record proves it? Treat the following as team defaults for new projects, not requirements of the transports. Preserve published contracts and site facts. For each operation agree on who may send and receive it, what a positive response proves, and what remains unknown after loss.

| Evidence | At most what it proves | Still missing |
|---|---|---|
| Backend committed submission and pending dispatch | Accepted / queued | Publish result |
| Client or proxy confirmation | Submitted to that stage | Processing at target Edge |
| Edge local-write return | Written locally | PLC acceptance |
| Valid matching acceptance receipt | PLC accepted | Actual mechanism feedback |
| Fresh feedback satisfying the action agreement | That action confirmed | Other mechanisms, settlement and release conditions |

Omit an acceptance stage if the protocol cannot prove it. Record prior state, event, guard, next state, side effects and duplicate behavior. Timeout means pending reconciliation, not proof that nothing happened.

## JSON field naming and enum encoding

- Use `System.Text.Json` independently for REST, MQTT and SignalR. C# properties use PascalCase, JSON uses camelCase. Preserve `null`, `0`, `false` and `""`. Use plural nouns for collections (`devices`, `deviceIds`), with `[]` for empty results. Use meaningful boolean prefixes (`is`, `has`, `can`, `should`, `allow`), not double negatives.
- Use distinct `Request`/`Response`, `Message` and `Event` types, including nested DTOs. Never expose database entities, business state or another channel's types. Default to `class`, `get; set;`, `""` for non-null strings, `string?` when missing is meaningful, and `List<T>` initialized with `[]` where supported. Use immutable records, read-only collections or arrays only where needed. See [module and mapping boundaries](../system-design/boundaries.md).
- Use stable English PascalCase enum strings, never ordinal numbers or localized labels in JSON. Explicitly number and document each name and meaning; reserve zero for `Unknown` or `None` in ordinary status enums. Example `DeviceType`: `Unknown = 0`, `Scraper = 1`, `ShipLoader = 2`, `Discharger = 3`. Never reassign retired codes.
- Preserve business ID types internally. Transmit device/task/command IDs, GUIDs and long IDs as strings to avoid precision loss; ordinary small integer IDs may remain numbers. Use UTC ISO 8601 with milliseconds and `Z`. Durations default to milliseconds; document exceptions.
- Measurements are numbers, not strings or `{value, unit}` objects. Document units in XML comments and contracts, not C# or JSON names or payload fields. Use `double` for ordinary measurements, `decimal` for settlement, integer counters and protocol-defined raw types. Reject non-finite JSON numbers. Keep display rounding out of transport; use business tolerances, not floating-point equality, for arrival decisions.

PLC messages are the exception: enum codes in new agreements are explicitly numbered with non-negative integers starting at `0`. The Edge machine-type protocol handles conversion, sending numeric codes rather than English or numeric strings. Existing point tables' encoding, field width, and byte order take precedence; do not default to four bytes just because the C# enum's underlying type is `int`.

## REST requests and asynchronous commands

Use `/api/{version}/{function}/{operation}`: `v1`, a singular noun, then a camelCase action. Bind directly to business requests, not a generic input envelope. Example paths below are relative to `/api/v1/device/`. Queries never trigger machinery actions.

| Method and operation | Input | Success data |
|---|---|---|
| `GET detail?deviceId=D01` | Query | `DeviceResponse` |
| `GET list` | Query filters; bounded use only | `List<T>`; empty `[]` |
| `POST page` | JSON `PagedRequest<TFilter>` | `PagedResult<T>` |
| `POST create` | JSON `CreateDeviceRequest` | Newly assigned ID by default |
| `PUT update` | JSON target and all writable fields | `null` by default |
| `DELETE delete` | JSON `DeleteDeviceRequest`: `{"deviceId":"D01"}`, not query or path | `null` by default |
| `POST batchCreate`, `PUT batchUpdate`, `POST batchDelete` | Business arrays such as `devices` or `deviceIds`; generic `items`/`ids` only when appropriate | Contract-specific summary if needed |
| `POST submitCommand` | Explicit device, intent and correlation | Command ID and confirmed submission stage, not mechanical success |

Check DELETE body binding and preservation through the actual client, API description, proxies and server before adoption. Do not infer support from a direct controller test. Keep existing contracts where incompatible. Batch atomicity is a server decision: one transaction for inseparable records, explicit partial outcomes for independent ones; never promise rollback of physical actions. If a partial result is a successful report, define its counts and item outcomes in `data`; failed requests still use `data: null`.

Example page request and HTTP 200 response:

```json
{"filter":{"isEnabled":true},"pageIndex":1,"pageSize":20,"sortBy":"deviceId","sortOrder":"asc"}
```

```json
{"success":true,"code":200,"message":"Success","data":{"items":[],"total":0,"pageIndex":1,"pageSize":20,"totalPages":0},"traceId":"4bf92f3577b34da6a3ce929d0e0e4736","timestamp":"2026-12-29T12:00:00.123Z"}
```

Configure `Pagination.DefaultPageIndex`, `DefaultPageSize` and `MaxPageSize` (suggested 1, 20, 100). Pages start at 1; reject invalid bounds with 400. Allowlist sort fields and directions; apply a stable tie-breaker. `total` counts all authorized matches, not just this page; `totalPages` rounds up.

Wrap JSON responses once in `Result<T>` with exactly the six fields shown. `code` equals the real HTTP status; `success` reflects HTTP success. Use W3C `Activity.TraceId` and the response timestamp. Localize `message` using `Accept-Language` and configured `Localization.SupportedLanguages` and `DefaultLanguage`. Return `data: null` for failure or no result. A missing device is HTTP 404, not 200. HTTP 204 has no body; do not wrap file bytes.

Keep framework binding checks. Add no blanket validation framework. As needed, use DataAnnotations for simple rules, module validators for cross-field rules and services or models for business decisions. For 400, give a brief localized message; log sanitized details by trace ID, not an `errors` response. Authorization, binding, interlocks and control safety always apply.

Authorized operators submit tasks through REST by default. Add automatic scheduling only when requested. Return [202 Accepted](https://www.rfc-editor.org/rfc/rfc9110.html#section-15.3.3) after committing acceptance; claim queued only with a pending-dispatch record. Return a task ID for async tasks. `GET /api/v1/command/detail?commandId=C42` reports only evidence Backend holds. For T37/C42, D1's confirmed local write with action 17 pending and echo 16 means `WrittenLocally`. PLC acceptance and completion remain unknown. Do not retransmit, reassign to D2 or release occupancy early. If only Edge has the write record, Backend cannot assert it.

## Backend pushes changes to clients

Use one strongly typed `RealtimeHub : Hub<IRealtimeClient>` per protocol version at `/hubs/v1/realtime`. Hub calls manage subscriptions only. Both `SubscribeDevices` and `UnsubscribeDevices` take a typed request such as `{"deviceIds":["D03"]}` even for one device. Return `SignalRResult<T>` such as `{"success":true,"message":"Subscribed","data":null}`. Verify resource permissions server-side; derive groups from authorized IDs, not client-supplied group names. Remove revoked access. Scope delivery to authorized groups/users; broadcast only genuinely public notifications.

Use `SignalRMessage<T>` with only `timestamp` and `data` for pushes. Example `ShipLoaderStateChanged` with `ShipLoaderStateChangedEvent` for a one-property machine (position in meters):

```json
{"timestamp":"2026-12-29T12:00:00.180Z","data":{"deviceId":"D03","deviceType":"ShipLoader","position":12.3}}
```

Use distinct PascalCase events per machine type, e.g. `ScraperStateChanged`. Push one complete device at a time, never raw MQTT or a delta. Decouple push from MQTT reception: default to changes in accepted in-memory state; choose timing by project. Push alarms and command progress only after the corresponding commit. Delivery does not prove display or advance command evidence.

On first connection or reconnect, authorize and subscribe, then recover current state by agreement (REST snapshot or fresh full push). No periodic polling. Mark old data stale until reconciled. If snapshots race with pushes, use ordering evidence such as a shared Backend state version per device; do not rely on wall-clock time alone. No mandatory version field for simple ordered delivery.

## MQTT message contract between Backend and Edge

`{direction}/{version}/{function}/{deviceId}` identifies message kind; do not add `messageType`. Use one lowercase function and a nonempty, case-preserved registry ID without `/`, `+` or `#`. Missing targets never mean broadcast. Use unique IDs per namespace or isolate sites.

| Topic | Direction | Consumer check |
|---|---|---|
| `e2b/v1/telemetry/D03` | Edge → Backend | Latest complete state of D03 only |
| `e2b/v1/heartbeat/D03` | Edge → Backend | Valid heartbeat receipt, not measurement freshness |
| `b2e/v1/command/D01` | Backend → designated Edge | Authorization, binding, timeliness, mode and safety |
| `e2b/v1/receipt/D01` | Edge → Backend | Device, command, session and stage evidence |

Every `MqttMessage<T>` carries six fields. Generate `messageId` via `Guid.NewGuid().ToString("N")`, independently of W3C `traceId`. `timestamp` means creation, not send, acquisition or arrival. Do not add business times unless required. Example `ShipLoaderTelemetryMessage` for the same one-property machine:

```json
{"messageId":"550e8400e29b41d4a716446655440000","deviceId":"D03","deviceType":"ShipLoader","traceId":"4bf92f3577b34da6a3ce929d0e0e4736","timestamp":"2026-12-29T12:00:00.123Z","data":{"position":12.3}}
```

Disable anonymous access. Assign separate accounts, unique client IDs and least-privilege topic ACLs. Backend may use `e2b/v1/telemetry/+` within scope; D01 subscribes to its exact command topic, never a wildcard or shared command group. Validate authenticated source binding, direction, version, topic ID, envelope ID and registered `deviceType` before accepting the typed payload. Reject mismatches, unsupported types or missing required fields without updating state or invoking a driver.

- Separate periodic acquisition from reporting. Per-machine typed state maps to an independent flat per-type telemetry message. Publish full snapshots on an independent schedule, periodic by default. Current invalid measurements are `null`, never zero, omitted, a quality field or a last-known value. Track validity and expiry internally; preserve known source time separately. When true age matters, require specific sampling evidence or treat freshness as unknown.
- Heartbeat `data` is `{"isPlcConnected":true}`. Configure Edge `Heartbeat.Interval` and Backend `Heartbeat.Timeout` separately (suggested 5000 and 15000 milliseconds). Measure timeout from local receipt of a valid heartbeat. A timeout means communication unknown, not a stopped machine. A connection does not establish live data.
- Use QoS 0, `Retain = false`, no Last Will, no offline delivery cache or replay. Keep collecting while disconnected; report latest state on recovery. Loss is possible for every class, including receipts. If loss is unacceptable, do not approve the flow without a different, explicitly verified reliability design. See [recovery](../cloud-edge/ownership.md#loss-of-connectivity-and-recovery).

### Shared Contracts

Both applications independently reference `src/Contracts/` via `ProjectReference`. Keep shared MQTT enums in `Enum/`, the envelope in `Mqtt/`, common messages in `Mqtt/Common/` and independent telemetry types in `Mqtt/<MachineType>/`. No application references, client, driver, ORM, business logic or internal state. Publish each app independently; a new library in Backend does not update deployed Edge instances.

### Commands and receipts

In addition to envelope identity and topic version, specify site binding, task ID, globally unique command ID, action, deadline and parameters with documented units. Require source, stage, time, validity and protocol correlation evidence for receipts. Short action IDs need device and session context. Reject retained, expired, unbound or unknown-version commands. QoS does not guarantee a single mechanical action.

## From prototype to persistence

Use memory and a fake clock offline. The registry owns bindings; the current view is rebuildable; history retains known source times and gaps. Atomically claim conflicting resources with task and pending-dispatch records. Never span MQTT or TCP waits with a database transaction. A pending record proves intent, not permission to replay. Reconcile after crashes; verify that contention, duplicate settlement or a late receipt cannot cause a second action or release.

## Document and verify before rollout

Follow [documentation approval and layout](../system-design/boundaries.md#project-documentation). Document controller methods and every contract type and field in XML, including units, null meanings and enum mappings. Use native .NET OpenAPI plus Scalar for supported new projects, development only by default. Maintain one concise `docs/mqtt.md` and one `docs/signalr.md` with topic/event, purpose, direction, trigger, fields (type, nullability, meaning, units) and full JSON samples. Describe common parts once. Follow existing language; default to English.

Only incompatible changes require a new major route, topic or Hub version. Check removals, renames, types, meanings, units and unknown enum names with old consumers; verify additive optional changes before retaining `v1`. Upgrade readers first. Test key contracts offline with independently specified raw JSON, inline for simple cases or shared fixtures for complex cross-project cases. Inspect casing, enums, timestamps, empty results, null versus zero/false, mixed releases and a mismatched D03 topic. A round trip through the same serializer cannot prove compatibility.
