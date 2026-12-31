# Bidirectional communication and storage between Backend and Edge

By default, deliver only two applications. Front-end and Unity clients are external callers; the PLC, MQTT Broker, and database are integration points. The diagram includes the optional command path. A read-only project retains observation reporting, storage, querying, and push, plus the read requests required by polling protocols. Verify with a simulated driver that collection can update the dashboard while the number of control writes is zero. When remote operation is required, separately verify control ownership, targets, mutual exclusion, interlocks, and feedback. Add a scheduling module only when automatic task orchestration is explicitly required. Arrows in the diagram represent data flows; the TCP connecting side and message timing are determined by the on-site protocol.

```mermaid
flowchart LR
    C[Front-end / Unity] -->|REST submit and query| B[Backend]
    B -->|REST acceptance result / snapshot / history| C
    B -->|SignalR state changes / alarm changes / command progress| C
    B -->|b2e/v1/command/D01| Q[MQTT Broker]
    Q -->|b2e/v1/command/D01| E[Edge · one instance per machine]
    E -->|TCP request frame| P[PLC]
    P -->|TCP response or unsolicited report| E
    E -->|e2b · telemetry and receipts| Q
    Q -->|e2b · telemetry and receipts| B
    B <-->|Business records and time-series queries| D[PostgreSQL + TimescaleDB]
```

| Scenario | Collaboration | Acceptance focus |
|---|---|---|
| Dispatch a command | REST entry → Backend validates authorization, target, and occupancy → record command → MQTT → designated Edge validates and hands it to the machine-type object → protocol encoding → TCP write | Track by command ID; record acceptance, publish, local write, and field evidence separately |
| Report data | Edge receives the complete frame and decodes it according to the protocol. Independent observations go through telemetry; feedback that can be correlated to a command goes through receipts; the same frame may produce both types of message | PLC unsolicited reports do not require a prior REST request. Observations update the twin, and receipts advance the command according to evidence |
| Real-time push | Backend updates the in-memory snapshot → independent SignalR policy → authorized front-end or Unity connection | Recover fresh state on connection or reconnection by project agreement. Do not poll periodically or forward raw MQTT messages |
| Storage and query | Backend use cases process messages and write business state and historical samples to the corresponding tables. REST queries read the current snapshot, command stage, or history for a time range | Queries do not trigger PLC reads or writes. Backfilling history does not roll back current state or dispatch commands |

**Basis and limitations**: ISO 23247-2:2021 §3, §5.2, and §5.3.1 distinguish domains from implementation entities. The observable manufacturing domain is the represented real-world object, outside the twin framework; within the framework, distinguish the device communication domain, digital twin domain, and user domain. This document maps edge, site services, and consuming clients to those three classes of responsibility. Domains are not processes; the following folders, database, and messaging approach are engineering recommendations, not standard clauses or proof of compliance.

## Project documentation

By team convention, `docs/` explains confirmed, current behavior to project users. Keep it under version control, outside the application runtime. The root README introduces the project and links to `docs/README.md`, the only document index (title, purpose, link).

Group pages by technical topic, not by application. Use lowercase English directories such as `architecture/`, `database/`, `plc/`, `deployment/` and `testing/` only as needed. Use Chinese filenames for general topic pages. For communication contracts use only `docs/mqtt.md` and `docs/signalr.md` plus generated REST documentation. Follow the project's language, defaulting to English for new contracts. Present the plan in chat and obtain approval before creating any page or index. Keep existing layouts unless migration is approved.

Describe each result once. For example, link both applications to one MQTT topic definition rather than maintaining two copies. Link to generated references such as OpenAPI. Check that readers can find the relevant page from the index and identify the expected result without reading code.

## One Backend and multiple Edges

This is the default organization for new projects. One backend centrally maintains the device registry, twin state, and cross-machine scheduling. Each Edge instance connects to only one machine, and all instances use the same release package. By team convention, new projects use lowercase repository-level directories (`src/`, `tests/`, `docs/`, `tool/`). C# project directories and their internal source directories use PascalCase, for example `src/Edge/Machines/ShipLoader/`. Existing projects keep their existing conventions. The three machines below are illustrative only; create directories according to actual needs.

By default, a new project provides one main solution file at the repository root containing Backend, Edge, Contracts and the application test projects, but not `tool/`. Backend and Edge each use a `ProjectReference` to Contracts. Each application publishes its own copy; rebuilding one does not update deployed peers. Test mixed-version interoperability.

