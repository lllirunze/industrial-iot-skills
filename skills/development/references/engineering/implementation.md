# Make it clear to maintainers where changes belong

Start from a successful use case and work backward to assign responsibilities. For example, “settle only once after the current trip completes”: the adapter reads the receipt, the rule determines whether it belongs to the current trip, the use case coordinates the transaction, and the storage layer guarantees a single commit. A small feature can be handled by a single named method; when state must remain consistent across calls, encapsulate it in an object.

A new project defaults to providing one main solution file at the repository root that includes Backend, Edge, and their respective test projects; `tool/` is not included in the main solution. A solution is only a unified development and build entry point: each project can still be built independently, and Backend and Edge are still deployed independently.

## Project documentation

- Update only existing pages affected by changes to features, interfaces, protocols or configuration. Skip internal refactors that leave documented behavior unchanged. If a page is missing, propose it in chat and wait for approval before creating it.
- For approved additions, use Chinese Markdown filenames under lowercase English topic directories in `docs/`. Create directories only when needed. Maintain one index, `docs/README.md` (title, purpose, link). Update it on additions, moves, renames and removals; ask before creating a missing index.
- State what the feature does, how to use it and what the user will observe. Prefer “A missing measurement returns null; zero is a valid position” over “The service handles data reliably.” Use tables for parameters and Mermaid for flows only when clearer than prose. No fixed template, emoji, implementation walkthroughs, plans, decision history or work logs.
- Link to Swagger or OpenAPI instead of copying generated definitions. Check links and compare the stated result against the current contract or test. Flag discrepancies rather than guessing.

## Find reusable components first, then decide how much code to write

1. Start with the input and output samples this work must satisfy, and inspect existing project implementations, the .NET standard library, `.csproj`, and `Directory.Packages.props`. When a suitable capability already exists, reuse it; do not add another library for the same purpose.
2. Check the available sources and team component catalog configured in `NuGet.Config`. Prefer organization-maintained packages, then evaluate third-party packages. If you lack permission to view internal sources, mark them as unverified; do not conclude that no internal package exists. Do not output package source credentials.
3. Check package sources, licenses, maintenance and security advisories, target frameworks, and transitive dependencies. Follow the project's existing version management approach and reference compatible versions in projects where they are actually used. Under deployment conditions, verify restore, build, and minimal behavior tests; for offline environments, separately check package caches or mirrors.
4. If an existing extension point can solve the problem, only add an adapter. When bespoke development is truly required, explain which components were checked, where they fail to meet requirements, and how the alternative implementation will be validated. For example, reuse the MQTT client for protocol send/receive, and maintain the project's topic and payload conventions yourself.

**NuGet package versions are declared by each project in its own `.csproj` by default**; do not enable centralized management with `Directory.Packages.props` beforehand. Enable centralized version management once the project has multiple shared dependencies or actual version mismatches, and the cost of coordinating upgrades becomes significant. `tool/` remains separate from the main projects and is not included in this build configuration.

## Put small tools and scripts in the root tool/

New projects put small auxiliary tools and scripts under the repository root `tool/`. They support tasks such as data analysis, mock HTTP endpoints, and simulating the other end of a PLC connection; they are not system business modules. A tool may independently choose a lightweight language or runtime suited to its task and does not need to be brought into the C# projects.

Tools are primarily simple scripts such as `.ps1` and `.py`, organized into functional subdirectories under `tool/`, for example `tool/analyze-export/` and `tool/mock-plc/`. Each feature directory contains the scripts, auxiliary files, configuration, and samples needed to complete that feature; one feature may contain multiple files and does not have to be compressed into a single file. Shared tools do not need to ship with automated tests or validation scripts; when they are used, simply run them manually and inspect the output. Authors may include simple test files if they wish. Do not mandate a separate README, dependency manifest, or complex structure, and do not create a new C# project or solution for a tool just for convenience.

When third-party libraries or modules are needed, include a dependency manifest inside the relevant feature directory, such as Python's `requirements.txt` or a PowerShell module manifest; install them only in that tool's own isolated environment, do not add them to the main project's `.csproj`, and do not require global preinstallation. If there are no third-party dependencies, do not create a dependency manifest.

Put parameters such as the backend address and PLC address that a tool connects to directly in a configuration block at the top of the script; to change them, edit the script directly; do not introduce an extra configuration file. When a script is to be committed, do not put real passwords or tokens into the repository; scripts containing such sensitive values stay local as temporary scripts under `tool/local/` and are not committed.

Commit only reusable tools that need to be shared with the team to Git. Temporary scripts for a one-off analysis or one-off data processing stay local and are not committed; put them all under `tool/local/`. The repository root `.gitignore` must ignore `tool/local/`. Analysis results, export files, logs, caches, and temporary data produced by tools are all written under the repository root `tool/output/<feature-name>/` and are no longer placed back in the tool's source directory; the repository root `.gitignore` must ignore `tool/output/`. Create both directories as needed; do not commit them in advance. Each script decides whether each run overwrites a fixed file or creates a timestamped subdirectory; do not impose a uniform rule.

**Must not affect the main project build.** `tool/` is not added to the main solution, `src/` and `tests/` do not reference it, and the main project does not automatically compile it through globs, `Directory.Build.props`, or build scripts. Tools do not reference production project code and do not copy business rules into the system's runtime path; when they need to read from or call the system, use only export files, network protocols, or public interfaces. A tool can be deleted or corrupted while the main project still restores, builds, tests, and publishes normally. If there is genuinely a need for a separate tool that must be compiled, evaluate it independently; do not wrap simple scripts in a C# project.

Tools are not deployed alongside Backend or Edge and do not enter dependency injection, the startup flow, or the business call chain. Simulation tools work by default in isolated environments, with offline data, or with fictitious addresses; they do not connect to real devices or production databases and do not bypass mechanical safety boundaries.

## Organize tests by business flow

For day-to-day new features, by default write tests only for the normal flow, validating from the business entry point to an observable result. Continue running existing regression cases; explicitly agreed exception behavior, data correctness, and mechanical safety requirements are verified alongside the feature.

When an actual problem occurs, reproduce it with a minimal offline sample, add a regression case that fails before the fix and passes after it, then rerun the normal flow. For example, if you find that the control console fails to display an alarm after reconnection, add an “an alarm occurs while offline and is still retrievable after reconnection” case to the original alarm flow. There is no need to add a set of disconnect tests to every module.

For example, use `AlarmLifecycleTests.cs` to verify the alarm records that the control console can query. Offline input simulates PLC messages; after Edge decodes them, an in-memory test double relays the report message, and after Backend processes it, the alarm query API is called. Verify the following business results.

| Scenario | Expected result |
| --- | --- |
| The same device reports the same overheating fault continuously | Only one unresolved record exists, and its start time remains unchanged |
| Communication is interrupted and then reconnects before a valid fault state is received | The original record's recovery time remains empty |
| The PLC explicitly clears the fault, and then the same fault occurs again | The first record is filled in with a recovery time, and the second record is in an unresolved state |

