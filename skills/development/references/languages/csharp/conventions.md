# C#: Read the business from the call site

First check `global.json` and `dotnet --version` against the project directory, then inspect the project file and `Directory.Build.props` for the effective `TargetFramework` / `TargetFrameworks`, `LangVersion`, nullable settings, and analyzers. Even when building `net8.0` with SDK 10, choose the available APIs for `net8.0`. For multi-target projects, validate each affected target individually, and do not upgrade the framework unless requested.

**New projects enable nullable reference type checking by default** by setting `<Nullable>enable</Nullable>` in the project file. Write nullable reference types as `string?`; do not use `!` everywhere to mask the fact that a value may be null just to eliminate warnings. Express missing measurements and real values separately. Existing projects keep their original settings; do not bulk migrate them for stylistic consistency.

## Coding style follows Microsoft conventions first

- **New projects** prefer [Microsoft's common C# coding conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions). When Microsoft has no explicit rule or multiple forms are acceptable, choose the form that the team can read and maintain most easily. When deviating from the default convention, document the business reason and scope of application.
- **Existing projects** first check the effective `.editorconfig`, analyzers, and neighboring code. Follow existing explicit rules, and use Microsoft conventions where they are silent. For example, if a legacy module uses tabs, keep that module's indentation and avoid reformatting the entire file. Check the diff before committing to make sure the change scope is as expected.
- **Distinguish the source of each rule.** Syntax depends on the project's C# version. The `I` prefix on interfaces is a .NET convention. Singular responsibility directories and recording units in contract documentation rather than property names are team conventions. Verify refactors with the original business tests.

## JSON contracts

These are team defaults for new REST, MQTT and SignalR contracts, not changes to existing public or third-party formats. Use `System.Text.Json`. Apply the same settings independently to Controller JSON, MQTT and SignalR, for example with [WireJson](../../../assets/contracts/WireJson.cs) from `Example.Contracts`:

```csharp
builder.Services.AddControllers().AddJsonOptions(o => WireJson.Configure(o.JsonSerializerOptions));
builder.Services.AddSignalR().AddJsonProtocol(o => WireJson.Configure(o.PayloadSerializerOptions));
var mqttOptions = new JsonSerializerOptions();
WireJson.Configure(mqttOptions);
```

| Concern | Rule and example |
|---|---|
| Names | C# `PascalCase` → JSON `camelCase`. Use `isOnline`, `hasAlarm`, `canStart`, `shouldRetry`, `allowRemoteControl` by meaning. Avoid double negatives. Plural `deviceIds`, not `deviceIdList`. |
| Wire types | Separate `Request`, `Response`, `Message` and `Event` classes, even when shapes match. Use `class` with `get; set;` by default; no blanket `required`, `sealed` or `init`. Reserve `record` for immutable snapshots and `readonly record struct` for small immutable values. |
| Defaults | Initialize non-null strings with `= "";`, use `string?` for optional text. Use `List<T>` with `= [];` (C# 12+, otherwise a compatible initializer). Use `IReadOnlyList<T>` for read-only access, `T[]` for fixed-length collections, `byte[]` for binary. |
| Presence | Document required versus optional and nullable separately. Keep `null`, `0`, `false`, `""` and `[]` on output. Empty successful collections are `[]`. A nullable property alone cannot distinguish omitted input from explicit null; check presence when the contract requires it. |
| Enums | Explicit, unique, stable numeric assignments, normally `Unknown = 0` or `None = 0`. Document number, PascalCase English name and meaning together. Never recycle retired values. Send only the name, not a number, localized label or second field. Reject numeric input and do not let unknown values authorize actions. |
| IDs | Device, task and command codes stay strings; `Guid` travels as a string. Small `int` IDs may be numbers. Send `long` IDs as decimal strings to avoid JavaScript precision loss; map ID properties explicitly, not every numeric field. |
| Measurements | Use finite JSON numbers, no unit fields, wrappers or suffixes. Document the same unit at every boundary. Use `double` for measurements, `float` where Unity needs it, `decimal` for settlement and money, `int`/`long` for counters. Do not round for display, emit NaN/infinity or compare floating-point positions for exact equality. |
| Times | UTC ISO 8601 with exactly three fractional digits, e.g. `2026-12-29T12:00:00.123Z`. Use `DateTimeOffset` and an explicit converter; default formatting alone is insufficient. Durations such as `timeout` default to numeric milliseconds, with any exception documented. |

Test critical serializers independently against fixed expected JSON, not just a round trip. Check enum names, nulls and valid defaults, UTC precision, a large ID and compatibility with deployed samples. Inline simple samples and share complex or cross-project fixtures as JSON files, not duplicate copies.

## Naming and comments

Follow Microsoft's common .NET conventions: use PascalCase for types, methods, properties, events, and public members; camelCase for parameters and local variables; and an I prefix for interfaces such as `IReceiptStore`. Private fields in `_camelCase` and splitting files by business concern are team choices.

**Team naming exception: custom methods in Backend and Edge never use an `Async` suffix.** Method names express business actions; asynchrony is expressed by return types such as `Task`, `Task<T>`, and `ValueTask`, and by `await` at the call site. Do not turn these into synchronous calls because of this. Framework and third-party APIs, existing interface implementations, and overrides keep their required signatures, such as `StartAsync`. Do not wrap library methods or break published interfaces just to remove the suffix. If the synchronous and asynchronous versions have the same parameters, they cannot be overloaded by return type alone; prefer keeping only the version that is actually needed.

**Base classes intended for inheritance uniformly use a `Base` prefix**, whether abstract or concrete. This is a team convention and applies to all modules on both sides. For example, `public abstract class BaseMachineTask` with the subclass declared as `public class ReclaimTask : BaseMachineTask`. Do not use a `MachineTaskBase` suffix; interfaces still use `IMachine`. Check that each new base class has the same name as its file; existing projects follow explicit conventions and do not bulk rename to enforce a uniform prefix.

### Java and C# naming comparison

| Purpose | Java example | C# example |
| --- | --- | --- |
| Class | `ScraperService` | `ScraperService` |
| Interface | `ReceiptStore` | `IReceiptStore` |
| Method | `readPosition()` | `ReadPosition()` |
| Property read | `getSpeed()` | `Speed` |
| Private instance field | `deviceId` | `_deviceId` |
| Local variable, parameter | `deviceId` | `deviceId` |
| Constant | `MAX_FRAME_LENGTH` | `MaxFrameLength` |
| Enum member | `RUNNING` | `Running` |
| Boolean | `isOnline()` | `IsOnline` |
| Custom async method | `load()` | `await Load()` |
| Industry abbreviation | `MQTTClient`, `PLCDriver` | `MqttClient`, `PlcDriver` |

**Prefer full words for local variables.** This is a team convention. When reading device configuration use `configuration`, when receiving a message use `message`, and when reading a position use `position`; avoid `config`, `msg`, and `pos`. If a scope contains multiple positions, distinguish their meaning with `measuredPosition` and `targetPosition`. Device identifiers, protocol names, and units follow the common spellings established by the project, such as `deviceId`, `mqttClient`, and `plcDriver`.

During review, check at the point of use whether a variable name makes the business data it represents understandable. Before renaming, check `nameof` and the property names inferred from anonymous objects to avoid accidentally changing log or JSON fields.

### using grouping and sorting

Regular `using` directives are grouped into three groups by source, in order. The first group is `System` and `System.*`, the second is external components, and the third is namespaces internal to the current project. Separate groups with one blank line, sort within a group alphabetically by full namespace, and skip empty groups. Import only the namespaces actually used.

```csharp
using System.Globalization;
using System.Text;

using Microsoft.Extensions.Logging;

using Edge.Config;
using Edge.Machines.Scraper.Model;
```

For example, although `Edge.Config` starts with E, it still comes after external components. The [.NET formatting options](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/dotnet-formatting-options) in the template support System-first and blank lines between groups. After running an automatic cleanup, check whether the tool mixed external components with project code or split the same source into multiple groups. Adjust by actual source; no extra component installation is needed for this.

### File-scoped namespaces

When new projects use C# 10 or later, files with a single namespace uniformly use file-scoped declarations. The namespace ends with a semicolon, and the class declaration no longer needs an extra level of indentation.

```csharp
namespace Edge.Machines.Scraper.Model;

public record ScraperSnapshot(double? ChainSpeed);
```

Existing projects keep their effective configuration. If the language version is below C# 10 or a single file must declare multiple namespaces, keep block-style syntax. Do not mix the two forms in the same file. When converting, preserve the full namespace name, check `using` scope, and build the affected projects.

### Directories and business semantics

By team convention, new projects use lowercase repository-level directories (`src/`, `tests/`, `docs/`, `tool/`). C# project directories and source directories within them use PascalCase, and responsibility directories within a module use singular names. When checking namespaces, verify segment by segment starting from the project's root namespace. For example, with root namespace `Edge`, `src/Edge/Machines/Scraper/Service/ScraperStateService.cs` corresponds to `Edge.Machines.Scraper.Service`; do not include the repository directory `src` in the namespace. Existing projects follow their own directory and namespace conventions.

Teams should make names state facts: `IsOnline` describes the link, `HasFreshFeedback` describes the evidence, and only `CanStart` is the combined judgment. Keep `RawPositionCount`, `MeasuredPosition`, `TargetPosition`, and `EstimatedPosition` separate; internal durations can use `TimeSpan`. `Enqueue`, `Publish`, `WriteFrame`, `MatchEcho`, and `ConfirmCompletion` each commit to one stage; avoid `SendSuccess`. Keep published JSON fields, database columns, protocol values, and public APIs unchanged; when necessary, map them explicitly and verify with old samples.

First extract long conditions into named checks so the main flow reads in the order events occur. Write comments for the next maintainer: public methods describe input units, return values, exceptions, and side effects; complex branches explain the source of constraints, why, and the consequences of changing them incorrectly. For example, change `// returns null` to `// When the device is disconnected, the position is unknown; filling in 0 would be treated as having returned to the origin.` When changing rules, update comments and boundary tests together; do not translate syntax line by line.

## XML documentation and inline comments

**Keep the project's documentation language; default to English for new projects.** Preserve technical terms and identifiers such as MQTT, `cancellationToken` and `Queue.Capacity`. Use XML comments for every Controller method and every REST, MQTT and SignalR contract type and field, including properties. State business meaning, units, null semantics and special values where applicable.

```csharp
// When MQTT is disconnected, skip only this reporting cycle; PLC collection continues in its own task.
if (!mqttClient.IsConnected)
{
    return;
}
```

Team convention: all classes and public methods have XML documentation comments, including test classes and public test methods. Use `<summary>` to state the purpose or the result observable by callers. An implementation that exactly matches its interface contract may use `<inheritdoc/>`. Document non-contract properties, fields and non-public methods as needed. Public interface methods and public constructors follow the conventions below as well.

- Write one `<param>` per parameter and one `<typeparam>` per generic parameter, with names exactly matching the signature. State units, nullability semantics, and scope of applicability.
- If there is a return value, write `<returns>`. For a `Task` return, state when it completes; for `Task<T>`, also explain what the result means. Omit this for constructors and `void` methods.
- For each exception the caller must handle, write a separate `<exception cref="ExceptionType">` and explain the trigger condition. Do not list exceptions handled internally, and do not invent exceptions.

```csharp
/// <summary>Converts chain speed according to the scraper's teaching point table.</summary>
public static class ScraperV1
{
    /// <summary>Converts a raw count to meters per second.</summary>
    /// <param name="count">The teaching point table specifies that each count represents 0.01 m/s.</param>
    /// <returns>The actual chain speed in meters per second.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside the unsigned 16-bit range.</exception>
    public static decimal ToSpeed(int count)
    {
        if (count < 0 || count > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        return count / 100m;
    }
}
```

### Comments inside methods

Before key business steps, use one sentence to explain the business intent. Complex branches, protocol conversions, and judgments that are easy to change incorrectly should state the rule source, the reason for handling as written, or the consequences of a wrong change. Explain the same step only once; omit comments for self-explanatory assignments and calls.

Below is a chain-speed decoding excerpt from the scraper teaching protocol.

```csharp
// An abnormal payload length indicates a missing measurement; filling in 0 would make the central console wrongly show the chain speed as zero.
if (payload.Length != 2)
{
    return null;
}

// Convert the chain speed according to the PLC teaching point table; each count represents 0.01 m/s.
ushort count = BinaryPrimitives.ReadUInt16BigEndian(payload);
return count / 100m;
```

Avoid comments that restate the syntax, such as "check the length" or "divide by 100". When the point table changes, check the comments, the multiplier, and the acceptance samples together. Offline, input `00 50` should yield 0.8 m/s, `00 00` should yield 0 m/s, and a single byte should return `null`. Local syntax excerpts in documentation may omit unrelated declarations; complete examples follow the rules above.

## Member order within a class

By team convention, members are ordered by kind: constants → static fields → private instance fields → constructors → properties → public methods → private methods. Skip any category that does not apply; there is no need for `#region` or category comments as placeholders.

For example, the chain-speed display class below only generates display text, and its format constant is used only within this class.

```csharp
using System.Globalization;

public sealed class SpeedDisplay
{
    private const string SpeedFormat = "0.00";
    private static readonly CultureInfo s_culture = CultureInfo.InvariantCulture;
    private readonly string _deviceName;

    public SpeedDisplay(string deviceName)
    {
        _deviceName = deviceName;
    }

    public double? Speed { get; set; }

    public string GetText() => $"{_deviceName} {FormatSpeed()}";

    private string FormatSpeed() => Speed is double speed
        ? $"{speed.ToString(SpeedFormat, s_culture)} m/s"
        : "unknown";
}
```

Avoid interspersing field declarations between public methods. When tidying existing code, check the ordering dependencies of field initializers and keep the original order where necessary. Check the display with a chain speed of 0 and with a missing measurement; they should contain `0.00 m/s` and "unknown", respectively.

## Choose dependency injection lifetimes by responsibility

By default the team registers services according to how long their state must be retained. One Edge host is bound to one device. Singletons in the table below are shared only within that host.

| Object | Registration | Who manages and disposes |
|---|---|---|
| Read-only configuration after startup validation, MachineFactory, and the selected machine-type objects | Singleton | Shared by the host; device state is not shared across instances. Protect mutable state under concurrent access |
| TCP and MQTT connection services | Singleton | The service disposes the old session on disconnect and creates a new session on reconnect. It closes the current session on stop |
| Long-running Worker | AddHostedService; the host manages it as a singleton | The host signals cancellation, the Worker waits for in-flight work to exit, and the container disposes the service |
| Backend business Services, Repositories, and database contexts holding transaction state | Scoped | HTTP requests use a request scope. The background side creates a scope for each independent work item; after execution the scope disposes the disposable dependencies it created |
| Lightweight stateless Validator | Transient | A new instance is created for each resolution. Once injected into a particular Service it is reused with that instance; it is not guaranteed to be new on every call |

Singletons created by the container are disposed by the host container. A disposable instance that you create and then pass to the container is the creator's responsibility to dispose. If a database component offers a thread-safe shared entry point, it may be registered according to the component's convention, but each task's connection usage and transaction state must still be isolated.

### Edge registration example

The following registration snippet is from startup, where `services` is the current host's service collection and `configuration` is validated read-only configuration. For complete machine-type registration and factory calls, see [Machine type assembly](../../device-integration/drivers.md). Communication implementations and their internal dependencies are supplied by the actual project.

```csharp
services.AddSingleton(configuration);
services.AddSingleton<MachineFactory>();
services.AddKeyedSingleton<IMachine, ScraperMachine>("Scraper");
services.AddSingleton<ITcpService, TcpService>();
services.AddSingleton<IMqttService, MqttService>();
```

### Backend registration and receipt handling example

Assume the project already has `ReceiptWorker`, `ReceiptService`, `ReceiptRepository`, `ReceiptValidator`, and a database context. The Service receives the repository and validator through its constructor, and the repository uses the database context of the current scope. Put registrations at startup, using `Microsoft.Extensions.DependencyInjection`.

```csharp
services.AddScoped<ReceiptDbContext>();
services.AddScoped<ReceiptRepository>();
services.AddScoped<ReceiptService>();
services.AddTransient<ReceiptValidator>();
services.AddHostedService<ReceiptWorker>();
```

Inject the scope factory into `ReceiptWorker`. Below is a fragment inside the class; the receive loop calls `Consume` once for each receipt it takes.

```csharp
private readonly IServiceScopeFactory _scopeFactory;

public ReceiptWorker(IServiceScopeFactory scopeFactory)
{
    _scopeFactory = scopeFactory;
}

private async Task Consume(Receipt receipt, CancellationToken cancellationToken)
{
    await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
    var service = scope.ServiceProvider.GetRequiredService<ReceiptService>();
    await service.Handle(receipt, cancellationToken);
}
```

Do not inject Scoped repositories or Services into the constructor of a singleton Worker, and do not continue using them after the scope ends. Offline, enable `ValidateScopes` and `ValidateOnBuild`, and use a database test double that records disposal counts to verify that two parallel work items use separate contexts and that repeated resolution within the same work item returns the same instance. Both normal return and exceptional exit should each dispose once.

## Migrating a background consumer from Java

| Java habit | C# approach and verification |
|---|---|
| `CompletableFuture.join()` | `await` I/O directly and flow the cancellation token through; do not wrap with `.Result`, `.Wait()`, or `Task.Run`. After waiting is cancelled, unresolved commands must still be discoverable. |
| `Optional`, default values for primitives | Use nullable reference annotations and `decimal?`; where necessary keep field presence and quality code separately; test both missing input and real 0. |
| Stream, ORM queries | `IQueryable` may execute lazily; filter, project, and materialize within the scope; check SQL, indexes, and call counts, and avoid repeated remote enumeration per frame. |
| `try-with-resources` | Use `using` / `await using` for self-created resources; the container disposes what it creates. Enter `try/finally` to release only after acquiring a semaphore; test that nothing leaks after cancellation and exceptions. |
| Catch and wrap exceptions | Give known rejections a reason code; record context at the responsibility boundary for infrastructure errors, and rethrow unchanged with `throw;`. With two concurrent receipts, failure of one must not commit the other's changes. |

## Choose synchronous or asynchronous by operation type

Prefer the component-provided async APIs for database reads and writes, HTTP requests, MQTT publishing, TCP send and receive, and file I/O. In-memory queries, business state checks, PLC message encoding and decoding, and ordinary computations default to synchronous. Do not add `async` to a synchronous check just to unify signatures, and do not wrap an ordinary synchronous method in `Task.Run`. Keep existing interfaces and framework-required async signatures compatible.

For example, first `await stream.ReadAsync(buffer, cancellationToken)` to receive data, then call `ScraperV1.DecodeSpeed(payload)` synchronously once a complete frame is assembled. Offline, verify with segmented input that a complete frame is decoded exactly once, and check that the cancellation token reaches the read operation.

## Properties default to public get and set

By team convention, use `public ... { get; set; }` by default. Ordinary business classes and data objects can be assigned directly; there is no need to add another layer such as `UpdateSpeed` just for assignment. For example, Java's `reading.setSpeed(value)` and `reading.getSpeed()` are written in C# as `reading.Speed = value` and `reading.Speed`, respectively.

```csharp
public class ScraperReading
{
    /// <summary>Chain speed in meters per second, or null when unavailable.</summary>
    public double? Speed { get; set; }
}
```

**Model updates also prefer direct assignment.** Use a business method only when there is an explicit constraint such as validating a state transition or synchronously updating related fields. For example, `machine.DeviceName = name` renames directly; when task completion must verify completion evidence and record the completion time at the same time, use `task.MarkCompleted(evidence)` so the caller does not assign twice. When the evidence is insufficient, neither the state nor the completion time changes; when the evidence is valid, both update together.

Narrow write access only for explicit constraints. Computed properties expose only `get`; values that must be maintained inside the class may use `private set`; values that may only be assigned at initialization may use `init`. Existing read-only snapshots keep their contract. For example, use the following record type to hold the values of one sample.

```csharp
public record ScraperSnapshot(double? Speed);
```

In this positional record, `Speed` uses `init`. If it contains a mutable collection, copy it or use an immutable collection. Do not return a writable internal object directly as a snapshot. To verify, create a snapshot from a reading and then modify the reading; the published snapshot's chain speed must keep its original value.

## Types of local variables

Prefer `var` when the right side of the assignment makes the type obvious, such as literals and explicit construction. When you need to jump to the method definition to determine the return type, write the concrete type. Anonymous types still use `var`.

```csharp
var deviceId = "D01";
var machine = new ScraperMachine(deviceId);
ScraperState snapshot = machine.GetSnapshot();
```

For example, `var speed = ReadSpeed();` leaves the reader unable to distinguish an integer, a floating-point number, or a nullable value. If the signature returns `decimal?`, write `decimal? speed = ReadSpeed();`. Preserve the original type, nullability, and precision when rewriting.

[Microsoft's IDE0007 and IDE0008 rules](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0007-ide0008) classify built-in types separately. The template disables the unified suggestion for these declarations; during review, judge by the right-side expression to avoid giving the same advice for string literals and methods returning strings.

## LINQ and ordinary loops

Prefer LINQ for simple filtering, sorting, projection, and grouping. Prefer `foreach` for complex business judgments, logging, modifying state, or waiting on asynchronous operations one by one. A single flow can filter first and then perform operations.

For example, during offline batch collection, filter online devices from an in-memory list of simulated devices, then collect from each device one at a time in the original order.

```csharp
IEnumerable<Device> onlineDevices = devices.Where(device => device.IsOnline);

foreach (Device device in onlineDevices)
{
    await deviceService.Collect(device, cancellationToken);
}
```

No extra `ToList()` call is needed when enumerating only once. When the selected list must be pinned first, call `ToList()` before the loop. Avoid triggering collection inside `Where` or `Select`; repeated enumeration may cause repeated calls.

To verify offline, pass online D01, offline D02, and online D03 in sequence and record calls with a collection test double. Expected: only D01 and D03 are called, once each, and D03 starts only after D01 completes.

## Expression-bodied and block-bodied methods

When a simple value retrieval, check, or calculation is readable at a glance, prefer `=>`. When multiple processing steps, early returns, or complex branches are involved, use braces to show the execution order. For example, reading a scraper snapshot only needs to return the current state, while receiving an observation must first check the device and then update the state.

```csharp
public ScraperState GetSnapshot() => _state;

public void Observe(string sourceId, ReadOnlySpan<byte> payload)
{
    if (_state.DeviceId != sourceId)
    {
        return;
    }

    decimal? speed = ScraperV1.DecodeSpeed(payload);
    _state = new ScraperState(sourceId, speed, _state.Version + 1);
}
```

Avoid compressing multiple checks into a nested ternary expression just to keep `=>`. When refactoring, check the snapshot with the same set of collection samples: a valid message from this device updates the chain speed and version, and messages from other devices do not change the snapshot.

## Class length

The class limit does not apply to [PLC wire layout structs](../../device-integration/plc-protocol.md). Keep the point table intact; consider nested structures only for explicitly defined regions. Parsers, builders and services still follow the class limit.

By team convention, a class has at most 300 lines of effective code; at 301 lines it must be split by responsibility. Count from the class declaration's first line to the closing brace, including members and braces on their own lines. Blank lines, whitespace-only lines, and comment-only lines do not count; a code line with a trailing comment still counts as one line. Count all parts of the same `partial` class together.

For example, if a scraper service handles both state updates and alarm handling and exceeds the limit, the two responsibilities can be assigned to the existing state service and alarm service respectively, with the original service keeping the call order. The following shows only the coordination method after the split.

```csharp
public void HandleObservation(ScraperObservation observation)
{
    _stateService.Update(observation);
    _alarmService.Handle(observation);
}
```

If only state collection is needed, do not create an alarm service in advance. Do not evade the limit by compressing formatting or splitting into multiple `partial` files. After splitting, recheck the line count of each class, and use the same observation to verify that the order and number of state updates and alarm handling operations match the original.

## Method length

By team convention, each method has at most 50 lines of effective code. Count as follows; at 51 lines, split by responsibility.

- Count from the method declaration's first line to the closing brace or the end of the expression body. Multi-line parameters, braces on their own lines, and local functions inside the method all count as actual code lines.
- Skip blank lines, whitespace-only lines, and comment-only lines. A code line with a trailing comment still counts as one line.
- Keep blank lines between business steps; do not shorten a method by deleting comments or cramming multiple statements onto one line.

The following example has 6 effective lines. The blank line between validation and the state update does not count.

```csharp
public void Apply(ScraperReading reading)
{
    ArgumentNullException.ThrowIfNull(reading);

    Speed = reading.Speed;
    UpdateDisplay();
}
```

For example, the [TCP reconnect example](../../../assets/scraper-collection/src/Edge/Communication/Tcp/Service/TcpConnectionService.cs) puts the recovery entry, waiting for retry, and a single connection attempt into `Reconnect`, `WaitForSession`, and `TryConnect`, respectively. After splitting, check the method lengths and rerun the disconnect-recovery and cancellation-wait tests.

## Number of method parameters

By team convention, newly written business methods declare at most 5 parameters directly. Up to 5 may be passed directly; at 6, group related parameters into an object with business meaning, preferring existing types. Count by method signature; `CancellationToken` also occupies a slot and remains a separate parameter. Keep existing public interfaces and framework-required signatures compatible.

For example, the alarm history query originally had device number, start time, end time, page number, page size, and cancellation token, 6 items in total. After merging page number and page size into `PageRequest`, the method needs only 5 parameters. Avoid padding the count with an untyped array.

```csharp
public sealed class PageRequest
{
    public int PageIndex { get; set; }
    public int PageSize { get; set; }
}
```

After refactoring, check the returned records with the same time range and paging conditions, and confirm that the cancellation token still reaches the query layer.

## Line width

New projects are advised to keep each line to at most 120 characters, including indentation. Existing projects follow an explicit line-width convention. When exceeding the recommendation, wrap first at parameter or expression boundaries, keeping complete business names. Content that is inconvenient to copy when split, such as long URLs, may be an exception. Line width is only a suggestion and does not by itself block a build.

For example, combining the following call into one line exceeds 120 characters; splitting it makes the time range and paging parameters easier to check.

```csharp
IReadOnlyList<AlarmRecord> history = await scraperAlarmRepository.GetAlarmHistory(
    machineCode,
    startTime,
    endTime,
    pageRequest,
    cancellationToken);
```

## Method parameter line breaks

By team convention, both declarations and calls wrap for readability. Short lists stay on one line, such as `GetSnapshot(deviceId)`. When a list is too long, break after the opening parenthesis, put each parameter on its own line with one uniform level of indentation, and place the closing parenthesis after the last parameter. Even when the number of parameters is within the limit, decide line breaks by line width.

For example, the method declaration in the MQTT publish interface and the corresponding call can be written as follows.

```csharp
Task Publish(
    string deviceId,
    string topic,
    string message,
    CancellationToken cancellationToken);
```

```csharp
await mqttService.Publish(
    deviceId,
    topic,
    message,
    cancellationToken);
```

Do not leave the first parameter next to the method name and then align subsequent parameters with spaces. When reviewing, check that the parameters still use only one level of indentation after the method name gets longer. When only changing line breaks, keep the original parameter order and expressions.

## Braces on conditional branches

The bodies of `if`, `else if`, and `else` always use braces, with opening and closing braces each on their own line. Keep the same form even for a single `return` or `throw`.

```csharp
if (message is null)
{
    return;
}
```

Avoid `if (message is null) return;`. When adding braces to an existing branch, confirm that only the statements previously controlled by the condition are wrapped, and that subsequent unconditional statements remain outside the branch.

## Prefer separate checks and early returns

By default write one `if` for each independent business condition, return early when the condition is not met, and keep the normal flow at the outer level. Even if several conditions all return, they can be written separately. Only consider combining with `||` when the conditions are short, belong to the same step, and have exactly the same handling.

For example, when handling a scraper message, first check device ownership, then the payload. A device mismatch is logged separately; a null payload reference or zero length both go to the same missing-measurement handling.

```csharp
if (message.DeviceId != _deviceId)
{
    _logger.LogWarning("Device ID mismatch, received {DeviceId}", message.DeviceId);
    return;
}

if (message.Payload is null || message.Payload.Length == 0)
{
    MarkSpeedUnavailable();
    return;
}

ProcessPayload(message.Payload);
```

Do not combine a device mismatch and a missing payload into one return; doing so may lose the log or wrongly update this device's state. Check four inputs before and after refactoring. A wrong device only logs; a null reference and an empty payload each trigger missing-measurement handling once; a valid payload is parsed only once. If a cleanup operation must run after a branch, first confirm that early returns will not skip it.

## At most 4 levels of nesting per method

By team convention, the method body is level 0, and the braces of the class and method themselves do not count. Entering each control structure adds 1, and exiting subtracts 1; judge by the deepest position. Sibling `if` statements do not add up; `else if` and `else` are at the same level as their corresponding `if`, and `catch` and `finally` are at the same level as their corresponding `try`.

The offline sample below checks at exactly the limit. The level comments are only for demonstration.

```csharp
public void CheckSamples(IEnumerable<Station> stations)
{
    foreach (Station station in stations) // level 1
    {
        foreach (Device device in station.Devices) // level 2
        {
            foreach (Sample sample in device.Samples) // level 3
            {
                if (!sample.IsValid) // level 4
                {
                    RecordInvalidSample(device, sample);
                }
            }
        }
    }
}
```

If another check is needed at level 4, first reduce nesting with `return` or `continue`, or extract the sample check for a single device into a method. After refactoring, check the record counts and device ownership with valid and invalid samples.

## Use blank lines between business steps

New projects indent four spaces per level. Write statements within the same small step consecutively, then add one blank line when moving to the next business step. A method that does only one small thing may have no blank lines inside. Separate methods with one blank line, leave no blank lines at the start or end of a method body, and avoid multiple consecutive blank lines.

For example, reading a message and checking whether one was read belong to the same step; parsing the message and updating device state belong to the next step.

```csharp
public async Task Collect(CancellationToken cancellationToken)
{
    byte[]? message = await _tcpService.Read(cancellationToken);
    if (message is null)
    {
        return;
    }

    ScraperObservation observation = _protocol.Parse(message);
    _machine.Observe(observation);
}
```

When reviewing, check whether each block can be summarized by one action. Do not insert a blank line merely because you encounter an `if`, a variable declaration, or a method call.

## Grade checks by severity

The team uses three levels of checks. First determine the impact of the issue, then choose the check method. The table below is a starting point for new projects; before adopting it in an existing project, check whether warnings are promoted to build errors.

| Level | Rule | How to check |
| --- | --- | --- |
| Suggestion | Indentation, spaces, line breaks | Check with the editor or `dotnet format whitespace`; the template sets IDE0055 to suggestion. Business grouping, the 120-character recommended line width, and using sources are reviewed manually. |
| Warning | Naming of types, interfaces, methods, parameters, and local variables | The template sets [IDE1006](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/naming-rules) to warning. Full words, physical units, and business meaning are checked manually. |
| Warning | Classes and public methods missing XML documentation, or incomplete descriptions of parameters, return values, or exceptions | Check signatures and descriptions manually. With XML documentation output enabled, [CS1591](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-messages/cs1591) can be consulted; it may also flag public properties and cannot precisely cover the team convention. |
| Warning | A class over 300 lines, a method over 50 lines, more than 5 parameters, or more than 4 levels of nesting within a method | Check manually using this guide's counting rules, and refactor by responsibility when a limit is exceeded. The template does not automatically compute these metrics. |
| Error | Compile errors and serious defects the project explicitly classifies as errors | Verified by the build. Before adding analyzer rules that block the build, confirm the diagnostic scope with positive and negative samples. |

For example, naming an interface `ReceiptStore` should produce a naming warning, and after renaming it to `IReceiptStore` the warning should disappear. When only adjusting indentation, check the formatting suggestion. Use an assignment with incompatible types to verify that a compile error blocks the build. Record the actual tool output separately; do not present manually checked items as enabled automatic diagnostics.

## Unify formatting first, then progressively enable naming checks

When there is no existing convention, use UTF-8, four-space indentation, braces on a new line, braces on branches, and one statement per line. Add blank lines between business steps, and avoid aligning large blocks of equals signs with spaces. New projects can start from the configuration example. For legacy repositories, check only changed files to avoid formatting noise drowning out behavior changes, for example `dotnet format whitespace Demo.csproj --no-restore --include Service/ReceiptHandler.cs --verify-no-changes` (replace with the actual path).

From the configuration example listed at the entry point, merge rules as needed into the target `.editorconfig`'s `[*.cs]`; check parent inheritance, nearer directories, and the existing `IDE1006` severity. Do not overwrite the whole file or change global settings. First compare the diagnostics for `ReceiptStore` and `IReceiptStore` as interface names in an isolated sample to confirm that the IDE loads the rules; a restored project with SDK style analyzers enabled can use the following check-only command (replace the project name):

```sh
dotnet format style Demo.csproj --no-restore --diagnostics IDE1006 --severity info --verify-no-changes
```

Record the SDK, diagnostics, and exit code. When the tool does not support the corresponding fix or the analyzer is not loaded, a zero exit code must not substitute for verification; when a build constraint is needed, enable `EnforceCodeStyleInBuild` and `dotnet_diagnostic.IDE1006.severity` according to project policy, after first assessing the impact on existing code. Units, evidence semantics, and Task-returning methods without `async` still require manual review.
