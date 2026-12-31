# Compose machine types, PLC protocols, and drivers through configuration

First confirm the intersection of the registry and actual capabilities, then assemble the modules according to the machine type and protocol version. `Edge/Communication/Tcp/` encapsulates connections, communication libraries, and raw reads and writes; `Edge/Machines/<MachineType>/Protocol/` encapsulates PLC point tables, field conversion, and handshake mapping; `Machines` encapsulates machine behavior. When the point table is very small, a single decoder class is enough; there is no need to create a separate project for each layer. If a new machine type can only prove receipt while an older machine type can prove completion, reconfirm the business contract first. For unknown models, expose diagnostics only; do not fall back to a default write driver.

By default, one Backend connects to multiple Edge instances, and each instance is bound to one machine. Configure the edge identity, device, stockpile, connection, client credentials, and local directory separately. Each instance exclusively owns its read/write loop, queues, wait table, counters, and caches. Before switching writers, isolate the old instance; different client IDs cannot guarantee single-writer behavior.

## How the same Edge runs different machine types

Deploy the same Edge distribution and have each instance use its own `appsettings.json` and the business configuration for the corresponding machine type. At startup, validate the machine type in the base configuration, then read the dedicated file through the mapping—for example, `Scraper` maps to `Config/ScraperConfig.json`. Changes to either file take effect only after a restart and successful validation. The following is a fictional base configuration excerpt; the keys and values are defined by project convention.

```json
{
  "Edge": {
    "EdgeId": "E01",
    "DeviceId": "D01",
    "MachineType": "Scraper",
    "Protocol": "ScraperV1",
    "Driver": "SimulatorV1"
  }
}
```

| EdgeId / DeviceId | MachineType | Protocol / Driver | Object responsible for interpreting observations | Offline acceptance sample |
|---|---|---|---|---|
| E01 / D01 | Scraper | ScraperV1 / SimulatorV1 | ScraperMachine (scraper) | Chain speed 0.8 m/s |
| E02 / D02 | Discharger | DischargerV1 / SimulatorV1 | DischargerMachine (discharger) | Throwing-wheel speed 600 rpm |
| E03 / D03 | ShipLoader | ShipLoaderV1 / SimulatorV1 | ShipLoaderMachine (ship loader) | Boom extension length 12.3 m |

1. In `Program.cs`, read the `Edge` configuration section and bind it to a strongly typed object. Validate required fields and check the allowed combination of instance, device, machine type, point table version, and driver against an independent registry. Instance identity is used only for binding; never infer the machine type from the device ID. Changes to the above identity, binding, machine type, protocol, or driver must take effect only after a restart and revalidation of the composition; do not hot-switch the target while running.
2. Select the point table and decoding rules by `Protocol`, the underlying communication implementation by `Driver`, and the business object by `MachineType`. The point table version and the MQTT message version evolve independently. When the PLC field layout changes but the physical meaning stays the same, reuse the machine-type class and the MQTT mapping.
3. Workers only coordinate collection and reporting. Different machine types collaborate through shared observation behavior; capabilities unique to a machine type stay in its own module. Do not duplicate machine-type branches in the Worker, MQTT callbacks, and Backend. For an unknown machine type, point table, driver, or binding conflict, identify the field and refuse to assemble the affected business functionality; do not default to the first machine. Keep independent diagnostics, existing monitoring, and authorized stop paths.

### Use a Factory to select the machine type and DI to create objects

When building a multi-machine-type Edge, register the machine type names and implementation classes in `Program.cs`, and have `Factory/MachineFactory.cs` verify the instance binding and select the machine type. The .NET dependency injection (DI) container creates objects, passes constructor arguments, and releases resources. When there is only one fixed implementation and no configuration-based selection is needed, register it directly at startup.

Using E01 as an example, register the following mappings in [Program.cs](../../assets/edge-factory/Program.cs) at startup. No machine instances have been created yet at registration time.