```text
src/
  Contracts/                 Shared MQTT wire library; no clients, ORM, runtime state or business code
    Enum/DeviceType.cs
    Mqtt/MqttMessage.cs
    Mqtt/Common/HeartbeatMessage.cs
    Mqtt/ShipLoader/ShipLoaderTelemetryMessage.cs
  Backend/
    Communication/SignalR/   Hub manages subscriptions; the pusher sends state, alarm changes, and command progress
    Persistence/             Database connections, ORM registration, and transaction support
    Communication/Mqtt/      Subscribes to observations and receipts; publishes commands as needed
    Positions/               Position state, update rules, and read-only queries
      Controller/PositionController.cs  REST request binding and response for position queries
      Repository/PositionRepository.cs  Position queries and persistence
    Dispatch/                Add task and occupancy rules only when scheduling is required
  Edge/
    Program.cs               Reads instance configuration and registers machine types, protocols, and drivers in the DI container
    Startup/EdgeInitializer.cs  Called by the .NET Host to coordinate startup checks and shutdown
    Factory/MachineFactory.cs  Validates the instance binding and resolves the business object from the container by machine-type key
    appsettings.json         Instance logging, MQTT, device binding, protocol and driver selection
    Config/TcpConfig.json    Connection role, endpoint, recovery and TCP trace settings
    Config/EdgeConfig.cs     Instance identity and machine-type selection
    Config/ScraperConfig.json  Example of a scraper instance's dedicated business parameters
    Machines/
      Scraper/               Scraper business
        ScraperMachine.cs        Machine-type entry point; receives observations and manages state updates
        Model/ScraperState.cs    Real-time state and its own judgments
        Config/ScraperConfig.cs  Scraper business configuration class
        Rule/ScraperRunningRule.cs  Complex running judgment that requires independent tests
        Protocol/ScraperProtocolV1.cs
      Discharger/            Discharger business
        Protocol/DischargerProtocolV1.cs
      ShipLoader/            Ship loader business
        Protocol/ShipLoaderProtocolV1.cs
    Communication/Tcp/
      Config/TcpConfig.cs
      Utils/ByteConverter.cs           Shared wire byte conversion
      Utils/BitHelper.cs               Mask operations without machine-specific meanings
      Interface/ITcpService.cs          Unified contract for other modules to call TCP
      Service/TcpService.cs            Implements the contract and coordinates internal services
      Service/TcpConnectionService.cs  Manages connections and reconnection
      Service/TcpReceiveService.cs     Single receive entry point per session
      Service/TcpSendService.cs        Sends complete messages uniformly
      Service/TcpHeartbeatService.cs   Enabled only when the protocol specifies an application-layer heartbeat
    Communication/Mqtt/      Publishes observations and receipts; subscribes to local commands as needed
tests/
  Backend.Tests/Positions/
  Edge.Tests/Machines/
docker/                      Always present in new projects; outside solution and publish outputs
  compose.yaml               One stack; services: {} when none are needed
  .env.example               Only settings for selected services, no secrets
  README.md                  Service inventory and operating instructions
```

Keep [service-specific files](middleware.md) under `docker/<service>/` as needed. The directory does not require a Docker installation or dictate site deployment.

Both sides' `Communication/Mqtt/` use the same division of responsibilities. Other modules call it through `Interface/IMqttService.cs`, and `Service/MqttService.cs` coordinates connection, publishing, and subscription. Put common payloads in `Contracts/Mqtt/Common/` and machine-specific ones in `Contracts/Mqtt/<MachineType>/`. Reserve module-local `Message/` for unshared messages; do not duplicate shared contracts. In-process publish results belong in the communication module's `Model/`.

Machine-type directories are released with Edge; do not copy the project per machine. Each side connects to the broker according to the [message contract](../data-and-contracts/evidence.md), without referencing the other's business implementation. Test both ends against one independently defined sample; start with an offline adapter and one property.

## Small tools and scripts live in the root tool/ directory

`tool/` holds independent small tools and scripts for development, operations, data analysis, and communication simulation, such as analyzing exported data, simulating an HTTP endpoint, or simulating the remote end of a PLC connection. They have no direct dependency on formal business code and interact with the thing under test only through files, network protocols, or public interfaces. They do not need to understand or reference internal business implementations.

