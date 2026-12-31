# Start adding logging from one command

First use a simulated command to check the actual output on both ends, and add fields at the first point where correlation fails. Reuse the host logging framework; protocol objects must not depend on the logging implementation. Whoever observes a fact records it: the API records acceptance, the use case records criteria, the transaction owner records commit, the publisher distinguishes enqueue from publish, the consumer records receipt and rejection, the driver records writes and complete frames, and the receipt handler records matching and state transitions.

## Local handling and centralized exception handling

Catch exceptions locally only when you can recover, roll back, or clean up. When rethrowing, use `throw;` inside `catch` to preserve the original stack; empty `catch` blocks are prohibited. Let the entry point that ultimately handles the exception log one complete error entry, and check whether the host and components have already logged it. Individual layers may still log different business facts.

| Scenario | Who handles it |
|---|---|
| Unhandled exception in a REST request | The Backend global exception handler logs the exception and correlation ID and returns a sanitized error to the caller. Expected business rejections go through Result. |
| Transaction failure | The transaction owner rolls back or disposes the uncommitted transaction, preserving the original exception for propagation. Avoid printing the stack repeatedly at the data access layer, Service, and global handler. |
| MQTT or TCP disconnection | The corresponding connection service handles disconnection and recovery for the same session uniformly. Send and receive tasks report faults; avoid each starting its own reconnection. If it cannot be handled, pass it to the owning task boundary. |
| Unhandled exception in a background task | The Worker isolates the current work item or exits according to the host policy. If it continues to propagate to the host for logging, the Worker does not print it again. Normal cancellation requested by the host follows the shutdown flow. |

**Offline verification**: using a double, throw a connection exception inside a REST request's transaction, then assert that it rolled back, that the original throw site is traceable, that exactly one complete error entry was logged, and that the response contains no connection string or stack trace. Then simulate a background connection drop and check that it is handled and localized to the corresponding instance without an HTTP request.

## Keep waiting across recoverable disconnections

Applies when startup cannot connect temporarily, a connection drops at runtime, or a remote service is briefly unavailable. The host and Workers stay running. Clear the readiness of affected capabilities; tasks that depend on them wait asynchronously while other work continues as usual. For example, when MQTT is disconnected, local collection continues while the PLC connection is normal.

1. There is only one recovery flow per connection. Prefer the component's built-in automatic recovery; avoid wrapping a second parallel reconnection layer around it. Set a per-attempt timeout for the MQTT client and for actively connecting TCP endpoints. After each failure, wait asynchronously for a fixed `ReconnectIntervalSeconds` seconds before retrying; the interval does not grow with the number of attempts. Prefer the component's fixed-interval mode; if the connection service schedules retries, disable the component's automatic retry. A listener keeps listening and waits for the peer to reconnect. The number and duration of waits are never grounds for giving up recovery.
2. Log WARN immediately on the first disconnection. While waiting, keep emitting INFO at an independent logging interval, including cumulative wait duration, the latest reason, and the actual number of attempts (when applicable). Even if a listener has never received a connection, waiting logs must still be produced. Do not print the same exception stack on every repeated failure round.
3. After validating connection identity, session, and required subscriptions, log recovery once, end the current wait round, and wake the related tasks. Obtain fresh observations again. Unconfirmed control commands keep their original evidence and occupancy and are not automatically resent because of reconnection.
4. Connection attempts, delays, and readiness waits all honor host cancellation. On normal shutdown, cancel waits, stop reconnecting, and release resources. Errors that require manual correction, such as registry conflicts, must raise an explicit warning and isolate the related functionality, to avoid repeatedly connecting with a wrong configuration. Handle other unhandled exceptions as in the table above.

Set these per module. For new projects load `Mqtt` from `appsettings.json` and `Tcp` from [Config/TcpConfig.json](../device-integration/tcp.md). Existing deployments may keep both in `appsettings.json`. This merged view shows illustrative values, not a second source of TCP settings.

```json
{
  "Mqtt": {
    "ReconnectIntervalSeconds": 5,
    "WaitingLogIntervalSeconds": 30
  },
  "Tcp": {
    "ReconnectIntervalSeconds": 10,
    "WaitingLogIntervalSeconds": 60
  }
}
```

`MqttConfig` and `TcpConfig` bind these respectively. At startup, validate that the intervals in use are positive integers and within the range supported by the timer; changes take effect after restart. A TCP listener uses only the waiting-log interval. Log timing is independent of connection attempts, and the attempt count reflects attempts actually initiated.

