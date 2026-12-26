# Runtime: distinguish stuck business flow from lost evidence

For "intermittently slow, recovers after restart, no logs at the center", first choose a normal window at the same version and load for comparison. Group by instance and device, marking the first anomaly, peak, recovery, and restart; compare in segments after counter resets, and do not write correlation as root cause.

| Clue | Minimal check using existing records | Counterexample or next branch |
|---|---|---|
| Growing queue | Align enqueue and consume rates, depth, oldest message age, rejection and drop counts | If depth is stable but oldest age grows, check for a stuck single partition or starvation; merging display samples does not mean control receipts may be dropped |
| Command timeout | Break down local elapsed time for queueing, processing, writing, and waiting for feedback; check the age of the last valid control frame | A healthy heartbeat may still leave only an old control frame; first locate which segment is growing |
| Multiple devices slow at once | Align CPU, memory, free disk, thread-pool waits, connection pools, slow queries, and lock waits | In .NET, if GC pauses do not cover the anomaly window, do not attribute it to high memory alone; check shared dependencies |
| No consumption after disconnect | Compare loop exits, exceptions, cancellation, reconnect count, subscription restoration, and instance switches | Network recovery does not mean the consumer was rebuilt; distinguish duplicate starts from no consumer at all |
| Center missing events | Compare Edge local files, audit records, and collectors in the same window; check rolling, filtering, sampling, drops, disk, and upload delay | If the local side has them and the center does not, check the collection path first; absence on both sides does not prove no execution occurred |

Preserve sanitized excerpts, original lengths, and truncation flags; do not treat truncated content as a complete message. If existing material is insufficient, propose only a targeted collection plan requiring separate approval: devices, channels, time window, capacity, automatic cutoff, and owner; do not enable full frame capture or output credentials during diagnosis.

Report the earliest anomaly and contrary evidence. After a backlog clears, still confirm whether critical events were lost, whether expired controls were isolated, and whether unresolved commands were reconciled; do not recommend resuming based only on the queue returning to zero.