Tools are mainly simple scripts such as `.ps1` and `.py`, grouped into functional subdirectories under `tool/`, for example `tool/mock-plc/` and `tool/analyze-export/`. Each functional directory may contain multiple scripts, supporting files, configuration, and samples; a single file or a complex project structure is not required. Shared tools are not required to include their own tests or validation scripts; running them manually and inspecting the output is sufficient.

When a tool requires third-party dependencies, keep the dependency manifest in its functional directory (for example, `requirements.txt`) and install dependencies only in that tool's own isolated environment. Do not add them to the main project's `.csproj` or the global environment; if there are no third-party dependencies, do not create a manifest.

Put tool parameters such as connection addresses directly in a configuration section at the top of the script, and modify the script as needed for the site. Never commit sensitive values such as real passwords or tokens to Git; scripts that need such values go in `tool/local/` for local use.

Commit only reusable tools that need to be shared with the team; keep one-off temporary scripts local in `tool/local/`. Tool analysis results, exports, logs, and temporary artifacts all go under `tool/output/<feature>/`. The repository root `.gitignore` ignores `tool/local/` and `tool/output/`; do not commit these contents. Whether a tool overwrites its output files or creates directories per timestamp is left to the tool.

**The presence of tools must not affect the build or execution of C# projects.** `tool/` is not part of the main solution, is not referenced by `src/` or `tests/`, and does not compile its code into Backend or Edge release packages or startup flows. The main project's restore, build, test, publish, and CI do not scan or depend on `tool/`; missing or unexecuted tools do not affect the main project. Use simple scripts by default and do not create a C# project; separately evaluate only when there is a genuinely necessary standalone compiled tool.

Tools can be freely added or removed and are not required components of system operation. Capabilities that must be called by formal business code, shared with a Service, or used to change system behavior belong in `src/`, not `tool/`. Existing script directories in existing projects remain unchanged.

## Derive module directories from state ownership

Take "the dashboard displays position, and scheduling decides whether the position is usable" as an example. First distinguish the different facts; do not replace them with a single `IsOnline` or `Status`:

| Fact | Who maintains it, and based on what | How to interpret it after disconnection |
|---|---|---|
| Whether the connection is available | Edge's Driver maintains it from the current session | Reconnection restores communication only and does not prove that the position has been updated |
| Last trusted position | Backend checks identity, the documented unit, validity and available sampling evidence; message creation time cannot establish sample age | Retain the last trusted value and known time, mark disconnected or expired, and do not overwrite with zero |
| Whether the position meets this scheduling request | Dispatch reads the snapshot and evaluates quality and data age against task requirements | When evidence is insufficient, do not allow a new start and do not write back to position quality |

**Backend's top-level modules are divided by business or independent technical capability; second-level directories are grouped by actual responsibility.** `Positions` and `Dispatch` maintain observation facts and business decisions respectively; `Api`, `Communication`, and `Persistence` integrate with external systems and do not own scheduling rules. By team convention, Backend business modules and Edge machine-type modules create directories by responsibility, using singular names. Even with only one model and one service, place them in `Model/` and `Service/` respectively. When scheduling must coordinate multiple steps, maintain task state, and independently test eligibility rules, it can be structured as follows:

```text
Backend/Dispatch/
  Service/DispatchService.cs          Reads the position snapshot, calls rules, and coordinates tasks and persistence
  Model/DispatchTask.cs               Maintains task state and allowed transitions
  Rule/PositionEligibility.cs         Determines whether the snapshot meets task requirements
```

Put application-level configuration classes in the project root's `Config/`, and communication and business configuration classes in the owning module's `Config/`. For example, `Backend/Communication/Mqtt/Config/MqttConfig.cs` and `Edge/Machines/Scraper/Config/ScraperConfig.cs`. Business rule files still go in the owning module's `Rule/`. Each enum uses its own file with the same name as the type. Put internal enums in the owning module's `Enum/`, for example `Scraper/Enum/ScraperRunningState.cs`. Put enums exposed across modules in the provider's `Enum/`, for example `Positions/Enum/PositionQuality.cs`. If there is no corresponding file, do not create the directory. When two modules both need a scheduling conclusion, reuse the scheduling entry point rather than moving the determination into `Common/Utils`.

**Split Services by actual business responsibility.** This team convention applies to both Backend and Edge. When the scraper only needs to report state, one `ScraperStateService` is enough. Position and speed are reported in the same snapshot, so there is no need to split by field. If Edge also needs to track alarm changes reported independently by the PLC, add `ScraperAlarmService` under the same `Service/`. If only the PLC fault code needs to be displayed, include it in the state report.