The following example simulates MQTT reconnecting immediately for the first time, then failing after 6 seconds on each of the first six attempts and waiting 5 seconds after each. Use a monotonic clock to calculate wait durations; log fields follow the text format below.

```text
[2026-12-25 10:00:00.000] [WARN ] [Mqtt   ] [MqttConnectionService] Connection interrupted, starting to wait for recovery
[2026-12-25 10:00:30.000] [INFO ] [Mqtt   ] [MqttConnectionService] Waiting for recovery: 30 seconds elapsed, 3 attempts made, latest reason: connection timeout
[2026-12-25 10:01:00.000] [INFO ] [Mqtt   ] [MqttConnectionService] Waiting for recovery: 60 seconds elapsed, 6 attempts made, latest reason: connection timeout
[2026-12-25 10:01:12.000] [INFO ] [Mqtt   ] [MqttConnectionService] Connection and subscriptions restored; total wait 72 seconds
```

**Offline verification**: use a simulated connector and a controllable clock to cross two logging periods, and confirm that MQTT initiates connections at seconds 0, 11, 22, 33, 44, 55, and 66, with one waiting log at each of seconds 30 and 60 and independent collection continuing. Increase the TCP interval separately and restart, confirming that the MQTT interval is unchanged. Simulate connection recovery and confirm that waiting logs stop and subscriptions are not duplicated. Also test closing the host during a wait and confirm that no further attempts or error logs occur.

## Where to put logging helper code

Business entry points prefer injecting `ILogger<T>`; existing projects keep their existing framework. If host configuration can meet the need, do not add a utility. When there is genuinely reusable registration, formatting, context, or redaction logic, Backend or Edge uses `Utils/LogUtils.cs` directly at the end that needs it, alongside the other utility files. Split into directories only when several classes with independent responsibilities need grouping.

For example, at startup the host calls a registration extension that adds the instance name uniformly; the scheduling use case records its own rejection reason. Do not wrap all logging in `LogUtils.Info(string)`, and do not let utility classes query tasks, judge execution results, or store business audit data. Capture one scheduling rejection offline and check that the instance name, task number, and reason code are separately searchable and that sensitive fields are not output.

## Log structured records; align only the first three columns in text

Backend and Edge use the same text format. Business code passes original structured fields, and the host formats them with the logging component's output template. Square brackets and padding spaces are for display only.

```text
[2026-12-25 10:30:20.123] [INFO ] [Task   ] [TaskService] [TaskId=T37] Task created
[2026-12-25 10:30:21.045] [ERROR] [Tcp    ] [TcpConnectionService] [DeviceId=D023] Connection failed
[2026-12-25 10:30:22.006] [WARN ] [Machine] [ScraperStateService] [DeviceId=D1] Position measurement missing
[2026-12-25 10:30:23.000] [DEBUG] [System ] [Program] Configuration validation completed
```

- Align only the timestamp, level, and module. The UTC time format is `[yyyy-MM-dd HH:mm:ss.fff]`. Level labels `TRACE`, `DEBUG`, `INFO`, `WARN`, `ERROR`, and `CRIT` are 5 characters wide. Modules are fixed-width according to the longest label agreed by both ends, 7 in the examples. Pad short values with spaces before the closing right bracket.
- A short source class name follows the module, preferably extracted from the `ILogger<T>` category. Class names, device names, and identifiers are output at their original length without padding or truncation. Segments are separated by one space, and the message follows the last segment. Omit method names and line numbers in routine logs; the final exception handler preserves the stack.
- Choose correlation fields per event. Omit unrelated or missing identifiers entirely; do not output empty brackets or placeholder values. Offline, check that an ordinary task line has only `TaskId`, with no `TraceId` attached even if the host has request-tracking context. With no business identifier, write the message directly after the class name.

## Group by module directories; roll by file size

Each Backend and Edge instance uses its own working directory. The host maps log categories to fixed module directories, while business code keeps using `ILogger<T>`. Different levels within the same module are written to the same directory, with the level kept as a structured field. The path examples use UTC.

```text
logs/
  Mqtt/Mqtt_20261224153109.log
  Tcp/Tcp_20261224153109.log
  Tcp/Tcp_001_20261224153109.log
  Tcp/Tcp_20261224153227.log
  Machine/Machine_20261224153110.log
```