```csharp
services.AddSingleton(config);
services.AddKeyedSingleton<IMachine, ScraperMachine>("Scraper");
services.AddKeyedSingleton<IMachine, DischargerMachine>("Discharger");
services.AddKeyedSingleton<IMachine, ShipLoaderMachine>("ShipLoader");
services.AddSingleton<MachineFactory>();
```

At startup, the Host calls `StartAsync` on the initialization service, which executes `factory.Create()`. [MachineFactory.cs](../../assets/edge-factory/Factory/MachineFactory.cs) first verifies the independent registry and executes the following line only after every field matches.

```csharp
return services.GetRequiredKeyedService<IMachine>(config.MachineType);
```

When the configuration value is `Scraper`, the container resolves `ScraperMachine` and passes the registered `EdgeConfig` to its constructor. The example's singleton scope is one device within one process. Only the factory resolves the machine type by name. The production host reuses the existing container and passes the selected object to the Worker; it does not create another container in service registration or the collection loop.

**Offline run** Copy the entire `assets/edge-factory/` directory containing the [example project](../../assets/edge-factory/EdgeFactory.csproj) to a temporary directory outside the skill package, enter the copy, and run `dotnet run`. Use a full .NET 8 or 10 SDK; the example uses DI through the shared framework, so no web service needs to be started. The output should be `E01 → D01 scraper (ScraperV1)`.

- Change only `MachineType` in [appsettings.json](../../assets/edge-factory/appsettings.json) to `Discharger` and run again. It should report `Edge:MachineType does not match the registry` and exit with code 1.
- Then update all five configuration values to match the E02 row in the table and run again. The output should be `E02 → D02 discharger (DischargerV1)`. When adding a machine type, add the implementation class, registration, registry entry, and tests; keep the factory's generic verification logic unchanged.
### How the Host manages startup and shutdown

`Program.cs` reads the configuration and registers `services.AddHostedService<EdgeInitializer>();`. The Host calls `StartAsync` and `StopAsync` on [EdgeInitializer.cs](../../assets/edge-factory/Startup/EdgeInitializer.cs). The example checks only the protocol and driver keys and uses [SimulatedLinks.cs](../../assets/edge-factory/Startup/SimulatedLinks.cs) to simulate communication readiness. The output illustrates the branches; it does not create real connections.

| Run in the example copy | Expected behavior |
|---|---|
| `dotnet run` | Simulates collection and reporting once each, then stops |
| `dotnet run -- --mqtt-offline` | Keeps local simulated collection, skips reporting, then stops |
| `dotnet run -- --tcp-offline` | Keeps diagnostics, skips simulated collection and reporting, then stops |

An example run that exits after one round is for offline acceptance only. A production project stays running through temporary disconnections and handles them as described in [continuous waiting and recovery logging](../observability/events.md). Organize the flow in the following order: give independent periodic tasks to Workers and let the communication module manage sending and receiving. Coordinate services through explicit readiness states; do not rely on registration order or fixed delays.

```text
Startup → Read configuration → Register dependencies → Verify against the registry and assemble → Initialize communication → Enable tasks according to dependencies
Shutdown → Stop accepting new tasks → Cancel loops and wait for in-flight work to exit → Close connections → Dispose the container
Restart → Revalidate configuration and identity → Establish a new session → Check pending records and new feedback → Reassess readiness
```

- Startup checks should have timeouts and cancellation paths. If an exception is thrown midway through startup, the initializer is responsible for cleaning up resources already acquired; it must not rely solely on normal shutdown callbacks. Losing the connection at runtime must withdraw the related readiness state. Restoring the connection does not mean that business data is already refreshed.
- The real host uses `await host.RunAsync();` in place of the consecutive start and stop calls in the example. Preserve the necessary monitoring and authorized stop paths during shutdown. Pending commands retain their last evidence and occupancy; a restart does not automatically resend them.

The following offline snippet demonstrates collection and reporting in the same cycle, sending a complete snapshot each round; the project must provide the collection interface and protocol implementation. If reporting has its own cycle, the collection side only updates the snapshot, and a ReportWorker reads and publishes it periodically; see [background task responsibilities](../engineering/implementation.md).

