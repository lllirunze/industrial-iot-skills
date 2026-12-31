# Bidirectional TCP between Edge and PLC

## Select the connection and the data flow separately

For a new custom protocol, start with asynchronous .NET `TcpClient.ConnectAsync` (Edge client by default) or `TcpListener.AcceptTcpClientAsync` (Edge server), then `GetStream()`. Reuse an existing suitable driver or maintained industrial SDK first. Introduce a framework or pipelines only for demonstrated framing or load needs. Neither role determines who publishes first. In **each** direction independently, support the agreed periodic, event-driven or combined flow. Do not add a request to a passive collector.

Bind general transport settings from `Config/TcpConfig.json` to the TCP module at startup. This fictional example omits site-specific endpoints:

```json
{
  "Tcp": {
    "Role": "Client",
    "ReconnectIntervalSeconds": 5,
    "ConnectTimeoutSeconds": 3,
    "WaitingLogIntervalSeconds": 30,
    "EnableSendLog": false,
    "EnableReceiveLog": false
  }
}
```

Keep the endpoint, connection limits and logging switches here. Put protocol-specific cadence, heartbeat rules and byte order in the [machine configuration](plc-protocol.md). Validate both against the binding and activate changes on restart. These are team defaults, not TCP requirements. Existing projects may already supply equivalent settings.

## Route one stream

First confirm from the protocol who initiates the connection, frame boundaries, request/response behavior, and unsolicited reporting capability. The machine type determines business behavior, while the connection configuration determines whether TCP uses a client or server role. Each connection has only one read loop, so command handlers and collection tasks do not compete to read the same byte stream.

- **Downstream**. The MQTT adapter passes a validated message to the machine-type use case. The machine object verifies capability and state, the Protocol encodes according to the version, and the Driver performs the TCP write. Report this stage only after the local write completes; do not infer PLC acceptance from a successful send.
- **Upstream**. After the Driver receives bytes, it extracts complete frames according to the Protocol's framing rules. Pass independent observations to the machine-type object and publish them according to [message mapping](../messaging/receipts.md). Match responses to the original request using the machine, session, and protocol correlation fields; do not treat the next frame as the response to that command. When only polling is supported, the collection use case initiates read requests and reuses the same receive entry point.
- **Offline verification**. Split an unsolicited frame into two segments with a response immediately after the second segment. The first segment must produce no business event, and the remaining segments should each be parsed exactly once. If the protocol has no reliable correlation field, first confirm the allowed number of in-flight requests; do not guess which request feedback belongs to.

### Unified entry point of the TCP module

Other modules access TCP capabilities only through `Edge/Communication/Tcp/Interface/ITcpService.cs`. At Edge startup, bind `Service/TcpService.cs`; for offline tests, `Edge.Tests` injects a test double that implements the same contract. Business callers do not depend directly on internal services or the underlying connection.

- `TcpService` coordinates the connection, sending and receiving, and optional heartbeats. For polling, `Read` waits for the unified receive loop to dispatch a matching frame; it does not start a separate read loop. Unsolicited reports are dispatched from that same loop.
- `Send` passes encoded messages to the send service. A successful write proves only that the local write succeeded. Point-table encoding and decoding remain in the machine type's `Protocol/`.
- Replace `ITcpService` offline to verify that the same collection flow can use sample frames without opening a real connection. Check that callers do not inject `TcpSendService` or `TcpReceiveService` directly.

### How responsibilities are divided within a session

Split services under `Edge/Communication/Tcp/Service/` by responsibility. A connection is managed only by the connection service, and other services use the same session it provides. Splitting into classes does not require each class to start its own Worker.

