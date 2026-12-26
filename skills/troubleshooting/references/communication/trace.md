# Communication: check "sent" link by link

Find the same device, command, and session in existing sanitized records. First confirm the protocol version and the actual meaning of each stage, then start from the two adjacent ends closest to the gap. When the protocol has no such capability, state that it is unobservable; do not infer success or failure.

Choose the path by symptom. Trace a command along REST acceptance record → MQTT → Edge → TCP → receipt → Backend commit. When the current value and history disagree, first confirm whether that attribute is required to be retained and what the sampling rules are. By device, attribute, session, and sequence number, compare PLC frames, Edge observations, MQTT consumption, Backend in-memory snapshots, REST responses, and actually retained history. The absence of a current-state table or retained history does not mean the observation was never received. Use only existing sanitized material.

If the REST snapshot is updated but Unity still shows an old value, check Backend in-memory updates, SignalR push targets, authorized subscriptions after reconnection, and client application records by version for the same device and attribute. A completed server send does not prove the client displayed it.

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
