# Offline gates for Edge TCP changes

Choose rows for the affected paths. Use independent byte fixtures, a fake clock and a recording stream; never connect to equipment. Record the deployed protocol revision, session, expected bytes and observed state transitions. A round trip through the same encoder and decoder is not independent evidence.

| Inject | Require |
|---|---|
| Split every header/body/check boundary, then deliver two frames together | One reader; no early callback; each complete frame processed once. A partial EOF never crosses sessions. |
| Body-only vs total length, impossible or excessive count | Match the chosen convention; bound memory before waiting. No guessed alignment after a corrupt length. |
| Corrupt check followed by a good frame at a known boundary | By default one rejection, warning and successful next observation. No mutation for the rejection. Do not require a checksum on a protocol without one. |
| Valid short and long bodies | If compatibility is agreed, pad or trim only the body. A padded half-field cannot clear an alarm or confirm an action; the next frame remains intact. |
| Independent point table | Match `Size`, each offset and one `ReserveX` per reserved byte at offset X. Check byte and word order, scale, status masks, unrelated bits and reserve policy in both directions. |
| Big-endian speed `00 50` at 0.01 m/s per count, reversed order under the other setting, `00 00`, reserved `FF FF` | 0.8 m/s, 0.8 m/s, true zero, unavailable. A valid fault bit survives a missing speed. Wrong device or session never updates either snapshot. |
| Pause writer; event at 100, change to 120, periodic tick | In the default policy the event keeps 100; periodic samples 120 at dispatch. No mixed versions, interleaving, blocked state update, merged triggers or repeated pulse. |
| Fail a write; disconnect with old requests waiting | Notify event caller, skip failed tick, no retries or offline backlog. Preserve evidence, clear pending one-shot intent per protocol. No old writes after recovery. |
| Restore the link with a changed bit | Last value stays stale until fresh input. First valid frame establishes baseline, second can report an edge. No synthetic transition across the outage. |
| Heartbeat wrap, stuck counter, pure event silence | Distinguish progress from duplicates. Apply only agreed deadlines. One recovery owner, fixed client waits or continued listening, periodic wait logs and one recovery duration. |
| Toggle send/receive capture separately | Both off initially. Authorized captures share a TCP log; direction, original size and bounded HEX precede normalization. No secrets; expiry and rotation work. |

Block release for false feedback, cross-session writes or evidence loss. In T37/C42 a local D1 write with echo 16 instead of 17 stays `WrittenLocally`; verify no resend, D2 write or early occupancy release. Matching feedback proves acceptance only in this teaching contract. Report untested matrix rows explicitly; simulated bytes do not establish site timing, physical interlocks or mechanical completion.