- File names end with `yyyyMMddHHmmss` captured when the new file is created and have the `.log` extension. When rolling within the same second or on restart encountering a duplicate name, prepend an incrementing sequence number before the timestamp; never overwrite existing content. Never construct directory names directly from topics, device input, or exception text.
- Configure a positive threshold in `appsettings.json`, for example `Logging:MaxFileSizeMiB`; it takes effect after restart. Each module is measured independently; after reaching the threshold, subsequent writes switch to a new file with a new timestamp. The timestamp is fixed only at file creation, avoiding a new file every second. When a component writes in whole records or batches, it may slightly exceed the threshold; record the actual maximum during acceptance.
- Prefer the host's or a second-party component's category filtering and file-rolling features. If you need to evaluate a third-party component, see [ZLogger's rolling file support](https://github.com/Cysharp/ZLogger#rollingfile). Its path selector expects a sequence number at the end, so by default it cannot directly satisfy the convention that the time comes last. Verify the actual file names when selecting, and adapt only the naming step if necessary. Do not manage file handles and concurrent rotation yourself in business code or LogUtils.
- Site staff manually archive or delete closed ordinary log files. Disable log-component policies that automatically delete files or rotate over them based on time, file count, or total size, and verify default values and external cleanup jobs. Per-file rolling does not limit total space usage; warn when disk space runs low and prompt manual action. Audit records are managed separately.

**Offline verification**: in a temporary directory, lower the test threshold, fix the time, and write TCP logs with distinct numbers consecutively, triggering at least two same-second rolls. Interleave one MQTT log and confirm its directory is separate. Advance the clock without reaching the threshold; writing should continue to the current file. Then trigger rolling and restart within the same second; after flushing, check the time suffixes, that nothing was overwritten, and that sequence numbers have neither gaps nor duplicates. Pre-place logs marked with historical dates, simulate more rolls than the component's default retention count, and confirm that the earliest file is still present and unchanged after restart.

## Retain queryable facts

The event itself determines which fields to log. Query tasks by `TaskId`, device observations by `DeviceId`, and connection issues by `SessionId` as needed. Add `MessageId` or `Attempt` when tracing a specific message or retry. Output `TraceId` only when specifically tracing a call chain. Pass correlation identifiers explicitly across queues and create a separate scope for each message, to avoid carrying the previous command number into unrelated telemetry.

Taking simulated command C42 as an example, select logs from both ends by site, instance, and time range, match `[CommandId=C42]` exactly, and check stages by UTC time. Record events and reasons; omit credentials, connection strings, and raw payloads. Logs roll by module and are cleaned up manually on site; audit records are managed separately.

```text
[2026-12-25 10:31:00.100] [INFO ] [Command] [CommandService] [TaskId=T37] [CommandId=C42] Backend enqueued
[2026-12-25 10:31:00.230] [INFO ] [Mqtt   ] [MqttSubscribeService] [CommandId=C42] [DeviceId=D1] Edge received command
[2026-12-25 10:31:00.350] [INFO ] [Tcp    ] [TcpSendService] [CommandId=C42] [DeviceId=D1] Local write completed
[2026-12-25 10:31:02.350] [WARN ] [Machine] [ScraperCommandService] [CommandId=C42] Waiting for action 17, only echo 16 observed
```

Here C42 identifies the command being awaited; the ownership of echo 16 is unknown. The last confirmed stage is still `WrittenLocally`, and neither PLC acceptance nor mechanical completion is confirmed.

The following is an `ILogger` call fragment, in the branch where the waiting window has ended and no confirmation matched; `observed` is a nullable observation value and does not imply that the echo belongs to the current command.

```csharp
logger.LogWarning(
    "{EventName} {Outcome} CommandId={CommandId} SessionId={SessionId} " +
    "Expected={Expected} Observed={Observed} ReasonCode={ReasonCode}",
    "Echo.Wait", "Unconfirmed", commandId, sessionId, expected, observed, "NoMatchingEcho");
```

State changes include the before and after states, reason code, and configuration version; feedback additionally records the source and receive time, quality, and frame number, and durations use the process's monotonic clock. Confirm that the output sink actually retains structured properties and scopes. Counterexample: a line saying “sent successfully” does not show whether the enqueue or the write succeeded.

## Harden according to risk

- Key commands, rejections, timeouts, and commit outcomes are not sampled; audit data is persisted separately. For heartbeats and repeated bad frames, record the first occurrence, count, and recovery by device and reason. Do not print the same exception repeatedly at every layer.
- Before temporarily capturing frames, validate authorization, device, channel, and deadline, then convert to HEX; set byte, rolling, and total limits, and close automatically on expiry. Note truncation and original length, and exclude tokens, private keys, and connection strings containing passwords.
- Persist locally per instance; centralized collection is asynchronous and bounded. Simulate two devices reporting at the same time and a central disconnection, and check that contexts do not mix, key records remain queryable, and collection does not block. As needed, monitor queue depth, age of the oldest message, pending confirmations, dropped count, and disk space.
