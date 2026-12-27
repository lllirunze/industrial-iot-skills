# Derive the contract from outcome semantics

First write one sentence of page copy, then ask, "Which record can prove it?" Record events instead of using a single `Success` to cover every stage.

| Evidence | At most what it can say | What is still missing |
|---|---|---|
| Backend task submission and pending-dispatch record | Accepted / queued | Publish result |
| Client or proxy confirmation per the agreement | Submitted to that stage | Evidence of processing at the target Edge |
| Edge local-write return | Written locally | Evidence of PLC acceptance |
| Valid acceptance receipt matching the current command | PLC accepted | Actual mechanism feedback |
| Valid fresh feedback satisfying this action's agreement | Action confirmed | Other mechanisms, whole-order settlement, and release conditions |

Omit the stage for protocols that have no acceptance receipt; it cannot be fabricated. A timeout means the outcome is pending reconciliation, not that execution definitely did not occur. For each transition, write down the prior state, event, guard, next state, side effects, and behavior on duplicates. Settle completion according to what was actually covered, not plans in place of facts.

## JSON field naming and enum encoding

In new projects, REST API, SignalR, and MQTT messages use lower camelCase `camelCase` for JSON field names, and enum values retain stable English spelling. For example, `{"deviceId":"D01","taskStatus":"Running"}`. The presentation layer handles human-readable, localized display names; do not transmit a separate localized name. Renaming code members must preserve compatibility with the external contract.

PLC messages are the exception: enum codes in new agreements are explicitly numbered with non-negative integers starting at `0`. The Edge machine-type protocol handles conversion, sending numeric codes rather than English or numeric strings. Existing point tables' encoding, field width, and byte order take precedence; do not default to four bytes just because the C# enum's underlying type is `int`.

## REST requests and asynchronous commands

**Business tasks are created by people by default.** In new projects, authorized control-room staff select the device, warehouse, and target parameters through REST and then submit the task; Backend validates and saves it. Do not generate tasks automatically through a background scheduling service by default. When a project explicitly requires automatic scheduling, design the task-creation rules separately; do not add an automatic task-creation entry point by default.

New interface paths follow `/api/{version}/{function}/{operation}`. Write versions as `v1`, `v2`; use a singular noun for the function (`device`, `task`), and lower camelCase for the operation. Use `create` for creation and the `batch` prefix for batch operations, for example `/api/v1/device/batchCreate`. By default, the path ends at the operation name; pass identifiers in query parameters or the request body, and append a path parameter at the end only when truly necessary. Do not rename published paths solely because of the new convention.

Choose HTTP methods for new APIs according to operation semantics. Use GET for details and ordinary lists, and DELETE for single-item deletion, with parameters in the query string. Use POST for creation and batch creation, PUT for full updates and batch full updates, and POST for complex queries, batch deletion, and machine action requests, with parameters in the JSON request body. Batch deletion must not rely on a DELETE request body. Queries must not trigger machinery actions, whether they use GET or POST. The HTTP method itself does not guarantee that a mechanical action occurs only once.

Ordinary lists and paginated queries share `list`; do not define a separate `page` route. A request without pagination parameters queries an ordinary list. For pagination, pass both `pageindex` and `pagesize` in the Query string. Page numbers start at 1, so, for example, `/api/v1/device/list?pageindex=1&pagesize=20` queries the first page. If `pageindex` is less than 1, return HTTP 400. Both query parameters are all lowercase; this does not change the lower camelCase rule for JSON fields.

Regardless of whether pagination is used, the `data` in a `list` response is an object such as `{ "total": 0, "items": [] }`, not a raw array. `total` is the total number of matching records within the authorized scope and satisfying the filters, not the number of records on the current page. `items` returns the current page, or all matching records when no pagination is used, and returns an empty array when there are no records.

New projects use `Result<T>` uniformly for REST API JSON responses, with `code`, `message`, and `data`. Preserve the real HTTP status code; do not wrap every failure in HTTP 200. Return 200 for a successful query, 202 when an asynchronous command is accepted, and 404 when a resource does not exist. Do not attach JSON to a 204 response, which has no response body. Existing APIs keep their published contracts; do not apply the REST wrapper to SignalR or MQTT.