**Equipment alarms are raised and cleared only by the PLC.** By team convention, Edge parses and reports fault bits or fault codes according to the machine-type protocol, and Backend records and displays them. Even if a scraper's temperature rises, the software does not decide on its own that the motor is overheating. Communication interruptions are recorded separately as operational diagnostics.

Replay one PLC overheat alarm offline, then simulate disconnection and reconnection. During disconnection, retain the last alarm and mark the current state as unknown; reconnection itself cannot clear the alarm. Record recovery only after receiving the valid clearing signal specified by the protocol. If clearing is represented by the disappearance of a fault code, first confirm that a complete, valid fault list was received.

**Record only one alarm for each persistent fault.** Backend looks up an unresolved record by device ID and fault code. On the first report, add a record; on repeated reports, keep the original start time; after receiving a valid clearing signal from the PLC, fill the recovery time into the original record. Create a new record only if the fault occurs again after clearing. Record the same fault code separately for different devices. If multiple components of the same device can independently report the same code, distinguish the component according to the machine-type protocol.

**The control room views alarms without manual acknowledgement.** Backend writes alarm occurrence and recovery to the database and, after the commit succeeds, pushes the changes through SignalR. The console queries current alarms and history through REST. On seeing a motor-overheat alarm, control-room staff notify on-site technicians directly. The software does not require clicking an acknowledgement, logging a repair, or closing a work order. Even if the site has already reported a repair, the PLC's valid clearing signal remains authoritative.

**Trim alarm fields to match project needs.** Keep only fields sufficient for fault identification, display, and querying. If the recovery time is nullable, use it directly to filter unresolved records without storing a separate recovery flag. Add an alarm level only when the console genuinely needs to filter by level.

**Business data access belongs to the owning module's `Repository/`.** Even for lookup by ID alone, the call path is `DeviceService → DeviceRepository → SqlSugar`. Cross-module queries go through the provider's public interfaces; avoid directly referencing another module's Repository. The root-level `Persistence/` handles shared database infrastructure. Modules that do not access the database do not create repository files.

**Group data types by purpose.** Use `Model/` for business state, `Entity/` for database rows, `Dto/` for REST `Request` and `Response` types, and `Event/` for SignalR `Event` types. Keep wire objects separate even when fields match. One Mapperly mapper per module (e.g. `Mapper/DeviceMapper.cs`) handles ordinary fields. Project database columns with LINQ `Select`; handle special business rules explicitly. Never map by serializing to JSON and reading back. Adding an internal audit field must not change any external output. Edge collection alone needs neither `Entity/` nor `Dto/`.

**Put business constants in separate files by responsibility.** Backend and Edge place them under the owning module's `Constant/`, named "module name + responsibility + Constant". Put scraper alarm constants in `ScraperAlarmConstant.cs` and state constants in `ScraperStateConstant.cs`. If only alarm constants exist, create only the first file. Check whether changing an alarm constant requires touching unrelated state definitions. Maintain tunable parameters, protocol codes, and external contracts together with their respective owners.

**Choose extension methods or utility classes according to purpose.** First check the standard library, existing components, and available packages. When genuinely adding a cross-module general capability, extensions on a single type that suit dot notation go in `Extension/`, while calculations with multiple inputs of equal standing go in `Utils/`. Keep device rules and protocol parsing in the owning module.

**By default, put each general utility in its own file.** Backend and Edge each place cross-module reusable, business-independent calculations or technical helper code in their own root `Utils/`, not `Common/`. When unified logging helpers are needed, use `Utils/LogUtils.cs` directly alongside the other utility files; do not create `Logging/` for a single file. Business modules decide what is logged, and the host handles log output. Add subdirectories only when multiple independent classes genuinely need grouping.

**Compose Edge by device variation points; do not copy the backend layering.** For example, inspecting a scraper module with only two files should show `Scraper/Model/ScraperState.cs` and `Scraper/Service/ScraperStateService.cs`, not both files directly under `Scraper/` or an empty `Rule/`. Each machine type's `Protocol/` maintains PLC point tables, field encoding and decoding, unit conversion, and handshake mapping by version. Point-table scale factors belong to the corresponding protocol version, not machine-type constants or shared utilities on both sides. If the point table changes but the decoded value remains the same physical value, Backend should not change.

## Classify background tasks by trigger

Collection updates one typed state per machine type and never calls the publisher. At each reporting time, the publisher reads the latest complete snapshot, not a field delta. Default to fixed intervals; choose timing independently of collection. Do not queue reports offline. Command receipts and alarms follow their own contracts.