| File | Responsibility |
|---|---|
| `TcpConnectionService.cs` | Connects or accepts connections according to the protocol role, assigns session identifiers, and manages disconnects and reconnects. Enable the new session only after the old session has exited. |
| `TcpReceiveService.cs` | Owns the read loop exclusively, assembles frames according to the frame boundaries provided by the machine type's protocol, and passes complete frames plus the session identifier to protocol processing. |
| `TcpSendService.cs` | Queues or serializes send requests for the same session so bytes from concurrent messages cannot interleave. Rejects pending send requests from old sessions. |
| `TcpHeartbeatService.cs` | Performs checks according to the agreed application-layer heartbeat only when the protocol defines one. Active heartbeats reuse the send entry point, and feedback is handed back through the unified receive entry point. The machine type's protocol defines the heartbeat format. |

On disconnect, stop sending, receiving, and heartbeats for the old session, discard partial frames, and retain the last evidence for pending commands for verification. Reconnection does not automatically resend unconfirmed commands. A heartbeat timeout means only that heartbeat feedback was not received on time; it does not imply that the machinery has stopped.

**Offline verification** Submit polling frames and protocol-permitted heartbeat frames concurrently over a simulated byte stream; check that written frames do not interleave and that only one read loop processes feedback. After disconnecting, switch to a new session and confirm that nothing in the old queue is written to the new connection. Switch to a protocol without heartbeats and confirm that no additional heartbeat traffic is generated.

## Find complete frames before interpreting data

TCP delivers bytes, not messages. Keep a buffer per session. Use the bound protocol's framing rules in the communication module; [business layouts](plc-protocol.md) exclude the header and check bytes.

1. Accumulate the minimum header. Verify any marker, read the length with the specified order and compute the total using checked arithmetic. Confirm whether the count includes the header, trailer or only the body. Reject impossible or over-limit lengths **before** allocation or waiting for more bytes. If boundaries cannot be recovered using the protocol's synchronization rule, end that session rather than guessing an offset.
2. Wait for the entire declared frame. Consume exactly that frame and loop over remaining bytes. For a headerless, genuinely fixed wire format, accumulate the agreed total (or use `ReadExactlyAsync`); never pad a short read. Discard unfinished bytes on EOF, cancellation or a session change.
3. Verify the prescribed check over the original covered bytes. Use an existing implementation for the specified variant; no check when the protocol defines none. By default discard a failed frame, rate-limit warnings and continue **at a known boundary**. Follow explicit protocol recovery rules instead where they differ. Never repair a checksum by normalizing the body first.
4. For valid frames, retain the session, source, arrival time and original length. Strip the envelope and hand off the body to the bound parser. Check source time, receive time, session, sequence and quality where available before updating state. Never let an earlier session's delayed callback mutate the current snapshot. If sending, do the reverse: encode the business body first, then add the length and integrity fields in TCP.

### Optional raw trace

