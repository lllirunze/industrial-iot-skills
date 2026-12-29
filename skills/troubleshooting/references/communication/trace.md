# Communication: check "sent" link by link

Find the same device, command, and session in existing sanitized records. First confirm the protocol version and the actual meaning of each stage, then start from the two adjacent ends closest to the gap. When the protocol has no such capability, state that it is unobservable; do not infer success or failure.

## Locate the first contract mismatch

Use the deployed OpenAPI description, `docs/mqtt.md` and `docs/signalr.md` as expectations, not incident evidence. The examples below are new-project defaults. For legacy contracts compare the actual field names, units, enum mappings and path versions. Obtain only sanitized, targeted excerpts; do not request credentials or complete production payloads.

| Symptom | Compare existing evidence |
|---|---|
| API returns 400 or an unexpected shape | Match the real HTTP status to `code` and correlate `traceId` with sanitized validation logs. A brief localized `message` and `data: null` are expected on failure. Check `Accept-Language` and fallback configuration, GET `list` query vs POST `page` JSON (`filter` nested, pagination and sorting flat), or whether a DELETE body was dropped between client, gateway and binder. Never repeat the mutation to check. |
| JSON parses but values differ | Compare the original JSON key, type and value with the bound object and mapped output at each boundary. Check camelCase, PascalCase enum names, unsupported new enum members, rounded long IDs, and omitted vs explicit `null`, `0`, `false` and `[]`. Compare field documentation for unit changes. Successful binding alone cannot prove semantic compatibility. |
| MQTT sample rejected | For `e2b/v1/telemetry/D03`, compare authenticated publisher, device binding, `deviceId: D03`, `deviceType: ShipLoader` and flat `data.position: 12.3` with the deployed Contracts builds at both ends. Check function and direction in the topic, not a body discriminator. Do not substitute another device or decoder on mismatch. |
| Edge online but data stale | Compare the Backend's last valid heartbeat **receive** time to the configured timeout (defaults: 5 s heartbeat, 15 s timeout). `data.isPlcConnected` reports the link only. Distinguish no heartbeat, link down, unavailable measurement (`position: null`) and valid zero. MQTT `timestamp` is creation time in UTC milliseconds, not sample time. Seek independent sample evidence if freshness matters. |
| REST current but Web or Unity stale | Check the chosen push policy, `/hubs/v1/realtime` connection, `SubscribeDevices` with `deviceIds`, authorization and membership after reconnect. Separate invocation result (`success`, `message`, `data`) from `ShipLoaderStateChanged` (`timestamp`, `data` with one full D03 state including identity and type). Compare send, receive, recovery and application order. Use versions only if supplied; timestamps alone cannot prove order. A completed send does not prove display. |

For example, a valid D03 publish with `position: 12.3` followed by an old display does not establish a Hub failure. If Backend adoption is unknown, the next evidence is the consumer's decode and adoption record for that `messageId`. Use `traceId` for the wider chain, not as a unique message or command ID. Sampling, publishing and pushing can run independently; do not expect equal counts. Check retention policy before inferring non-receipt from missing history.

## Trace control evidence

Follow REST acceptance → MQTT → Edge → TCP → receipt → Backend commit. With QoS 0 there is no PUBACK. A missing receipt leaves the Backend at its last evidenced stage, even when Edge records a later one.

| Existing evidence | Next read-only check | Cannot imply |
|---|---|---|
| API acceptance or local enqueue | Queue dequeue, expiry, client connection, and publish result; check available acknowledgements for the actual QoS | The broker received it or the peer processed it |
| Broker received the publish | Compare both ends' topics segment by segment; check case, leading slash, subscription acknowledgement, session recreation, retain flag, and raw data actually received at Edge | The target device permits execution |
| Edge received it | Local and target identity, mode, deadline, control ownership, rejection code, deduplication result, queue wait, selected handler | The PLC was written |
| Frame assembly or local TCP write | Distinguish bytes pending write from write completion; check length, encoding, unit, endianness, connection session, and write exceptions | The PLC received, accepted, or the mechanism acted |
| Feedback frame | Reassemble split and coalesced packets per the protocol, exclude residual frames from disconnects, and verify checksum fields, quality, freshness, action-number mapping, and rejection codes | Any echo proves mechanical completion |
| Valid completion feedback | Reporting, reason the Backend accepted or ignored it, transaction commit, and displayed version | It has been settled or the page has refreshed |

**Suspected duplicate after reconnection**: Count, separately, deliveries of the same intent, handler invocations, action writes, PLC acceptances, and mechanical completions. Compare session recreation, leftover old subscriptions, duplicate callbacks, retained messages, expiry checks, and deduplication records. A periodic frame is not a new start, and MQTT delivery guarantees do not mean the mechanism acts only once.

**Stop not confirmed**: Check the stop target and request version, the version captured by the send loop, write results, PLC recognition, and stop feedback after each mechanism's action. Clearing a pulse or reaching expiry does not prove the machine has stopped. When a short ID wraps around, the session changes, or multiple matches occur, keep it unconfirmed; ask electrical personnel to check the existing mode, interlocks, and diagnostic records, and do not repeatedly press buttons to verify.