The following paths are examples; prefer existing project interfaces. Front-end or Unity clients submit business intent through `POST /api/v1/device/submitCommand`; the request body must explicitly specify `deviceId`. After confirming acceptance and committing the command record, Backend may return [HTTP 202 Accepted](https://www.rfc-editor.org/rfc/rfc9110.html#section-15.3.3), the command number, and a status query URL. Mark the command as queued only after the pending-dispatch record has been committed. After the HTTP request completes, the messaging pipeline advances the state; database transactions do not span waits on MQTT or TCP.

For example, `GET /api/v1/command/detail?commandId=C42` returns only evidence Backend already has. If D1's local-write receipt has been committed, action 17 is expected, and only echo 16 has been observed, return `WrittenLocally`; acceptance is still unconfirmed. If the write appears only in Edge local logs, Backend must not advance the stage on its own.

## Backend pushes changes to clients

Use REST to fetch the initial snapshot and history, and SignalR to deliver device state and command progress. Define the visibility scope, version, and content of events per device or command. Pushes carry the data needed for rendering, so clients do not issue a GET every time they receive a notification. Existing interfaces keep their original names.

After establishing a subscription, the client reads a snapshot once, buffers events received during that window, and applies only versions newer than the version already held for the same object. After reconnecting, it reauthorizes, resubscribes, and reconciles the snapshot. Use a history query when complete history is required. Successfully sending a push does not prove that the client displayed it or advance the command stage.

## MQTT message contract between Backend and Edge

New projects use `{direction}/{version}/{function}[/{deviceId}]` by default, ordered by direction, contract major version, business function, and device. Existing projects keep their original contracts; do not change live topics solely because of naming preferences.

- `e2b` means Edge publishes to Backend, and `b2e` means Backend publishes to Edge. Write versions as `v1`, `v2`, not as application versions.
- The function is one lowercase English word. Each direction, version, and function fixes one level structure; a publisher must not omit the ID ad hoc. Put command IDs, task IDs, and similar identifiers in the payload.
- Single-machine observations, commands, and receipts must include the device ID, preserving the device registry's capitalization, with a non-empty value that contains no `/`, `+`, or `#`. Only functions explicitly not tied to a single machine use three segments, with no trailing slash. Always reject commands with no target; do not interpret them as broadcasts.

The following are examples; a read-only first version needs only the first row:

| Topic | Publisher → subscriber | Consumer responsibility |
|---|---|---|
| `e2b/v1/telemetry/D01` | Edge → Backend | Verify the source, unit, quality, and sampling order, and update the twin state |
| `b2e/v1/command/D01` | Backend → designated Edge | Validate authorization, target, and timeliness, then hand off to the use case |
| `e2b/v1/receipt/D01` | Edge → Backend | Correlate evidence by device and command; advance only confirmed stages |
| `b2e/v1/notice` | Backend → Edge instances authorized to subscribe | Public non-control notifications that do not trigger device actions |

Disable anonymous access. Assign Backend and each Edge separate accounts, unique client IDs and least-privilege topic rules. Decide QoS, session lifetime, persistence and expiry per message class from acceptable loss, duplication and delay; no blanket preset. Control commands must not be retained, queued for offline delivery or automatically replayed. Reject control enablement if these properties cannot be demonstrated.

Use UTC for storage, messages and logs. Keep the original device timestamp and its time basis alongside the receive time. Use site time only for display. Check host synchronization against a site-approved source and flag unknown offsets rather than guessing event order.

Within its authorization scope, Backend may subscribe to `e2b/v1/telemetry/+` to aggregate observations. D01's Edge subscribes to exactly `b2e/v1/command/D01`, not to `b2e/v1/command/+`. An ordinary subscription can deliver a message to multiple matching subscribers; a shared subscription distributes messages by group and cannot select the executor by device binding. See [MQTT 5.0 §4.8](https://docs.oasis-open.org/mqtt/mqtt/v5.0/os/mqtt-v5.0-os.html).

The direction prefix does not prove identity. The broker restricts publishing and subscribing by authenticated identity, and the receiving side verifies the topic, payload, and site-and-device binding. When multiple sites share the same topic namespace, device IDs must be unique within that namespace; if each site has a D01, first isolate the topic namespaces or agree on globally unique IDs — do not rely solely on a site field in the payload to isolate routing.

### Do we need separate Contracts?

First agree on the topic, direction, version, JSON fields, units, missing-data semantics, and examples. Validate serialization and parsing on both sides with the same sample in the first version. Each side maps messages to local objects; avoid serializing machine-type objects or database entities directly.

When two .NET projects repeatedly maintain the same MQTT message types or topic-construction logic, extract `src/Contracts/`, referenced unidirectionally by both sides. Include only stable message types, wire codes, and topic definitions; exclude MQTT clients, PLC point tables, and business implementations. Even with shared types, verify that instances of different versions can interoperate.

### Commands and receipts

A command carries the version, site, target, task ID, global command ID, action, deadline, and parameters with units; a receipt also requires source, stage, time, quality, and protocol correlation information. Short action IDs must be combined with the device and session and cannot serve as unique keys across restarts. Disable retained messages for one-shot commands, and separately check offline backlog, duplicates, and expiry. QoS does not guarantee that a mechanical action occurs only once. When upgrading, support reading the old format first, then switch machines one at a time; never guess at or execute an unknown major version.

## From prototype to persistence

- Offline prototypes use memory and a fake clock to demonstrate ordering; state that state is lost on restart. Validate the following boundaries before connecting real writes.
- The device registry owns bindings, the current view can be rebuilt, history retains source time and gaps, and the task store owns commands and occupancy. Make an atomic claim on the resource that actually conflicts; a failed contender must not produce a pending-dispatch record.
- When reliable publishing is required, commit the task, resource, and pending-dispatch record in the same transaction. Publishing and physical actions are not inside the transaction. If the process crashes after write-out, reconcile first rather than blindly retransmitting. Consumption deduplication, conditional version updates, and settlement unique keys each protect their own side effects.
- Rate-limit offline retransmission and specify buffer capacity and which records are dropped. During acceptance, simulate submission without publishing, write-out without recording, and a late old receipt; none of these may cause a duplicate action or an erroneous release.