```csharp
// In the polling example, Read obtains matching frames through the connection's unified receive entry point.
var frame = await tcpService.Read(protocol.ReadPlan, cancellationToken);
var sample = protocol.Decode(frame);
var snapshot = machine.Observe(sample);
await publisher.Publish(snapshot, cancellationToken);
```

Different business rules are allowed through the same observation entry point. For example, the ship loader object maintains the last valid boom extension length, while the discharger object maintains the throwing-wheel speed. Each object accepts only observations that match its own machine and properties, avoiding one large class with nullable fields for every machine type. Pure byte conversion can still be implemented as functions.

### How the three machine types reuse code

The `IMachine` in the offline assembly example declares only the `Describe()` needed for the demonstration. When the actual collection flow needs to handle observations uniformly, add the semantically consistent `Observe` capability to the interface. Workers call the assembled machine-type objects, and each machine type interprets its own properties.

| Implementation | Example observation maintained by this machine type | Unit |
|---|---|---|
| `ScraperMachine` | Chain speed | m/s |
| `DischargerMachine` | Throwing-wheel speed | rpm |
| `ShipLoaderMachine` | Boom extension length | m |

For example, when all three machine types validate the observation source by the same rules, reuse the existing binding validation component and pass it to the machine types that need it through their constructors. The component validates device ownership, while each machine type updates its own properties. If the component holds binding information, each instance must hold its own. Avoid adding boom-specific methods to the common interface and thereby forcing other machine types to provide empty implementations.

Feed the three samples from the table above separately offline to verify their respective values and units. Then change the device ID and verify that all three machine types reject observations for the wrong target and leave the original snapshot unchanged.

### How to choose a data source for offline debugging

- **Daily development** uses in-memory samples. When verifying business rules, pass in observations directly; when verifying decoding, start from simulated frames. Both approaches reuse the project's machine-type objects and require no PLC, message broker, or database.
- **Protocol integration** prefers an existing PLC simulator that supports the target protocol and point table, with Edge performing read-only collection through the normal TCP driver in an isolated test environment. If the simulator does not support site-specific custom frames, first replay fixed frames and note which communication behavior remains uncovered; there is no need to build a full custom simulation platform.
- **On-site validation** is left until the equipment is ready and authorization has been obtained. The site team then verifies the real points, scaling factors, and sampling timing. A successful simulation only shows that the covered samples behave as expected.

**Edge tests are organized first by machine type into directories, then by business flow into test classes.** Use the production module's machine type names in a separate test project. Name test classes and files `<MachineType><BusinessFlow>Tests`, and keep machine-type-specific samples and test doubles in the same directory. Create files only for the machine types and flows that the project actually uses.

```text
tests/Edge.Tests/
├── Edge.Tests.csproj
└── Machines/
    ├── Scraper/
    │   ├── ScraperCollectionTests.cs
    │   └── ScraperMock.cs             Create only when multiple tests reuse the construction logic
    ├── Discharger/
    │   └── DischargerCollectionTests.cs
    └── ShipLoader/
        └── ShipLoaderCollectionTests.cs
```

For example, `ScraperCollectionTests` covers the path from simulated messages through to the chain-speed snapshot. When adding a scraper alarm flow, add `ScraperAlarmTests.cs` to the same directory. If the collection flow is internally split into parsing classes or services, the test files do not need to be split accordingly.

`Edge.Tests` references `Edge` and reuses the production protocol parsing and machine-type code. Do not create a `Mock/` folder under `Edge` or add a reverse reference to the test project. The `SimulatorV1` above is only for an independent instructional example. Integration with an external PLC simulator still uses the normal TCP driver. For acceptance, publish Edge separately and inspect the project references, compilation inputs, and publish directory to confirm that no test assemblies, simulation source code, or sample files are included.