No need to create separate test files for each Service, Mapper, and Repository along the way. If only internal classes are split, inputs and business results remain unchanged, and the original tests should continue to pass. When an in-memory test double is used, the test scope does not include the real MQTT transport.

### Choose the test database according to the project's needs

First determine what this flow needs to verify, then choose a test environment that the project already has or that is easy to maintain.

- When only validating the business logic from alarm occurrence to recovery, an in-memory storage test double or in-memory database can be used.
- When validating actual SQL, transactions, or concurrent deduplication, use an isolated test database that matches the project. For example, if two identical alarms are concurrently written to PostgreSQL, a query after commit should show only one unresolved record. Passing with an in-memory test double does not prove that the database constraint works.
- If you need to create an independent database per run and the environment supports containers, use Testcontainers. When an existing test database already provides the required isolation, there is no need to add a container dependency.

Before running, verify the connection target; never connect to a production database. When sharing a test database, use a unique test device ID for each run and restrict cleanup to data written in the current run. Running the same test case repeatedly must produce consistent results.

### Test framework

The team convention is that new C# projects use xUnit by default. Existing projects keep their existing framework, including when adding machine-type tests to the same solution. For example, if the project already has NUnit tests, add cases with NUnit directly; there is no need to migrate or install xUnit alongside it. Add test dependencies only to test projects.

Taking a new `tests/Edge.Tests/` as an example, use `[Fact]` for a single scenario and `[Theory]` with `[InlineData]` when one rule covers multiple input sets. Run `dotnet test ./tests/Edge.Tests/Edge.Tests.csproj` from the solution root and confirm that the new cases are discovered, executed, and pass. Verify other projects using their actual paths and existing test commands.

## Backend REST entry points

There is no single default for whether to enable HTTPS; decide according to the site's deployment requirements. Externalize interface addresses, ports, and certificate-related configuration; do not hard-code them.

**Place Controllers in the `Controller/` directory of their business module.** For new projects, for example, `Backend/Device/Controller/DeviceController.cs` and `Backend/Task/Controller/TaskController.cs`. Do not keep Controllers together in the Backend root directory. If a module has no HTTP entry point, do not create an empty directory; existing projects keep their existing structure.

**Split Controller, Service, and Repository by responsibility; they do not require a one-to-one mapping.** For example, `DeviceController`'s management, state query, and history query endpoints can call `DeviceService`, `DeviceStateService`, and `DeviceHistoryService` respectively. Multiple Services can reuse the same Repository, and a Service can call multiple Repositories as needed. Only when a single request needs to coordinate multiple Services in sequence should a coordinating Service organize the flow; do not orchestrate it in the Controller. When adding a history query, check whether existing endpoints and Repositories can be reused; do not create classes just to fill out three layers.

**Do not add an `Async` suffix to custom methods, and omit business objects already implied by the class name.** For example, `DeviceController` uses `Create`, `Update`, `Delete`, `GetDetail`, `GetList`, and `BatchCreate`. A Service expresses business intent, such as `await deviceService.Create(request)`; a Repository expresses storage operations, such as `await deviceRepository.Insert(entity)`. Keep the object name when there is ambiguity, as in `GetAlarmHistory`. Check the actual routes: for example, `GetDetail` still maps to `/api/v1/device/detail`.

**Keep Controllers lightweight.** They are responsible only for routing, binding requests, reading the authenticated identity context, calling Services, and returning HTTP responses. Middleware handles authentication and unhandled exceptions uniformly. Controllers do not access Repositories or databases directly and do not contain business decisions, complex object mapping, or communication logic. Do not generate front-end or Unity projects by default.

**Do not pre-build generic business base classes.** Do not create generic `BaseController`, `BaseService`, or `BaseRepository` classes to encapsulate CRUD or shared flows. Reuse capabilities already provided by the framework and suitable organization-maintained packages directly; create concrete `Base` classes, such as `BaseEntity`, only when multiple business objects genuinely share stable common constraints.

**Authentication depends on the enabled capabilities.** An isolated intranet project that only collects, queries, and displays data may initially skip login authentication. Once control, configuration changes, data writes, or sensitive data queries are exposed, the caller's identity must be confirmable and permissions must be checked. When a new project needs authentication, use the JWT Bearer support built into ASP.NET Core, with REST and SignalR sharing the same identity system; never allow control-type write operations when identity is unknown. Authentication cannot replace mechanical safety checks: passing a permission check only means the intent may be submitted, not that the action is authorized to execute.

**Generate and enable API documentation by default in all environments.** New projects enable OpenAPI documentation and Swagger UI by default and make them accessible in all environments; do not maintain two sets of enable/disable configuration for development and production. When the site has explicit security or compliance requirements, disable it, restrict access, or redact data as required. Documentation only describes and invokes APIs; it does not bypass authentication, authorization, or control checks. Control endpoints must still pass all existing business checks.

**Provide a simple liveness health check endpoint by default.** New projects provide a read-only `GET /api/v1/system/health` that returns only whether the Backend process is alive, for example `{"status":"Healthy"}`. This endpoint does not query the database, MQTT, PLC, or field devices and does not execute control actions; add database or dependency readiness checks only when the project explicitly requires them.

For example, when creating a device, the Controller hands the request to `DeviceService`. The Service calls `DeviceCreateValidator` to validate parameters, checks business permissions, and coordinates the Model and Repository; the Model evaluates its own state, and the Repository performs database operations. REST and MQTT entry points reuse business use cases; do not check device permissions only in the Controller. For offline verification, use a Service test double to check request binding and response mapping, then separately verify that the Service does not write to the database when validation fails.

New endpoints follow `/api`, a version (`v1`, `v2`), a singular feature name (`device`, `task`), and a lowerCamelCase operation name. Example operations: `create`, `delete`, `update`, `detail`, `list`; for batch operations, use `batchCreate`, `batchDelete`, `batchUpdate`. Do not add path parameters by default; append them after the operation name only when truly necessary. Preserve existing client contracts.

### HTTP methods and parameter binding

| Operation | Example request | Parameter source |
|---|---|---|
| Detail, regular list | `GET /api/v1/device/detail?deviceId=D03`, `GET /api/v1/device/list` | Query; the list does not require a device ID |
| Complex conditional query | `POST /api/v1/device/search` | JSON body with combined filter conditions; read-only |
| Create, batch create | `POST /api/v1/device/create`, `POST /api/v1/device/batchCreate` | JSON body with single or batch creation parameters |
| Full update, batch full update | `PUT /api/v1/device/update`, `PUT /api/v1/device/batchUpdate` | JSON body; each item includes the target ID and all writable fields |
| Single delete | `DELETE /api/v1/device/delete?deviceId=D03` | Query; does not rely on a DELETE request body |
| Batch delete | `POST /api/v1/device/batchDelete` | JSON body, for example `{"deviceIds":["D03","D04"]}` |
| Mechanical control | `POST /api/v1/device/submitCommand` | JSON body with the target, action, and any correlation identifiers required by the contract |

