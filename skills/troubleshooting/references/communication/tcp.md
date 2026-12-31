# Locate the first missing TCP fact

Use only existing authorized, sanitized records. Do not enable capture, reconnect, replay, send a probe or reset a command. Start with device binding, protocol revision, UTC window, session ID and which peer initiated the connection. Separate Edge–PLC loss from Backend–Edge loss.

| Symptom | Compare in order | Smallest next evidence if unclear |
|---|---|---|
| Connected but silent | Sender's actual trigger policy → last report or heartbeat progress → applicable deadline → loss and recovery timestamps | Agreed cadence or heartbeat rule. Event-only silence is not proof of failure. |
| Split or rejected frame | Read fragments → complete header → count coverage and limit → check variant and covered bytes → next known boundary | Existing rejection reason and original frame length for the same session. A read size alone is not a frame length. |
| Position became zero | Original body length → point offset and width → byte order, scale and sentinel → typed observation → snapshot validity | Original bytes for the affected field, not just a padded buffer. Absence cannot prove an observed zero. |
| Unexpected transition after recovery | Last valid sample → stale flag → new session's first valid baseline → second comparable frame | Session and sample versions. Do not reconstruct edges during the gap. |
| Missing or repeated send | Trigger kind → snapshot version → writer admission → local completion or error → correlated PLC feedback | Caller result and same-session echo. A periodic tick and an event can both fire; neither proves repeated mechanical action. |

Send and receive capture switches are independent and normally off. Look in the same TCP log for `SEND` and `RECV`, actual byte length and HEX before normalization. Account for rotation, expiry, redaction and capture limits. Missing logs do not prove non-delivery. A checksum failure is not by itself evidence of a particular cable or PLC defect.

Example: D1 shows `SEND` followed by a disconnect. Without a write result, report only the recorded send attempt. If T37/C42 has a confirmed local write but only echo 16 for expected 17, stop at `WrittenLocally`. Preserve occupancy and pending evidence; no resend or switch to D2. Escalate uncertain control feedback to the site owner while preserving authorized stop and monitoring paths.