**How simulated data is represented is determined by the project.** Favor ease of maintenance and repeatable verification; do not mandate a single format. For example, the scraper payload can be written directly in a test as `byte[] payload = { 0x00, 0x50 };`, or read from a JSON sample `{"DeviceId":"D01","PayloadHex":"0050"}` in the test project and reconstructed with `Convert.FromHexString`. Choose one approach as needed and avoid maintaining the same data in both code and a file. Wherever the sample comes from, verify it with the snapshot assertions in the table below.

**Read-only replay example.** The table below uses fictional instructional frames for reference when writing project tests. The device ID comes from the test input, and the payload contains only one big-endian unsigned 16-bit integer, with each unit representing 0.01 m/s. Using the same E01-to-D01 binding from the table above, perform the following steps in order.

| Input | Processing | Acceptance assertion |
| --- | --- | --- |
| D01, payload `00 50` | `ScraperV1` decodes it to 80 and, after conversion, passes it to `ScraperMachine.Observe` | `GetSnapshot()` returns D01 with a chain speed of 0.8 m/s and valid quality. Record the version number. |
| D02, payload `00 64` | Reject the observation as not belonging to this machine | D01's chain speed remains 0.8 m/s and the version number is unchanged. |

These assertions belong to collection tests. The `edge-factory` assembly example above does not implement frame decoding or snapshot updates.

### Running the scraper collection flow tests

Copy the entire `assets/scraper-collection/` directory containing the [test project](../../assets/scraper-collection/tests/Edge.Tests/Edge.Tests.csproj) to a location outside the skill package, then enter the copy's root directory. Use the .NET 8 or 10 SDK; the first restore requires a NuGet package source or cache.

```sh
dotnet test ./tests/Edge.Tests/Edge.Tests.csproj
```

The full project should pass five tests; [ScraperCollectionTests](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperCollectionTests.cs) contains three basic collection tests. The tests construct payloads directly, invoke the machine type's protocol decoding through `Observe`, and then read the snapshot. In addition to the two cases in the table above, verify that `00 00` is a valid zero value and that an empty payload indicates a missing measurement. The example demonstrates only single-threaded in-memory collection; it does not cover TCP packet splitting, device identity authentication, concurrent reads and writes, or a real point table.

Use the same assertion approach for other machine types, preparing inputs according to their own protocols; do not apply the scraper scaling factor to them. The table below gives offline acceptance samples; only the scraper has complete code. For each instance, first read a valid value, then submit an observation for another device, and finally submit a missing-measurement sample for the current machine.

| Instance | Valid snapshot | Wrong-device input | Missing measurement for the current machine |
| --- | --- | --- | --- |
| D01 scraper | Chain speed 0.8 m/s | After D02 input, value and version remain unchanged | Current chain speed unknown |
| D02 discharger | Throwing-wheel speed 600 rpm | After D03 input, value and version remain unchanged | Current speed unknown |
| D03 ship loader | Boom extension 12.3 m | After D01 input, value and version remain unchanged | Current extension length unknown |

When running the three instances simultaneously, submit an observation to only one instance at a time; the snapshots and versions of the other two instances must remain unchanged.

### Typical failure example: recovering collection after an active TCP disconnect

The [two reconnect tests](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperReconnectTests.cs) can be run independently in the same copy.

```sh
dotnet test ./tests/Edge.Tests/Edge.Tests.csproj --filter FullyQualifiedName~ScraperReconnectTests
```

The [connection service](../../assets/scraper-collection/src/Edge/Communication/Tcp/Service/TcpConnectionService.cs) handles retries, timeouts, and waiting logs. The tests substitute memory streams and a simulated connect delegate for sockets and do not open network connections. The [test configuration](../../assets/scraper-collection/tests/Edge.Tests/appsettings.json) uses a 1-second retry interval, a 1-second waiting-log interval, and a 3-second per-connection timeout; these values are only for fast replay. Configure production projects according to the [disconnection waiting conventions](../observability/events.md), and keep only one reconnection entry point when the existing driver already provides recovery.