PUT is not used to append data or trigger actions. Offline, verify that resubmitting the same full update does not add records or trigger control. Verify Query and Body binding for single and batch deletion respectively; the deletion policy and reference checks are still determined by the business contract. If a single-device command is missing `deviceId`, reject it; the command must not be published.

### Lists and pagination share list

- `GET /api/v1/device/list`: when no pagination parameters are passed, query as a regular list.
- `GET /api/v1/device/list?pageindex=1&pagesize=20`: query the same endpoint by page; do not create a separate `page` route. Query names are all lowercase, and the C# properties are `PageIndex` and `PageSize`. At the request boundary, use nullable parameters to distinguish omitted values from explicitly supplied values; do not infer whether pagination is requested from default integer values.

`pageindex` starts at 1. If the page number is less than 1 or only one of the two parameters is provided, return HTTP 400 without executing the query and do not fall back to a regular list.

Pagination and non-pagination share the same response type. `data.total` counts the total number of records after authorization and filtering and before pagination; `data.items` is always an array. Without pagination, use the number of returned list items directly as the total; do not query the database again.

Offline, verify with 21 devices stably sorted by ID: both the unpaginated result and the first two pages with `pagesize=20` return `total: 21`, with `items` containing 21, 20, and 1 records respectively. Page 0 is rejected. When a filter matches nothing, both modes return `{"total":0,"items":[]}` as `data`.

### Observation and command examples

| Example request | Backend behavior |
|---|---|
| `GET /api/v1/device/getState?deviceId=D03` | Reads the current snapshot within the authorized scope and returns properties, units, quality, and sampling time. Explicitly reports missing measurement when there is no data |
| `GET /api/v1/device/getHistory?deviceId=D03&property=BoomExtension&from=...&to=...` | Validates device permissions and the time range, calls [time-series queries](../persistence/transactions.md), and does not change the current state |
| `POST /api/v1/device/submitCommand` | Hands off to the command use case to validate authorization, binding, occupancy, and business conditions. After the acceptance record is committed, it may return 202, a command number, and a query URL; [message processing](../messaging/receipts.md) advances it afterward |
| `GET /api/v1/command/detail?commandId=C42` | Checks access permissions and returns the last stage confirmed by the backend. Progress changes are pushed via SignalR |

If the system only performs queries, do not create a command endpoint. In offline tests, use a fake publisher to assert that neither GET nor POST queries publish a command, and that failed command submission does not return accepted.

## Wrap REST responses uniformly in one place

New projects reuse the existing framework or an organization-maintained package at the HTTP boundary to uniformly map successful and failed JSON responses into `Result<T>`. For example, a successful query returns HTTP 200 and `{"code":200,"message":"Query succeeded","data":{"deviceId":"D01"}}`; a nonexistent device returns HTTP 404 and `{"code":404,"message":"Device not found","data":null}`. The example uses the numeric HTTP status as `code`; preserve existing business codes according to the contract. When a Service already returns a business result, map it directly; do not nest `Result<Result<T>>`.

Preserve HTTP 400, 401, 403, 409, and 500 for parameter errors, unauthenticated requests, forbidden requests, resource conflicts, and internal server errors respectively. Do not turn errors into 200 and do not expose exception stack traces to clients. Do not write a response body for 204. Offline tests check both the actual status code and the response body; a 202 returned for command acceptance does not mean the mechanical action is complete.

## Choose how a Service returns results according to what the caller needs to distinguish

| Scenario | Recommended representation | Offline verification |
|---|---|---|
| Successful list query | Return a read-only list directly | Return an empty list when no devices match |
| Query may find no record or a measurement may be missing | A device query returns `Device?`. A position snapshot uses `double?` for meters, along with quality and sampling time | Distinguish missing measurement from a valid 0 meters, and indicate current quality when retaining the last trusted value |
| Operation may be rejected by business conditions | For example, creating a device returns `Result<Device>`; on failure, provide a stable reason code and readable explanation | A duplicate ID returns `DeviceCodeExists` without writing again |
| External dependency failure or unexpected program error | Propagate through exceptions, preserving the original cause | Simulate a database connection failure and confirm it is not interpreted as no record, an empty list, or an available ID |

First reuse the project's existing Result type or an organization-maintained package; if absent, evaluate compatible NuGet components. Use it only when the caller needs to distinguish business outcomes. Design the Service return contract and the REST response format separately.

## How business Models and Services divide responsibilities

A business Model may contain its own judgment and update rules. For example, `ScraperState.IsWithinTolerance(target, tolerance)` only determines whether the valid position is within the target tolerance. When the position measurement is missing, return unknown. The result describes only position deviation and cannot by itself prove that the machine is in position.

Take the Backend receiving a position observation and evaluating tasks waiting to be dispatched as an example. A coordinating service sits outside the two business modules and depends only on their public contracts. The figure below also shows the internal implementation of the modules.

```text
MQTT callback → decode message, hand off to PositionUpdateService
  1. PositionUpdateService → Positions.Interface.IPositionUpdate → PositionService
     ├─ DevicePosition.Observe decides whether the observation updates the current state
     └─ PositionService updates memory through MachineManager and returns a read-only snapshot; history is saved as needed
  2. After the update takes effect, the coordinating service maps the snapshot to evaluation input → Dispatch.Interface.IDispatchEvaluation → DispatchService
      ├─ DispatchTask decides whether it is in a dispatchable stage
      ├─ DispatchService uses task requirements and the position snapshot to evaluate whether the position is usable
     └─ DispatchService coordinates saving the evaluation result
```

**The Model evaluates its own state; the Service handles outward-facing business behavior.** The same position may satisfy one task's freshness requirement but not another's. Each task maintains its own requirements; `DispatchService` reads the position snapshot and evaluates it against the task requirements. Do not have the task fetch the position itself, and do not hard-code a threshold shared by all tasks in `DevicePosition`. If a pure calculation rule such as `PositionEligibility` has been extracted, the Service calls it; do not create another business entry point.

Offline verification: fix the same task state and change only the sampling time in the position snapshot. The task's own stage decision should remain unchanged, while the Service's evaluation result should change depending on whether the snapshot is stale. Observations that are not adopted do not trigger dispatch evaluation.

### Backend manages device instances centrally

At startup, register the device module's manager with `services.AddSingleton<MachineManager>();`. When device IDs are unique within the process, a private `ConcurrentDictionary<string, BaseMachine>` can manage different machine types; when IDs can repeat across sites, the key must include the site. The manager does not hold scoped Repositories and does not expose the dictionary or writable device objects to callers.