When periodic collection, periodic reporting, and timed archiving each have independent periods, each is triggered by its own Worker. Communication components handle receiving and heartbeats; business state changes notify independent consumers as needed. Share one execution loop only when two steps always complete sequentially within the same trigger and are allowed to wait for each other. For example, when periodic reporting is affected by network latency, collection should be able to proceed independently.

## Database uses logical relationships only

This is a firm team convention: no table uses physical foreign keys, and no code relies on database-level cascading updates or deletes. There are no exceptions for ordinary business tables or time-series tables. Express relationships through explicit reference fields, and have Services maintain referential integrity through Repositories. Primary keys, unique constraints, and indexes are still used as needed.

## Divide modules by business; choose inheritance or composition by object responsibility

**Model judges its own state; Service handles outward-facing business.** For example, `ScraperMachine.IsStateNormal()` only answers whether its own state is normal and does not actively query stockpiles, warehouses, or the database. `ReclaimService` calls each object's judgment and combines it with conditions such as warehouse occupancy to evaluate whether this reclaim can proceed. The machine being normal does not mean it is allowed to start. Extract complex computations into pure rules as needed, but do not give cross-object coordination to Rule.

Applies to both Backend and Edge. Backend prioritizes dividing modules by business such as devices, tasks, and alarms. Behavior specific to a new machine type can stay in subclasses within the module; do not create a top-level module just because a machine type is added. Consider splitting only when it forms an independent business responsibility.

When multiple object types genuinely belong to the same class, obey common rules, and are interchangeable at the same call site, use a `Base`-prefixed base class for commonality and let subclasses implement differences. For example, `BaseMachineTask` maintains the common lifecycle, while `ReclaimTask` and `StackingTask` each determine their own completion conditions. When only utilities or communication capabilities are shared, use composition and do not prebuild a base class for each module.

**Declare base classes as `abstract` by default, keeping only the minimum capabilities that all subclasses need and that have consistent meaning.** Look at actual callers and subclasses first; keep properties and methods used by only some subclasses in those subclasses, and prefer reusing locally shared capabilities through composition. For example, chain speed belongs only to the scraper; do not make other machine types inherit a chain-speed property they will never use. Without stable common rules, do not create a base class.

**Custom class hierarchies are limited to one level of inheritance by default**: a concrete class inherits directly from a base class, for example `BaseMachine → ScraperMachine`. Do not insert intermediate base classes for local capabilities such as track travel; when multiple machine types genuinely need reuse, compose independent components. This restriction applies to custom team class hierarchies and does not count framework inheritance chains.

Put base classes and subclasses with the same responsibility in the same module into the same directory, each in a file of the same name; do not create a separate `Base/`. For example, `BaseMachine` and `ScraperMachine` both go in `Device/Model/`.

## Use interfaces and composition to reuse capabilities across machine types by default

`Machines/Interface/IMachine.cs` declares only capabilities that common callers genuinely need and that all machine types can fulfill. Each machine type implements the interface, imports reusable components through its constructor, and holds its own state. Do not create a `BaseMachine` by default. Evaluate an abstract base class only when multiple machine types have long followed the same fixed workflow and composition has already caused significant duplication.

During verification, add boom observation to the ship loader and confirm that the scraper, discharger, and shared collection loop do not need any added empty methods or machine-type branches.

## Who maintains a machine's real-time state

Each machine's real-time business state is maintained by one Machine object inside its own Edge instance. For example, `ScraperMachine` holds `ScraperState`; after receiving observations, it updates position, speed, and quality together. Consumers such as reporting and alarms obtain a read-only snapshot through a public interface. Avoid modules writing global static fields or maintaining another writable cache, which would give the same device two conflicting states.

**Each Backend process uses one singleton `MachineManager`**, and the device module manages instances of all machine types by device ID, exposing only a read-only snapshot of the current in-memory version to other modules. Do not maintain a collection separately per machine type, and do not store another copy in `DeviceService`. Device registry CRUD and business coordination still belong to Services, and communication connection state still belongs to the communication service.

**At startup, Backend creates device instances once from the device registry**, without waiting for the first query or an Edge report. The device list can immediately display registered devices, with real-time state initially "Unknown, awaiting report." The existence of an instance does not mean the device is online or allowed to operate.