1. The old session reads a chain speed of 0.8 m/s; the connection drops after only `FF` of the next frame has been received. Close the old stream and discard the partial frame, retaining the last chain speed but marking it invalid.
2. The first reconnection attempt is immediate. The first two simulated connection attempts are refused; after each failure, the service waits for a fixed interval, and the third attempt succeeds. Waiting progress is logged independently, and the recovery log appears only once. The two failures are test inputs; the service has no attempt limit.
3. When the new connection is established, the old value remains invalid. After the new session reads `00 64`, the chain speed is updated to 1.0 m/s and the sample version changes from 1 to 2.
4. Another test cancels during the delay after the first failure and confirms that there is no second attempt and no recovery log.

In production integration, a single receive loop ends the old session, marks values invalid, and calls `Reconnect`. The supplied driver delegate handles cancellation, validates device identity, and cleans up failed connections; the caller is responsible for disposing the returned new session. The example verifies only offline recovery logic, not real handshakes, driver timeouts, or field devices.

### How to split scraper responsibilities

The offline factory example shows only machine-type selection. When integrating real-time observations, organize `Edge/Machines/Scraper/` as shown in the table below.

| File | Responsibility |
|---|---|
| `ScraperMachine.cs` | Machine-type entry point. Verifies observation ownership, invokes state updates and rule evaluation, and exposes a read-only snapshot |
| `Model/ScraperState.cs` | Stores real-time values such as position, chain speed, quality, and sampling time. Keep simple checks that depend only on its own fields here, such as whether a valid chain speed exists |
| `Config/ScraperConfig.cs` | Defines machine-type-specific parameters, such as the display precision for chain speed. Bound and validated at startup; observations do not write to it at runtime |
| `Rule/ScraperRunningRule.cs` | Extract running-state evaluation when it involves multiple conditions and needs independent tests. It receives a state snapshot and the necessary parameters, returns the evaluation result, and lets the Machine handle state updates centrally |

Maintain each evaluation in one place only. Simple checks do not need a separate Rule class. Point-table field offsets and scaling factors still belong in `Protocol/`. For offline verification, change only the display precision; the raw chain speed and running-state evaluation should remain unchanged. Unit-test complex rules by passing a snapshot directly, without starting communication.

### How the scraper holds state

- At startup, `MachineFactory` obtains the singleton `ScraperMachine` for this instance from the DI container using the validated binding. The machine creates and privately owns the state defined in `Model/ScraperState.cs`. The initial position is unknown and must not default to 0 meters.
- Submit observations only through `Observe`. On update, publish the position, speed, quality, sampling time, and version number together for a single version. When reading, call `GetSnapshot()` to obtain an immutable snapshot, then read the required fields from that snapshot. Internal collections must also be immutable or copied so callers cannot modify the original state.
- Background collection, reporting, and alarms share the assembled machine-type object. TCP reconnection replaces only the communication session. When the host shuts down, the container disposes the disposable services it created; in-memory-only state ends with the object, and Workers do not destroy shared instances themselves.

**Offline verification** Two consumers first read the same version of D01. After a new observation is submitted, the old snapshot contents must remain unchanged, and the new snapshot must fully reflect the new version. When a D02 observation is sent to D01, D01's version and values remain unchanged.

**Verify the scope of changes**

- Run the same distribution with the three configurations in the table and their matching samples, and assert that in each case only the corresponding object receives the observation and that the snapshot carries the correct device, property, unit, and value. When the D02 sample is sent to D01, D01's state remains unchanged.
- Add another scraper by adding only a registry entry and an independent instance configuration. When adding an unsupported machine type, add the machine-type class, startup mapping, and sample tests. For point-table changes, change only the owning machine type's `Protocol/` and sample tests; for communication library changes, change `Communication/Tcp/`; for reporting semantics changes, adjust the message contract.
- Misconfigure E01's machine type as the known `Discharger`; even though that class exists, it must be rejected because it does not match the registry. Then test an unknown protocol key and the known but incompatible `Scraper` + `ShipLoaderV1` pair; neither may create a business collection loop.