At startup, the Backend initialization service creates a DI scope, reads the full device registry through `DeviceService` and the Repository, creates one instance per registered device using its registered machine type, and hands the instances to `MachineManager`. Only after initialization completes should queries and message processing that depend on the device set be enabled; do not wait for all devices to come online. The first query and the first report only look up existing instances; they do not trigger instance creation.

Start the Backend offline with a device registry test double containing 20 devices and no telemetry input. The list should contain 20 devices, with machine types matching the registry and all real-time states unknown. Feed only D1 one fresh, valid observation with a matching source, and confirm that only D1 updates while the total number of instances remains 20.

During operation, `DeviceService.Create` only saves the new registry entry through the Repository and does not modify `MachineManager`. Show the message “The device registry has been saved; it takes effect after Backend restarts.” Reuse the startup loading flow; do not add a refresh endpoint or background polling. Offline, add a 21st device and verify that the registry entry is queryable while there are still 20 running instances; after simulating a restart, there are 21 instances, and the new device waits for a valid report.

The dictionary guarantees only collection-operation safety, not simultaneous updates to multiple fields within an object. After adopting an observation, the manager replaces the entire immutable snapshot by device and version, without writing to the database first. REST and SignalR read the same source through the device module's public query interface. Offline, update only D1 and verify that both ends read the same version, the old snapshot remains unchanged, and D2 is unaffected.

### Command stage example

For example, Backend's `CommandProgress` holds the device, command, expected action number, and read-only current stage. Callers submit facts such as `RecordLocalWrite()` and `ObserveAcceptance(...)`, and the object decides whether to advance. If the Controller and the message callback each assign to `Stage`, the rules easily diverge. In the test, feed the object a local write of action 17 and echo 16, then assert that the stage remains `WrittenLocally`.

### Make different business objects follow the same set of rules

**Use small abstract base classes by default.** Declare newly created inheritable types as `abstract` by default; not every member must be abstract. Declare as abstract only the behavior that every subclass must provide and whose implementation differs. Let the base class enforce stable common constraints uniformly; do not reserve `virtual` methods or `protected` fields for possible future differences.

For example, if only reclaim tasks need to calculate the reclaim range, leave `CalculateReclaimRange()` in `ReclaimTask`; do not declare it in `BaseMachineTask` and then give stacking tasks an empty implementation. Before changing a base class, list the affected subclasses and callers; afterward, run regression tests class by class for the common behavior and each class's positive business outcome.

**Custom classes inherit only one level by default.** `ReclaimTask` inherits directly from `BaseMachineTask`. Do not derive task classes for different reclaim strategies from `ReclaimTask`; when strategies genuinely need to be interchangeable, move the calculation into a separate component. Inheritance levels within the framework itself do not count.

**Keep base and derived classes together by responsibility.** When adding a type with the same module and responsibility in Backend or Edge, prefix the base class with `Base` and do not create a separate `Base/` directory. For example, place `Task/Model/BaseMachineTask.cs` alongside `Task/Model/ReclaimTask.cs`, with each class in its own file. Existing projects keep their established directory conventions.

This principle is not limited to devices. Take tasks as an example: `BaseMachineTask` checks uniformly whether ending a task is allowed, and subclasses implement only their own business criteria. The Service calls through the base class's unified entry point rather than branching repeatedly by task type. Test both subclasses through the same entry point: each can complete when its own conditions are satisfied, and neither can bypass the check when a common precondition is not satisfied. If only a calculation method is shared, extract it into a component.

Edge reuses drivers through composition and replaces machine-type behavior through polymorphism. Avoid stuffing all machine-type capabilities into a common base class and forcing unsupported machine types to leave empty implementations. REST DTOs and MQTT messages may hold data only; simple stateless judgments can still be written as pure functions.

## What goes where

| Reason for change | Preferred home | Decision example |
|---|---|---|
| Depends only on input | Pure function next to the point of use | Byte-order conversion can be shared; when machine types have different “in-position” tolerances, each maintains its own |
| Invariant or state change | Business rule, batch object, or per-device component | Steps in a group first verify continuity; a versioned pulse is created and released with the connection |
| Accesses external resources | Adapter injected into the use case | Storage, clock, and publisher are easy to substitute; pure classes do not need one interface per dependency |
| Multiple ends must honor it together | Lightweight contract | Topics, message payloads, wire codes; do not reference ORM, drivers, or hosts |

New code first belongs to a business module, then is organized into directories by responsibility, using singular directory names. In both Backend and Edge, classify from the first file of each type. For example, after adding scraper state and service, check that the two files are in `Edge/Machines/Scraper/Model/ScraperState.cs` and `Edge/Machines/Scraper/Service/ScraperStateService.cs` rather than directly in the machine type's root directory. Application-level configuration classes go in `Config/` at the project root; communication and business configuration classes go in the owning module's `Config/`. When an existing project has an established directory convention, follow it rather than moving files to fit a template.

One independent business class per file. Name test files by business flow. Leave extension points at real points of change; for example, register a handler for a new machine type instead of adding device-ID branches at every call site.

### How the same position data is organized into directories

Team convention distinguishes types by purpose. Take `Backend/Positions/` receiving D1's 12.3-meter position as an example.

| File | Responsibility and example fields |
|---|---|
| `Message/PositionTelemetryMessage.cs` | MQTT payload contains device, position, unit, quality, sampling time, and sequence number |
| `Model/DevicePosition.cs` | Decides whether to accept an observation and maintains the last trusted position and time |
| `Entity/PositionEntity.cs` | Maps the position record in the database, including primary key and write time |
| `Dto/QueryPositionRequest.cs` | Defines REST query input, such as device ID |
| `Dto/PositionResponse.cs` | Defines the REST response, such as last trusted position, sampling time, and current quality |

New REST DTOs go in the owning module's `Dto/`. Name requests “operation + object + `Request`”, such as `CreateDeviceRequest`, `UpdateDeviceRequest`, and `QueryDeviceRequest`; end responses with `Response`, such as `DeviceResponse`. When reviewing Controller signatures, the type name should distinguish request from response; do not use `DeviceDto` for both. Do not rename existing public types solely to unify naming.

### Validate requests in the owning module's Validator directory

Split validators by operation, for example `Device/Validator/DeviceCreateValidator.cs` and `Device/Validator/DeviceUpdateValidator.cs`. After the entry point binds the request, the Service calls the corresponding validator first to centrally check required fields, lengths, and relationships between fields. On validation failure, return the field and reason to avoid duplicating checks across multiple entry points.

The Service coordinates the query to check for duplicate device IDs, and a database unique constraint prevents concurrent duplicate writes. Business objects still maintain device state rules, and the machine-type protocol still owns PLC frame validation. Offline, submit an empty device ID and assert that a field error is returned and storage is not accessed. Then submit a valid device ID and verify that the request proceeds to duplicate checking.

### Reuse mapping components in the owning module's Mapper directory