Devices added at runtime are saved only to the device registry and join the running device set after Backend restarts. A successful device registry save does not mean the device has been onboarded. Do not implement hot reload, manual refresh, or automatic restart by default.

Ordinary devices' real-time state is kept in memory only by default; there is no current-state table. History is not saved by default; add history for specific device properties only when the project explicitly requires trends, traceability, or analysis, and do not automatically persist based on reporting frequency. After a restart, if needed, query the most recent trusted value in existing history and state its original sampling time; if there is no record, show unknown. History cannot replace current feedback; only fresh, valid, source-matching observations can restore the real-time marker.

### Restore by data type after restart

| Data | How to handle it after restart |
| --- | --- |
| Real-time device state | Edge waits for new PLC observations, and Backend waits for a valid Edge report. Display old values with their original sampling time as "last record"; a heartbeat cannot restore the real-time marker. |
| Historical records | Backend queries the database as needed, preserving original time and quality. Querying history does not require waiting for the device to come online or loading all history at startup. |
| Unfinished tasks | Backend reads the task, current step, and resource occupancy, and first reconciles on-site progress. Restoring a task record does not trigger automatic resumption. |
| Unconfirmed commands | Retain the last stage for which there is evidence, and reconcile by device, command, and original session. If evidence is insufficient, retain occupancy; do not automatically retransmit or reassign. |

Projects that only collect and display data need the first two rows. When enabling control, block affected new starts during reconciliation while retaining monitoring and authorized stop paths.

## First draw how objects collaborate

A business Model can make judgments based on its own data and maintain state. A Service arranges call order and reads or writes the database or sends and receives messages through adapters. Taking the display of device position as an example, first determine who can change which fact, and then decide the file names.

1. Edge's Driver reads raw data, and Protocol decodes it into observations with units according to the point table version. The machine-type object interprets the observation's business meaning for this machine; the collection loop calls only assembled objects.
2. Backend locates the device through `MachineManager`. `DevicePosition` evaluates the position update through `Observe`; once accepted, `MachineManager` publishes the new in-memory version without waiting for a history write. APIs, timers, and message callbacks do not modify device properties directly.
3. REST serves the current snapshot, and SignalR pushes full state for one device at a time. Both map from the same read-only view into separate types and agree on ordering when needed. If scheduling is needed, the scheduling object judges whether the snapshot meets this task's requirements. Drivers and database implementations are assembled at startup. Simple stateless conversions can remain functions.

Do not let Dispatch modify the position table directly or decode device frames itself. Within the same process, calling a query method directly is enough; define a message or API only when a cross-process boundary already exists. Verify the division with two changes: changing message byte order leaves scheduling tests unchanged, and changing the data age allowed by scheduling leaves driver tests unchanged.

Backend is organized internally by module first; split backend services only when independent deployment or isolation requirements arise. By default, Backend uniformly maintains PostgreSQL ordinary tables and TimescaleDB hypertables, and Edge does not connect directly to the business database. Ordinary tables store necessary business records such as the device registry, tasks, commands, occupancy, and alarms; hypertables store observation history as needed. Estimate using device count × samples stored per second × bytes per record × retention seconds, then measure peaks and indexes. Add central aggregation when multi-site analysis is required.

## Check directory boundaries with requirement changes

| Requirement | Expected change | Should remain unchanged |
|---|---|---|
| Add a same-model scraper | Registry entry, binding, and configuration for the new instance | Edge release package and state of existing instances |
| Add a ship loader that reuses the existing protocol and observation contract | Edge/Machines/ShipLoader, startup mapping, and corresponding tests | Shared collection loop, existing machine types, and Backend queries |
| Change message byte order without changing physical meaning | The corresponding decoder and sample tests under `Edge/Machines/<MachineType>/Protocol/` | Machine-type business logic and scheduling decisions |
| Replace the underlying PLC communication library | Edge/Communication/Tcp and startup registration | Point tables, machine-type rules, and MQTT messages |
| Replace the MQTT client library | Communication/Mqtt on the corresponding side and startup registration | Machine types, PLC point tables, and message semantics |
| Only tighten the position age allowed by scheduling | Dispatch eligibility rules or task parameters and boundary tests | Positions' trusted values, dashboard snapshot, and Edge decoding |
| Add a read-only dashboard | Reuse the existing snapshot and push contract | Position quality rules and write entry points |

If a change exceeds expectations, first locate the newly introduced dependency or contract change, then use the [ten core architecture principles](principles.md) to decide whether responsibilities need to be adjusted.