## Each machine type maintains its own PLC protocol

For example, the configuration key `ScraperV1` maps to `Edge/Machines/Scraper/Protocol/ScraperProtocolV1.cs`. When adding an incompatible point-table version for the same machine type, add `ScraperProtocolV2.cs` to that directory and update the startup mapping accordingly. Preserve the existing configuration key and do not let other machine types reference the scraper's point table directly.

TCP drivers handle connections and byte-level sending and receiving. Protocol implementations convert raw fields into observations with units, and business objects receive only observations. Offline, represent the same position with samples from two versions that use different byte orders and verify that both decode to the same result; the TCP driver and business logic do not need an additional version branch.

## Define a field before implementing conversion

Verify model, version, direction, offset, bit order, width, signedness, endianness, unit, scaling factor, rounding, range, invalid code, source, freshness, and confirmation conditions. For control bits, also verify level or pulse, who resets them, and the semantics of repetition.

Fictional sample: The upstream position field is a two-byte big-endian unsigned integer with 0.1 m per count; `FFFF` is invalid. First validate the complete frame, then pass this field to the decoder; callers must still validate the site range and quality.

```csharp
public static class PositionCodec
{
    public static decimal? DecodeMeasuredPositionM(System.ReadOnlySpan<byte> field)
    {
        if (field.Length != 2)
        {
            return null;
        }

        ushort raw = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(field);
        // Zero meters is a valid position; only the protocol's reserved code means this field is unavailable.
        return raw == ushort.MaxValue ? null : raw / 10m;
    }
}
```

Check against independent byte samples: `00 7B` → 12.3 m, `00 00` → 0 m, and `FF FF` or a one-byte-short field → missing measurement, with the calling code recording the reason in each case. Round-trip tests alone may let both ends share the same mistake. For downstream data, scale only once in the corresponding machine type's protocol implementation. When no rounding is specified for 12.34 m, reject it; do not truncate or clamp the value.

## Fixed-length packets: separate receive and send layouts

For new fixed layouts, prefer `LayoutKind.Explicit` with `Size` and `FieldOffset` from the point table. Keep `ReceivePacket`, `ReceiveParser`, `SendPacket` and `SendBuilder` in separate files under the machine type's `Protocol/` when both directions are needed. Do not expose wire structs as business models or add sending to a passive collector. Use manual parsing for variable-length fields; preserve working implementations.

Offline example: a three-byte observation carries a one-byte device ID and the big-endian position above. A two-byte read request uses a different layout. `MemoryMarshal` copies bytes in native order; it does not convert endianness.

```csharp
using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Explicit, Size = 3)]
public struct ReceivePacket
{
    [FieldOffset(0)] public byte DeviceId;
    [FieldOffset(1)] public ushort PositionRaw;
}

public static class ReceiveParser
{
    public static decimal? ParsePosition(ReadOnlySpan<byte> frame, byte expectedId)
    {
        if (frame.Length != 3) return null;
        var packet = MemoryMarshal.Read<ReceivePacket>(frame);
        if (packet.DeviceId != expectedId) return null;

        ushort raw = BitConverter.IsLittleEndian
            ? BinaryPrimitives.ReverseEndianness(packet.PositionRaw)
            : packet.PositionRaw;
        return raw == ushort.MaxValue ? null : raw / 10m;
    }
}

[StructLayout(LayoutKind.Explicit, Size = 2)]
public struct SendPacket
{
    [FieldOffset(0)] public byte Operation;
    [FieldOffset(1)] public byte DeviceId;
}

public static class SendBuilder
{
    public static byte[] BuildReadRequest(byte deviceId)
    {
        var packet = new SendPacket { Operation = 0x03, DeviceId = deviceId };
        var bytes = new byte[2];
        MemoryMarshal.Write(bytes, in packet);
        return bytes;
    }
}
```

For device 1, assert `01 00 7B` → 12.3 m, `01 00 00` → 0 m and `01 FF FF` → missing. Reject wrong IDs and wrong lengths without updating state. Independently assert `BuildReadRequest(1)` → `03 01` without opening a socket.