When conversion between objects used for different purposes is needed, create files for the actual directions. Take `Backend/Positions/Mapper/` as an example.

| File | Call site | Conversion example |
|---|---|---|
| `PositionMessageMapper.cs` | MQTT entry point | `ToObservation(message)` converts a telemetry message into a business observation |
| `PositionEntityMapper.cs` | PositionRepository | `ToEntity(snapshot)` maps a snapshot to a database entity |
| `PositionDtoMapper.cs` | REST entry point | `ToResponse(snapshot)` maps a read-only snapshot to an external response |

For ordinary fields, prefer the project's existing mapping capability or organization-maintained packages; do not use the number of fields to decide whether to hand-write the mapping. When a package can perform the conversion directly, call its existing method rather than copying field by field, and do not create a pass-through Mapper just to satisfy the directory convention. Add code only for business differences the component cannot express.

When a new project has no suitable approach, first evaluate the third-party NuGet package [Riok.Mapperly](https://mapperly.riok.app/docs/getting-started/installation/). In projects that use it, declare mapping methods and let the source generator create the implementation at build time. There is no need to write a generic property copier yourself.

For example, `Mapper/PositionDtoMapper.cs` uses the project's existing `PositionSnapshot` and `PositionResponse`. Assume both contain a device ID, nullable meters, quality, and sampling time with the same names and meanings.

```csharp
using Riok.Mapperly.Abstractions;

[Mapper]
public partial class PositionDtoMapper
{
    public partial PositionResponse ToResponse(PositionSnapshot snapshot);
}
```

The REST entry point calls `mapper.ToResponse(snapshot)`. Review the generated code and diagnostics for unmapped members. Use automatic mapping only for fields with the same meaning and compatible types. Prefer component configuration for renamed fields and leave special semantics to the owning business rule. In write scenarios, accept only explicitly allowed fields to prevent requests from overwriting internal identifiers and audit fields.

The Service coordinates the flow; the Mapper does not access the database or publish messages. `DevicePosition.Observe` decides whether an old observation can update the state. Values that Edge has already converted to meters using the point-table multiplier are passed through directly to avoid scaling again.

Offline, submit 12.3 meters, 0 meters, and a missing measurement separately, and check that `ToObservation` preserves units, quality, sampling time, and the original numeric-value semantics; a missing measurement must not become zero.

Avoid serializing database entities directly into REST responses or MQTT messages. Within the same purpose, types may be reused when field meaning, visibility scope, and version requirements align. Do not create copies for entry points that do not yet exist.

Offline, submit a valid position followed by a missing-measurement message; check that the response retains the last trusted value and indicates current missing measurement. Add an internal audit field to the entity and verify that neither the REST nor the MQTT JSON samples include the new field.

### Split Services by business responsibility

Name Services in both Backend and Edge according to existing business flows. Take `Edge/Machines/Scraper/Service/` as an example: when only state reporting exists, create only the first service. Add the others separately once their flows are confirmed to belong to this module.

| File | Flow it coordinates |
|---|---|
| `ScraperStateService.cs` | Hands decoded observations to the machine-type object so periodic reporting can read a complete snapshot |
| `ScraperAlarmService.cs` | Forwards PLC alarm and clear information parsed by the machine-type protocol, preserving the original fault code |
| `ScraperCommandService.cs` | Hands validated requests to the machine-type use cases and reports command progress according to the existing contract |

Avoid stuffing all three flows into `ScraperService`, and do not create a separate Service for position and speed. In offline verification, fix the same set of observations and change only the alarm-notification deduplication rule; check that the state snapshot and command progress remain unchanged.

### How multiple Services collaborate

When only periodic reporting is needed, the ReportWorker periodically reads the machine-type snapshot and calls the existing publisher. No additional Service that only forwards snapshots is needed.

If an independent alarm requirement already exists, `ScraperService` coordinates two steps after collection. First, `ScraperStateService` hands the observation to the machine-type object; then `ScraperAlarmService` handles the fault signal reported by the PLC. When the machine type's `Protocol/` encounters an unrecognized but valid fault code, keep the original code and mark its meaning as unknown. Missing or invalid fault fields must not become “no fault.” Regular state is still sent only at reporting times. Offline, feed one frame containing a valid fault and a missing position measurement; check that the fault is not missed and that no additional regular state report is triggered.

When Backend writes alarm history, use a database unique constraint or transaction to guarantee at most one unresolved record per device and fault. If the protocol distinguishes independent components, include the component ID in the match condition as well. Repeated reports do not need to update a count or last-report time. When a duplicate clear arrives and there is no unresolved record, skip it.

**Alarm history query example.** The scraper only needs to display alarms and query a start and end time, so six fields are enough. Add or remove fields in other projects according to actual needs. The table abbreviates times to the same day; when stored, keep the full date and time.

| Id | MachineCode | AlarmCode | AlarmName | StartTime | EndTime |
| --- | --- | --- | --- | --- | --- |
| 1 | SC01 | E01 | Motor overheating | 10:00 | 10:10 |
| 2 | SC01 | E01 | Motor overheating | 10:15 | NULL |

Query history by device in the Repository and return it in descending order of start time. When querying unresolved records, add `AND EndTime IS NULL` before sorting; the example above returns only record 2. When disconnected, still indicate that the current state is unknown in combination with communication quality.

```sql
SELECT Id, MachineCode, AlarmCode, AlarmName, StartTime, EndTime
FROM AlarmRecord
WHERE MachineCode = @machineCode
ORDER BY StartTime DESC, Id DESC
```

Offline, replay overheating alarms from scraper 01 every second starting at 10:00, 600 times total, restarting Backend midway. Check that there is only one record and its start time is still 10:00. After receiving the PLC clear signal at 10:10, the original record's recovery time is 10:10. When the alarm occurs again at 10:15, there should be a second record with an empty recovery time.

The control console queries current alarms and history via REST, and while online receives SignalR change notifications that Backend sends after the database commit. No acknowledgment endpoint, acknowledger, or acknowledgment time field is needed. In an offline simulation, the control console disconnects at 10:05 and reconnects at 10:12 while Backend continues receiving PLC data normally. After reconnection, querying current alarms should not show this overheating event, while querying history should still show the record from 10:00 to 10:10; no manual action is required throughout.

### What to expose across modules

Take Backend's positions module as an example; the following files are created according to actual call requirements.

```text
Positions/
  Interface/IPositionQuery.cs        Query read-only snapshots
  Model/PositionSnapshot.cs         Device identifier, position and unit, sampling time, quality
  Interface/IPositionUpdate.cs       Submit an observation; return whether it took effect and the snapshot
  Event/PositionChanged.cs          Expose a change event when multiple independent consumers need it
  Service/PositionService.cs        Implements the query and update interfaces
  Model/DevicePosition.cs           Maintains position state
```

Place public and internal interfaces together in `Interface/`, named with `I` plus a capability name. Cross-module code depends only on explicitly public interfaces and associated data types. The directory itself does not restrict access within the same assembly; during review, check that callers do not reference internal implementations. When a result is needed immediately, call the contract method directly. When ordering is required, the Service coordinates it. Independent consumers such as statistics can handle post-commit events under their own `Event/`. Do not use event subscription order to arrange required steps.

`Constant/` holds module-internal business constants in files split by business responsibility, and `Enum/` holds internal enums. When other modules need to understand position quality, Positions defines a public `PositionQuality` under `Enum/`, and the provider maps internal values to it. PLC missing-measurement codes stay in the protocol implementation, and dispatch's allowed data age stays in task parameters. Avoid gathering these values into a global constants class.

Directories within the same project cannot enforce access isolation. During review, check Dispatch's type references to confirm that it uses only Positions' public contracts. Offline, use a fake `IPositionQuery` that returns a stale snapshot and verify that dispatch rejects that position without accessing the position table.

### One file per enum, with the same name

Hand-written enums in Backend and Edge all keep a business prefix. For example, the scraper's running state and control mode are defined in `Scraper/Enum/ScraperRunningState.cs` and `Scraper/Enum/ScraperControlMode.cs` respectively. Even though both describe device state, do not merge them into `ScraperStateEnum.cs`.

Enums exposed across modules are likewise separate files, for example `Positions/Enum/PositionQuality.cs`. Callers reuse that type. During review, check that each file defines exactly one enum and that the filename without `.cs` exactly matches the type name.

### Split business constants by responsibility

Backend and Edge uniformly adopt “module name + responsibility + Constant,” with the class name matching the file name. The following example shows the scraper module when all three responsibilities have business constants.

```text
Scraper/Constant/
  ScraperAlarmConstant.cs
  ScraperStateConstant.cs
  ScraperCommandConstant.cs
```

Even if only the alarm service uses a certain fixed internal alarm-category identifier, put it in `ScraperAlarmConstant`. Do not gather all three kinds of constants into `ScraperConstant.cs`, and do not pre-create empty classes. When checking a newly added alarm category, the state and command constant files should remain unchanged. Device alarms are determined by the PLC; Edge and Backend do not configure separate thresholds to generate or clear alarms.

### Naming service interfaces and implementations

When a service interface already exists, check whether the interface and implementation are in sibling directories such as `Interface/IMqttService.cs` and `Service/MqttService.cs`. Interface names start with `I`; the default implementation uses the service name. Avoid `Service/Impl/MqttServiceImpl.cs`. When one interface has multiple implementations, distinguish them by specific purpose, for example `TcpService` and `SimulatedTcpService`. Internal services with no need for substitution may keep only the implementation class.

### When to give a Service an interface

When there is only one implementation and callers do not need to substitute it, use the concrete class directly. For example, in a unified reporting solution, to test `ScraperReportService` offline, you only need to replace the MQTT publisher with a test double that records messages, so define an interface for the publisher. Verify that the same set of observations produces the expected messages without connecting to a broker. Giving the reporting service an additional interface with the same name cannot substitute for the publisher.

If callers genuinely need to switch between two alarm-handling implementations, you can define `IScraperAlarmService`. List only the methods that callers need, and verify that the caller's business code requires no changes when the implementation is switched.

### Before adding code, ask what change would make it change too

- **Business change**: For example, an MQTT Handler maps position observations, Positions updates the trusted snapshot, and the dispatch Service reads the snapshot, invokes rules, and coordinates persistence. Task objects maintain valid state transitions. Determining whether position age satisfies task requirements belongs to `Dispatch` even if written as a static pure function; when complex enough to need independent tests, it may go in `Dispatch/Rule/PositionEligibility.cs`. Do not write it twice, once in the callback and once in the Service.
- **Fixed value change**: From first use, place business constants in the owning module's `Constant/` by responsibility. Enums follow the business that uses them to express state. Site-tunable thresholds go in configuration or task parameters, point-table missing-measurement codes follow the protocol version, and wire codes agreed across endpoints follow the contract. Equal numeric values do not mean they should be shared.
- **Reuse of pure calculations**: Use the .NET standard library first; keep single-site logic at the call site or in a private method. Bit extraction shared by multiple protocol versions of the same machine type stays in that machine type's `Protocol/` first. Only when an independent module genuinely needs it and inputs, units, boundary behavior, and reasons for change all align, choose `Extension/` or `Utils/` at the local root as in the example below.
- **General logging helpers**: One utility per file. When unified registration, additional common fields, or redaction is needed, place it in the local `Utils/LogUtils.cs` according to the [logging guidelines](../observability/events.md), alongside other utilities; do not create a separate logging directory. Business events are still recorded by the module that observes the fact.
- **External dependency changes**: Reading the database, publishing MQTT, and accessing the PLC go into the corresponding adapters, not static utility classes. Introduce an interface when implementations must be switched or replaced offline; database reads and writes are uniformly performed by the owning module's Repository. Multiple Services can reuse the same Repository; there is no need to generate a matching Repository for every Service.

**Offline verification**: Fix the current time and give two tasks the same valid-quality position snapshot sampled 3 seconds ago. With allowed ages of 2 seconds and 5 seconds respectively, the position-age check should reject and accept them respectively, leaving the original snapshot unchanged. This verifies only the age condition and does not mean startup is permitted. If changing one of these thresholds would require changing the decoder or a shared utility, reconsider its placement.

### Choosing between extension methods and ordinary static utility methods

Take multiple modules analyzing simulated messages offline as an example; reuse the standard library and existing components first. The calls below only illustrate the selection; add an implementation only when there is an actual reuse need and existing components do not satisfy it.

| Need | Call example | Placement and verification |
|---|---|---|
| Convert a complete byte array to hexadecimal | `Convert.ToHexString(data)` | Call the standard library directly; avoid adding a wrapper layer such as `ToHex()` |
| Preview a message and indicate the number of omitted bytes when it exceeds a limit | `data.ToHexPreview(2)` | Put the extension method in `Extension/ByteExtensions.cs`. With three input bytes, preview the first two and indicate that one is omitted; with exactly two, do not indicate omission |
| Compare two messages and find the offset of the first difference | `ByteUtils.FirstDifference(left, right)` | Put the static method in `Utils/ByteUtils.cs`. Swapping the two inputs should yield the same offset |

The meaning of device fault bits varies by point table and stays in the machine type's `Protocol/`. Avoid extending it onto all byte arrays.

### Use one position update to choose the communication mechanism

By default, implement only the calls the current use case needs. When there is no subscriber or queuing need, do not create event types, queues, or a dispatch framework.

| Position business scenario | Choice |
|---|---|
| Dispatch needs to read the current position immediately | Call the positions module's public query interface directly |
| Update the in-memory position snapshot first, then evaluate tasks | The coordinating Service calls the two interfaces in sequence; do not trigger evaluation if the observation did not take effect |
| The state of the same object changes and a simple notification is needed | When there is a subscription need, use a C# `event` and specify when to unsubscribe |
| After a position update, statistics and dashboards need to respond independently | Evaluate an in-process event dispatch component as needed, and verify that duplicate subscriptions do not cause duplicate processing |
| Runtime measurements show that consumption cannot keep up, and asynchronous processing is allowed | Use a bounded `Channel<T>` as needed: consume items one by one in order, and asynchronously wait for a free slot when the queue is full. Multiple readers on the same queue split the messages; they cannot guarantee that every module receives every update |
| Edge sends observations to Backend | Continue using MQTT; inside Backend, choose the invocation mechanism according to the scenarios above |

Offline, submit one valid position and one duplicate observation; confirm that the task is evaluated only once. When an existing coordinating Service already handles evaluation, do not additionally subscribe to the same change and trigger it again.

### How to preserve order when messages back up

Start only one consumption loop per ordered queue. With `Channel<T>`, use `await foreach` to read `reader.ReadAllAsync(stoppingToken)`, and inside the loop `await` until the current message is fully processed before taking the next. Never hand each message to an independent background task for concurrent processing. Monitor backlog count and the wait time of the oldest message. Periodic polling skips collection runs that have not yet started; messages already enqueued are still processed one by one. In-process queues cannot guarantee recovery of unprocessed messages after a restart.

**Offline verification** Place observations 101, 102, and 103 in sequence every 100 ms, and make 101 take 250 ms to process. Check that 102 does not start before 101 completes, and that all three are eventually processed in order. Then submit a late 102; confirm that it goes through validation and the current snapshot remains 103. Redeliver the same receipt to the receipt queue; confirm that correlation is checked both times and business processing advances only once.

### Wait for a free slot when the receive queue is full

Real-time observations and command receipts are each written to bounded queues in order. Instances that use queues read a single capacity from external `appsettings.json`, measured as the number of messages each queue can hold. 10000 is only an example; choose a value based on the project's message size, backlog, and available memory.

```json
{
  "Queue": {
    "Capacity": 10000
  }
}
```

Bind the `Queue` section to `QueueConfig` at startup and validate that `Capacity` is a positive integer. Each queue is created once using the same configured value. Restart the instance after changing the configuration. In the example below, `queueConfig` is the validated configuration, `message` is the current message, and `stoppingToken` comes from the host.

```csharp
var queue = Channel.CreateBounded<T>(new BoundedChannelOptions(queueConfig.Capacity)
{
    FullMode = BoundedChannelFullMode.Wait,
    SingleReader = true
});

// Wait one message at a time inside the business write loop for this queue.
await queue.Writer.WriteAsync(message, stoppingToken);
```

Mark a message as enqueued only after the write succeeds. Do not ignore a failed return from `TryWrite`, and do not spawn a separate task per message to enqueue it. If the host cancels or the queue closes, unfinished writes must not be considered successful. Record backlog and wait duration; when backlog persists, check consumption time and input rate.

Place waiting on a business path that can pause independently. Even with `await`, a shared receive loop waits for the write to complete before reading the next frame. During integration testing, confirm that slow observations do not hold up receipts, heartbeats, or authorized stops. The send queue for new control commands continues to follow the [full-queue rejection rules](../messaging/receipts.md).

**Offline verification** Set `Queue.Capacity` to 1, start the system, and write A to the observation queue without reading it yet. The empty receipt queue should still be able to receive one message. Start writing B and confirm that the write has not completed while heartbeats are still processed. After reading A, B's write should complete and the next read should return B. Then simulate the host canceling while the queue is full; confirm that waiting ends and the write is not reported as successful.

## Which work needs an independent Worker

First look at who triggers the work, whether it has an independent period, and whom slow operations would block. Workers trigger Services to execute business logic and reuse the .NET Host's start, stop, and cancellation mechanisms.

| Scenario | Recommended execution model |
|---|---|
| Periodic PLC polling | Edge's `AcquisitionWorker` triggers reads on a timer and reuses the single TCP receive loop. Devices that only report proactively do not need extra polling |
| Periodic MQTT state reporting | Edge's `ReportWorker` reads the latest read-only snapshot at the reporting interval, preserving the original sampling time and quality. Send the complete snapshot every time, even when values have not changed |
| MQTT message arrival | The client callback receives and hands off the message; avoid adding a Worker to poll for messages or registering callbacks twice |
| TCP bytes arriving and heartbeats | Each session is owned by `TcpReceiveService`'s exclusive asynchronous receive loop. The corresponding communication module manages heartbeats according to the protocol and reuses the send/receive entry points |
| Business state change | Call public interfaces directly by default; a Service coordinates multi-step flows. Consider events only when multiple parties need to respond independently |
| Scheduled archiving | When Backend has an independent archive schedule, use `ArchiveWorker`; create a separate database scope for each job and do not block real-time collection |

If a read-only demonstration requires collection followed by immediate reporting in the same cycle and waiting is acceptable, the same loop can be shared. Avoid enabling both per-frame publishing and periodic reporting, which would cause duplicates. The latest-snapshot strategy applies only to state that may be coalesced and must not overwrite historical samples or command receipts.

**Offline verification** Using a controllable clock and simulated publisher, pause periodic reporting once. Advance two collection periods and verify that new observations are still processed. After resuming publishing, check the snapshot's sampling time and quality. Then simulate reconnection and inject a message, verifying that no duplicate receive loop or callback is added.

### How to handle a round that is still running (provisional)

First choose the trigger mechanism based on the business. Periodic work is triggered by a clock; message arrival or state changes are triggered by events. Missing a scheduled time does not mean the previous round has failed. The following strategies are starting points for new projects; the project confirms the actual periods, allowed delays, and loss requirements.

| Work | Provisional handling |
|---|---|
| Periodic polling for the latest position | Skip the trigger when the previous round is unfinished, keep the original schedule, and prohibit concurrent catch-up reads. Changes that must be retained individually require a separately agreed collection approach |
| Regular real-time snapshot reporting | Read the complete snapshot once per reporting period; do not send concurrently when the previous round is not finished, and do not create a queue of snapshots waiting to be sent |
| Historical sample writes | Use a bounded queue per device and data stream, and process the queue in order. When a queue is full, report the backlog explicitly; do not apply the snapshot overwrite strategy |
| Scheduled archiving | After the previous round ends, wait the agreed interval again to avoid overlapping archive jobs |
| Control commands | Process serially according to mutual-exclusion scope and protocol requirements; do not retransmit automatically on timeout; retain pending state and occupancy; preserve the authorized stop path |

**Offline verification** Use a simulated clock to trigger polling every 100 ms starting at 0 ms, with the first round taking 250 ms. Under the provisional strategy, the 100 ms and 200 ms triggers should be skipped, and the next round should start at 300 ms. This example verifies only scheduling behavior. Re-evaluate the strategy based on actual duration, skipped count, data age, and queue backlog.

## Solve one verifiable problem at a time

For example, the dashboard needs to show the current position. In the first version, verify decoding, updating, and querying with offline samples and reuse the existing query endpoint. If “an older sample overwrites a newer position” is later reproduced, first confirm whether the protocol provides a strictly increasing sequence number within the same device and session. If it does, compare sequence numbers only at the position update point to avoid repeating the filtering in every subscriber and page. Enter 10, 12, and 11 in sequence; a query should retain the position for 12, and entering 13 should update it normally. When sequence numbers can wrap or reset across sessions, first check the ordering convention; do not directly apply a magnitude comparison.

## Rules return a decision first; the executor performs I/O afterward

The following method handles only candidate receipts for which identity, task, batch, and completion evidence have already been verified. The caller provides the non-empty current step, `isExecuting` comes from the currently persisted state, and the return value is not a transaction result.

```csharp
public enum Decision { Ignore, VerifyStop, TrySettle }

public static class StepRules
{
    public static Decision Decide(string currentStep, string? reportedStep,
        bool stopRequested, bool isExecuting)
    {
        if (string.IsNullOrWhiteSpace(reportedStep) || reportedStep != currentStep)
        {
            return Decision.Ignore;
        }

        // Stop and completion can interleave, so the stop result must be checked first to avoid automatically dispatching the next trip after settlement.
        if (stopRequested)
        {
            return Decision.VerifyStop;
        }

        return isExecuting ? Decision.TrySettle : Decision.Ignore;
    }
}
```

Verification: current step B, receipt B, executing, and not stopped → attempt conditional settlement; a late receipt for A → ignore; B has requested stop → verify stop. Taking the “first running task” by device and then marking it complete will attribute A's result to B. A business rejection returns a stable reason code and a readable explanation; corrupt data is isolated to the affected fields; infrastructure exceptions roll back and preserve the original exception; a failed database query must not be treated as an empty warehouse.

## When parameters take effect

Clarify units, ranges, who may change them, and when they take effect. Connection targets and bindings come from deployment configuration, are validated as strongly typed values at startup, and old writers are isolated before switching. If process tolerances and similar values need approval and traceability, use versioned parameters and save a snapshot at task start; a parameter change made for a test affects only the next order. Point offsets stay in the corresponding version under `Edge/Machines/<machine-type>/Protocol/`, interlocks are written as rules, runtime facts are stored in the database, and secrets come from a controlled secret source. When a critical value is missing, provide the field name and reason and restrict the affected capability; configuration files are uniformly re-read on restart.

### Configuration classes belong to application, communication, and business responsibilities

The `Config/` directory at the project root holds only application-level configuration classes. Communication modules and machine-type modules each maintain their own configuration classes. External JSON paths remain unchanged. Class names use “purpose or machine-type name + Config,” one class per file with the same name. Bind and validate them at startup according to the following mappings.

| Source file | Configuration read at deployment |
|---|---|
| `Config/QueueConfig.cs` at the project root of a queue-using project | The `Queue` configuration section in the current instance's `appsettings.json` |
| `Backend/Communication/Mqtt/Config/MqttConfig.cs` | The MQTT configuration section in the Backend instance's `appsettings.json` |
| `Edge/Config/EdgeConfig.cs` | Identity and machine-type selection in the Edge instance's `appsettings.json` |
| `Edge/Communication/Mqtt/Config/MqttConfig.cs` | The MQTT configuration section in the Edge instance's `appsettings.json` |
| `Edge/Communication/Tcp/Config/TcpConfig.cs` | TCP parameters for the PLC connection in the Edge instance's `appsettings.json` |
| `Edge/Machines/Scraper/Config/ScraperConfig.cs` | The scraper instance's `Config/ScraperConfig.json` |

When adding a discharger configuration, check that `Edge/Machines/Discharger/Config/DischargerConfig.cs` is inside the discharger module and is not defined again at the project root. Both configuration classes are published with the same program; each instance loads only the business JSON for its own machine type.

### Distinguish required and optional items at startup

| Configuration | Handling when omitted |
|---|---|
| Edge's `EdgeId`, `DeviceId`, `MachineType`, `Protocol`, `Driver` | Required; if missing or conflicting with the device registry, refuse to assemble the instance's machine-type business logic |
| MQTT broker address, PLC connection target | Required when the corresponding communication is enabled. When Edge actively connects to the PLC, address and port must be explicit; when acting as a listener, validate the listening endpoint and peer binding. Offline simulation does not need real addresses |
| Log level | Defaults to `Information`, displayed as `INFO` in text |
| Size of a single log file | May use a positive default agreed by the project; state the unit as MiB |
| Regular state reporting interval | May be omitted only when the default has been verified to satisfy downstream freshness requirements; otherwise require an explicit value |

Fill in defaults only when optional items are missing. When an explicitly supplied value is invalid, report the configuration file, field path, and failure reason, hide secrets, and prevent the affected feature from starting. Restart and revalidate after correcting the file.

**Offline verification** Use simulated connectors to check three sets of input. When the device ID is missing, do not create a business connection. When the log level is omitted, use `Information`. When the log size is set to a negative number, report a field error and do not silently apply the default.

### Preserve site configuration during publishing and upgrades

Backend and Edge configuration classes are compiled with the code. Site-editable JSON is stored separately and read from the per-instance configuration path at startup. Both regular and single-file publishing must verify that external files are usable; avoid writing site values into the DLL, embedded resources, or only inside the single-file bundle. The release package may include example templates, initialized separately on first deployment; back up site files before upgrading. During upgrades, replace only the programs and templates, check each newly added required field item by item, and never overwrite instance configuration with default files.

### Base configuration is centralized; business configuration is independent

1. Backend and Edge read base configuration such as logging and MQTT from the instance's `appsettings.json` at startup. Edge also reads the PLC connection and device binding, checks the device registry, and then loads the corresponding business file for the machine type. For example, the scraper reads the chain-speed display precision from `Config/ScraperConfig.json`. Restrict the fields that business files may provide; they must not override connection and identity settings.
2. Read all configuration files only at startup. Disable file reload for the host's default configuration sources and custom JSON sources, and check that the logging component does not watch files separately. After startup validation passes, use that configuration snapshot consistently. Do not re-read files while running and do not restart automatically.
3. On restart, if a required file is missing, JSON is malformed, or a parameter is out of range, report the file, field, and reason while hiding secrets. Restrict the affected features and never guess the target or fall back to another machine type.

**Offline verification** In a temporary instance directory, change both the log level and the chain-speed display precision. Confirm that both values in the running process remain unchanged, and that after a restart that passes validation, both take effect together. Then use a corrupted machine-type file to verify that startup refuses to assemble the related business logic. Simulate replacing the program files and confirm that neither site configuration file was overwritten.