Follow the [capture and rotation limits](../observability/events.md#harden-according-to-risk). Both switches default off and are independent. Only enable authorized, time- and size-bounded captures. Use one dedicated rolling TCP log for both directions, separate from application logs. Keep the host timestamp, severity and context. Include direction, actual frame byte count and HEX, for example `RECV [5 Bytes] 03 00 50 01 52`. Record a complete wire frame **before** stripping, padding or truncating; not each socket read. Mark redactions or capture truncation and keep the original length. Exclude secrets. A `SEND` trace is not a PLC receipt.

## Serialize writes without locking network I/O

Keep one complete outbound data object per device. Modules update their own fields through the owner. Hold the same short `lock` for related mutations and deep snapshot copies. Never hold it across encoding, logging, callbacks or I/O. Serialize requests through one session writer; a lock around individual field getters does not guarantee a coherent frame.

| Trigger | What to keep | On failure |
|---|---|---|
| Periodic | A tick; copy the latest state when its turn arrives | Skip this tick; wait for the next regular tick |
| Event | An independent snapshot at trigger time | Notify the caller; no transport retry |

Unless the contract overrides it, admit both triggers in arrival order, even milliseconds apart. Check the current session, target, authority, freshness, interlocks and one-shot validity immediately before writing. Do not duplicate a pulse just because two snapshots contain it. A write error can leave an unknown outcome; invalidate a potentially partial stream, preserve evidence and reconcile instead of replaying bytes.

## Session boundaries

- On loss, withdraw readiness, reject new sends, discard queued sends and partial bytes, and end the old loops. No offline queue or catch-up ticks. By default retain ordinary state but remove pending pulse and one-shot intent from future frames according to protocol; this does **not** send a reset or erase command evidence. Revalidate before normal traffic resumes.
- Keep the last observation for diagnostics, marked stale. Publish no fresh value from it. After reconnect, the first fresh observation establishes the comparison baseline; only subsequent comparable observations can produce edges. Never reconstruct missed transitions. Retain two independent snapshots, not two references to the same mutable object.
- Only use a heartbeat if agreed. For new designs prefer a counter wrapping to zero at the specified maximum; toggled bits, dedicated frames and report deadlines are alternatives. Check actual counter progress, not just repeated packets. A missed periodic or heartbeat deadline may require reconnect per protocol. Pure event traffic can remain silent indefinitely; distinguish field freshness from link health. A heartbeat does not refresh a position.
- Log loss immediately, elapsed waiting time at a fixed configurable interval independent of retries, then one recovery with duration. A client attempts immediately and repeats at fixed intervals after failures until canceled; a server keeps listening. No per-tick warning storm. See [waiting conventions](../observability/events.md).

- Manage pulses only when the protocol explicitly permits it. If v2 is registered after snapshot v1 has been written, the success of this write can clear only v1; the stale entry becomes pending verification. It must not be resent or treated as a successful stop.
- Run D1 and D2 in parallel offline: a D1 reconnect must not clear D2's wait table, and a wrong target must produce zero writes; a half-frame from before a disconnect and the second half from a new session must not combine into valid feedback.

### Typical failure example: recovering collection after an active TCP disconnect

Run the [two reconnect tests](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperReconnectTests.cs) in a [temporary copy of the scraper project](drivers.md#running-the-scraper-collection-flow-tests). The [send replay](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperSendTests.cs) separately demonstrates snapshot timing and queue disposal, not live concurrent writes.

```sh
dotnet test ./tests/Edge.Tests/Edge.Tests.csproj --filter FullyQualifiedName~ScraperReconnectTests
```

The [connection service](../../assets/scraper-collection/src/Edge/Communication/Tcp/Service/TcpConnectionService.cs) handles retries, timeouts, and waiting logs. The tests substitute memory streams and a simulated connect delegate for sockets and do not open network connections. The [test configuration](../../assets/scraper-collection/tests/Edge.Tests/appsettings.json) uses a 1-second retry interval, a 1-second waiting-log interval, and a 3-second per-connection timeout; these values are only for fast replay. Configure production projects according to the [disconnection waiting conventions](../observability/events.md), and keep only one reconnection entry point when the existing driver already provides recovery.

1. The old session reads a chain speed of 0.8 m/s; the connection drops after only `FF` of the next frame has been received. Close the old stream and discard the partial frame, retaining the last chain speed but marking it invalid.
2. The first reconnection attempt is immediate. The first two simulated connection attempts are refused; after each failure, the service waits for a fixed interval, and the third attempt succeeds. Waiting progress is logged independently, and the recovery log appears only once. The two failures are test inputs; the service has no attempt limit.
3. When the new connection is established, the old value remains invalid. After the new session reads `00 64`, the chain speed is updated to 1.0 m/s and the sample version changes from 1 to 2.
4. Another test cancels during the delay after the first failure and confirms that there is no second attempt and no recovery log.

In production integration, a single receive loop ends the old session, marks values invalid, and calls `Reconnect`. The supplied driver delegate handles cancellation, validates device identity, and cleans up failed connections; the caller is responsible for disposing the returned new session. The example verifies only offline recovery logic, not real handshakes, driver timeouts, or field devices.