## Bidirectional TCP between Edge and PLC

First confirm from the protocol who initiates the connection, frame boundaries, request/response behavior, and unsolicited reporting capability. The machine type determines business behavior, while the connection configuration determines whether TCP uses a client or server role. Each connection has only one read loop, so command handlers and collection tasks do not compete to read the same byte stream.

- **Downstream**. The MQTT adapter passes a validated message to the machine-type use case. The machine object verifies capability and state, the Protocol encodes according to the version, and the Driver performs the TCP write. Report this stage only after the local write completes; do not infer PLC acceptance from a successful send.
- **Upstream**. After the Driver receives bytes, it extracts complete frames according to the Protocol's framing rules. Pass independent observations to the machine-type object and publish them according to [message mapping](../messaging/receipts.md). Match responses to the original request using the machine, session, and protocol correlation fields; do not treat the next frame as the response to that command. When only polling is supported, the collection use case initiates read requests and reuses the same receive entry point.
- **Offline verification**. Split an unsolicited frame into two segments with a response immediately after the second segment. The first segment must produce no business event, and the remaining segments should each be parsed exactly once. If the protocol has no reliable correlation field, first confirm the allowed number of in-flight requests; do not guess which request feedback belongs to.

### Choosing a driver and reading fixed-size frames

Reuse a suitable project driver first. For standard industrial protocols, prefer a maintained protocol library or vendor SDK. For custom TCP, start with .NET async I/O: use `TcpClient.ConnectAsync` or accept a client with `TcpListener.AcceptTcpClientAsync`, then use the connected client's `GetStream()`. Keep library types behind the TCP interface. Consider `System.IO.Pipelines` or a networking framework only when framing complexity or measured load warrants it.

The driver below takes a `Stream` so the same code works with a live `NetworkStream` or an offline `MemoryStream`. The protocol supplies a validated, positive fixed frame size (3 for the observation above). This assumes the session starts on a frame boundary and all incoming frames have that size.

```csharp
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

public static class FixedFrameIo
{
    public static async Task Receive(Stream stream, int frameSize,
        Action<ReadOnlyMemory<byte>> onFrame, CancellationToken token)
    {
        var frame = new byte[frameSize];
        int filled = 0;
        while (!token.IsCancellationRequested)
        {
            int count = await stream.ReadAsync(frame.AsMemory(filled), token);
            if (count == 0) return; // EOF: discard any partial frame.

            filled += count;
            if (filled != frameSize) continue;

            onFrame(frame); // Consume synchronously or copy before retaining.
            filled = 0;
        }
    }

    public static ValueTask Send(Stream stream, ReadOnlyMemory<byte> packet,
        CancellationToken token) => stream.WriteAsync(packet, token);
}
```

Run one reader per session. Only the session's serialized writer calls `Send` with an already encoded packet. The session owner handles cancellation, I/O failures and EOF; never replay pending writes on reconnect. Offline, feed `01 00` then `7B 01 00 00 01` and close the stream. Expect exactly two frames (`01 00 7B`, `01 00 00`) and no callback for the trailing byte.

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

## Connection lifecycle

- TCP frames data according to a length limit, handles split and coalesced packets, and discards partial frames on disconnect; check the version, length, and specified checksums. Log expected bad frames at a limited rate and skip them without throwing an exception that terminates the loop; the next frame can still be processed. Filter stale data by source time, receive time, session, sequence number, and quality. Heartbeats do not refresh position, and a bad measurement in one field does not erase an independent valid fault in the same frame.
- Manage pulses only when the protocol explicitly permits it. If v2 is registered after snapshot v1 has been written, the success of this write can clear only v1; the stale entry becomes pending verification. It must not be resent or treated as a successful stop.
- Run D1 and D2 in parallel offline: a D1 reconnect must not clear D2's wait table, and a wrong target must produce zero writes; a half-frame from before a disconnect and the second half from a new session must not combine into valid feedback.
