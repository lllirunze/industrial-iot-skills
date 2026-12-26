# Industrial IoT Skills design TODO

This file continuously records design questions worth writing into the skill packages. Each item tracks only one verifiable result. New ideas can be appended to the end first and moved to the relevant topic once clarified.

- `[ ]` means open for discussion, in progress, or only partially complete.
- `[x]` means there is a design conclusion that can be checked. When checking off, add a link to the document, example, or test on the same line or in the same subsection.
- Keep completed items in place. When on-site behavior is involved, separately record the scope of on-site verification.

## 1. Services and business objects

Using "after receiving a position observation, re-evaluate tasks pending scheduling" as the example, answer the following questions in call order.

- [x] Unify the casing of new-project directories. Repository-level directories use lowercase; C# project directories and source directories inside them use PascalCase. See [C# naming conventions](skills/development/references/languages/csharp/conventions.md).
- [x] Define directory rules for Backend business modules and Edge machine-type modules. Responsibility directories use singular names (such as `Model/` and `Service/`); create the directory even if it has only one file, and do not pre-create empty directories. See [Module directories](skills/architecture/references/system-design/boundaries.md).
- [x] Draw the call order of MQTT callbacks, Services, device objects, and storage. See [Position update flow](skills/development/references/engineering/implementation.md).
- [x] Split Services by business responsibility. Use one Service when only reporting state; add an alarm Service when alarms are handled independently. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Business Models own their own judgments and state updates; Services coordinate flows and external reads and writes. See [Position update and scheduling decision](skills/development/references/engineering/implementation.md).
- [x] When multiple Services collaborate in sequence, one Service coordinates them; cross-module queries call public contracts directly. See [Circular dependency comparison for position scheduling](skills/architecture/references/system-design/principles.md) and [Scraper example](skills/development/references/engineering/implementation.md).
- [x] Create interfaces as needed. When the caller needs to switch implementations or offline tests need test doubles, define an interface for the object actually being replaced. See [Engineering organization](skills/development/references/engineering/implementation.md).

## 2. Code organization and shared capabilities

The completed items below are described in [Engineering organization](skills/development/references/engineering/implementation.md) and [Module directories](skills/architecture/references/system-design/boundaries.md).

- [x] Agree that general utilities live in the endpoint's root `Utils/`, one utility per file, with business rules staying in their owning modules.
- [x] Clarify that `LogUtils.cs`, business modules, and the host are responsible for logging helpers, event recording, and output, respectively.
- [x] Place service interfaces and implementations in `Interface/` and `Service/` respectively, such as `IMqttService.cs` and `MqttService.cs`; do not use an `Impl` directory or suffix. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Place all module interfaces in `Interface/`. Results of in-process calls go in `Model/`, enums in `Enum/`, and events in `Event/`. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Use one same-named file per enum, keeping the business prefix. Internal enums go in `Enum/`; enums exposed across modules go in the provider's `Enum/`. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Split business constants by responsibility into the module's `Constant/`, keeping the module prefix in class names. Tunable parameters, protocol wire codes, and enums are maintained in their respective owning locations. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Prefer reusing existing capabilities. General extensions around a single type go in `Extension/`; general calculations over multiple peer inputs go in `Utils/`. See [Message example](skills/development/references/engineering/implementation.md).
- [x] Place business objects, REST request and response models, and database mapping entities in `Model/`, `Dto/`, and `Entity/`, respectively. See [Position example](skills/development/references/engineering/implementation.md).
- [x] Place MQTT payloads separately in the owning business module's `Message/`. See [MQTT message mapping](skills/development/references/messaging/receipts.md).
- [x] For shared capabilities, first reuse existing implementations and the standard library, prefer internal second-party components, and then evaluate third-party NuGet packages. Build in-house only to fill gaps. See [Component selection](skills/architecture/references/system-design/principles.md).
- [x] Keep the module's `Mapper/`; for ordinary fields prefer the existing mapping component, and evaluate Mapperly when no suitable option exists. See [Position conversion example](skills/development/references/engineering/implementation.md).
- [x] Place request parameter validation separately in the module's `Validator/`, called by the Service per operation. See [Validation example](skills/development/references/engineering/implementation.md).
- [x] Choose the Service return style by scenario. Successful queries return data directly; missing measurements use a nullable value plus quality; business rejections use Result; system failures use exceptions. See [Return styles and verification](skills/development/references/engineering/implementation.md).
- [x] Handle local recovery and rollback locally; hand unhandled exceptions to the corresponding entry point; record a complete error only once. See [Exception handling and verification](skills/development/references/observability/events.md).
- [x] Logs are recorded structurally and output as text. Time is in square brackets, with the source class name shown after the module; everyday logs omit the method name and line number and align only time, level, and module, while class names and business fields are output at their original length. See [Log format example](skills/development/references/observability/events.md).
- [x] Write logs to each instance's `logs/<module>/`; file names end with the creation year, month, day, hour, minute, and second; roll by size and prevent same-second overwrites. See [Log persistence conventions](skills/development/references/observability/events.md).
- [x] Field staff manually clean up ordinary logs; disable policies that automatically delete or overwrite by time, count, or total size. See [Log persistence conventions](skills/development/references/observability/events.md).
- [x] Record only event-related identifiers; ordinary task lines carry only TaskId. Correlate both ends' logs by CommandId. See [C42 query, redaction, and retention example](skills/development/references/observability/events.md).
- [x] For new projects, Backend tentatively favors SqlSugar as the ORM; existing projects keep their current choice. See [Database access and verification](skills/development/references/persistence/transactions.md).
- [x] All database reads and writes go through the business module's `Repository/`, including simple queries. The Service defines the scope of multi-step transactions. See [Query and rollback example](skills/development/references/persistence/transactions.md).

## 3. Configuration and startup

- [x] Basic configuration is centralized in the instance's `appsettings.json`; machine-type business configuration is stored separately; task parameters requiring traceability go in the database. See [Configuration sources](skills/architecture/references/cloud-edge/ownership.md).
- [x] Application-level configuration classes go in `Config/` at the project root; communication and business configuration classes go in the owning module's `Config/`. Class names uniformly use the `Config` suffix. See [Configuration classes and sources](skills/development/references/engineering/implementation.md).
- [x] Distinguish startup-required items from optional items based on enabled capabilities, and make defaults and the handling after validation failure explicit. See [Configuration validation](skills/development/references/engineering/implementation.md).
- [x] Specify that Edge checks devices, machine types, protocols, and drivers against the device registry at startup; the target is not hot-switched at runtime. See [Machine type assembly](skills/development/references/device-integration/drivers.md).
- [x] Keep site configuration external; upgrades preserve instance files. See [Configuration deployment and upgrades](skills/development/references/engineering/implementation.md).
- [x] All configuration file changes take effect only after restarting the affected instance and passing validation. See [Conditions for taking effect](skills/architecture/references/cloud-edge/ownership.md) and [Offline verification](skills/development/references/engineering/implementation.md).
- [x] The Factory validates and selects among multiple machine types; DI creates the objects. See [Assembly steps](skills/development/references/device-integration/drivers.md) and [offline example](skills/development/assets/edge-factory/Program.cs).
- [x] Choose Singleton, Scoped, and Transient by responsibility, and make disposal responsibility for sessions and database contexts explicit. See [Registration and Worker scope example](skills/development/references/languages/csharp/conventions.md).
- [x] .NET Host manages start and stop; an independent initialization service coordinates assembly and readiness checks. See [Startup, partial failure, and recovery order](skills/development/references/device-integration/drivers.md) and [offline example](skills/development/assets/edge-factory/Startup/EdgeInitializer.cs).

## 4. Workers and module collaboration

- [x] Communication modules are uniformly placed in each endpoint's `Communication/`. Both endpoints use Mqtt; Edge adds Tcp and Backend adds SignalR. Machine-type protocols are still maintained by each machine type. See [System design](skills/architecture/references/system-design/boundaries.md).

- [x] The MQTT modules of Backend and Edge both expose `IMqttService`; `MqttService` coordinates connection, publishing, and subscription. See [MQTT module responsibilities](skills/development/references/messaging/receipts.md).
- [x] TCP uniformly exposes `Interface/ITcpService.cs`, with `Service/TcpService.cs` coordinating internal services. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Split TCP Services by connection, receive, send, and optional heartbeat, sharing one session and a single read loop. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Split Workers by task nature. Periodic collection, reporting, and archiving run independently as needed; receive and heartbeat belong to the communication module; state changes are notified as needed. See [Background task responsibilities](skills/development/references/engineering/implementation.md).
- [x] Tentatively choose skip, coalesce, queue, or defer by business need. See [Worker scheduling policy](skills/development/references/engineering/implementation.md).
- [ ] Re-evaluate the tentative scheduling policy against the execution time, data freshness, and backlog of actual projects.
- [x] In `appsettings.json`, MQTT and active TCP separately configure fixed reconnect intervals; wait logs are timed independently; changes take effect after restart. See [Configuration example](skills/development/references/observability/events.md).
- [x] During a temporary disconnection, keep running; dependent tasks keep waiting and periodically record progress; continue after recovery; cancel on host shutdown. See [Exception isolation and wait logging](skills/development/references/observability/events.md).
- [x] Define cross-module invocation conventions. Expose capabilities through public interfaces, have a Service coordinate steps, and use Event to notify independent consumers as needed. Keep internal constants and enums in their owning modules. See [Architecture example](skills/architecture/references/system-design/principles.md) and [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] By default call interfaces directly or coordinate through a Service; introduce events and Channel as needed; keep using MQTT across endpoints. See [Position update example](skills/development/references/engineering/implementation.md).
- [x] Process all messages in the same queue one at a time in enqueue order; when backlogged, do not skip or coalesce, and keep freshness and deduplication checks. See [Asynchronous consumption example](skills/development/references/engineering/implementation.md).
- [x] Set the capacity of each consumer queue uniformly via `Queue.Capacity` in the external `appsettings.json`; changes take effect after restart. See [Capacity configuration example](skills/development/references/engineering/implementation.md).
- [x] When the real-time observation and command receipt consumer queues are full, writers wait asynchronously for space, keeping heartbeat and critical communication available. See [Queue-full handling example](skills/development/references/engineering/implementation.md).
- [ ] Verify that multiple consumers reading state concurrently get a complete snapshot of the same version.

## 5. Device modeling and real-time state

- [x] Each machine type maintains its PLC point table and encoding/decoding within `Edge/Machines/<MachineType>/Protocol/`; the TCP driver independently manages connections and send/receive. See [Machine-type protocols](skills/development/references/device-integration/drivers.md).

- [x] Each Edge instance's Machine privately owns its local real-time state; consumers only read snapshots. See [Scraper state and lifecycle](skills/development/references/device-integration/drivers.md).
- [x] Maintain the machine-type entry, real-time state, and configuration separately; split complex judgments into Rules as needed. See [Scraper responsibility split](skills/development/references/device-integration/drivers.md).
- [x] Multiple machine types default to interfaces and composition. Shared capabilities are declared by IMachine, common logic is reused through components, and machine-specific behavior stays in each machine type. See [Three machine-type examples](skills/development/references/device-integration/drivers.md).
- [x] Distinguish connection state, last trusted position, and scheduling availability, and make each owner explicit. See [State ownership](skills/architecture/references/system-design/boundaries.md).
- [x] By default Edge and Backend maintain real-time snapshots only in memory and do not create a separate current-state table. History is not stored by default; when a project explicitly raises needs for curves, traceability, or analysis, store by device and attribute. After restart, wait for a valid new observation. See [Storage and recovery verification](skills/development/references/persistence/transactions.md).
- [x] Prefer reusing existing components and second-party components, avoiding duplicate wrappers. Do not add Redis by default; evaluate requirements and operating cost before adding middleware. See [Component selection](skills/architecture/references/system-design/principles.md).
- [x] By default, on disconnection keep the last trusted value and original sampling time and mark them invalid; allow display adjustments on site and by attribute. See [Disconnection, reconnection, out-of-order, and missing-measurement acceptance samples](skills/architecture/references/digital-twin/synchronization.md).
- [x] Report ordinary device state in full at the configured period, sending unchanged values too and doing no delta comparison. Repeated sample identifiers do not trigger business again; quality travels with the snapshot. See [Three-period example](skills/development/references/messaging/receipts.md).

## 6. Tasks, scheduling, and alarms

- [x] New projects default to collection, queries, and display; remote control and automatic scheduling are enabled separately per project need. See [System design](skills/architecture/references/system-design/boundaries.md).
- [ ] Use a simulated ship-loading task to explain who creates the task, how steps are split, and what evidence confirms completion of each step.
- [ ] Draw a task state transition table covering pause, cancel, failure, and pending verification, marking the entry points allowed to change state.
- [ ] Present business tasks, command stages, and actual mechanical state side by side, explaining when the three can change independently.
- [ ] Design the acquire and release conditions for shared resources during multi-machine collaboration, covering same-warehouse task conflicts.
- [x] Add the [T37/C42 restart recovery case](skills/development/references/persistence/transactions.md). When D1 waits for action 17 and sees only echo 16, keep `WrittenLocally` and the occupancy; do not automatically resend or reassign D2.
- [x] Device alarms are raised and cleared by the PLC, parsed and reported by Edge, and recorded and displayed by Backend. Disconnection does not clear alarms. See [System design](skills/architecture/references/system-design/boundaries.md) and [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] A persistent report of the same fault on the same device records only one entry; after the PLC clears it, fill in the recovery time, and add a new entry if it occurs again. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Alarms need no manual acknowledgment. Backend persists them and pushes changes via SignalR; the central console queries via REST; central-control colleagues notify on-site technicians directly. See [System design](skills/architecture/references/system-design/boundaries.md).
- [x] Trim alarm fields as needed. Use six fields to demonstrate alarm occurrence, recovery, and recurrence, and to query history and unresolved records. See [Engineering organization](skills/development/references/engineering/implementation.md).

## 7. Offline simulation and debugging

- [x] Organize tests by business flow, from input validation to observable results; do not require a test file for every source file. See [Alarm flow example](skills/development/references/engineering/implementation.md).
- [x] For everyday new features, test the normal flow by default; after finding a problem, add the corresponding regression case. Continue to run existing checks for regression, contracts, data correctness, and mechanical safety. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] New C# projects use xUnit by default; existing projects keep their current test framework to avoid installing both or migrating. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Choose the storage approach for business-flow tests based on verification goals and the project environment; in-memory test doubles, in-memory databases, isolated test databases, or temporary containers may all be used as needed. See [Engineering organization](skills/development/references/engineering/implementation.md).
- [x] Use simulated data for everyday development; prefer an existing PLC simulator for protocol integration; perform on-site verification only after devices are ready and authorization is granted. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Organize Edge tests first by machine-type directory, then by business-flow test classes, such as `Machines/Scraper/ScraperCollectionTests.cs`. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Place simulated data and test doubles in a separate `tests/Edge.Tests/` project, organize machine-type samples by `Machines/<MachineType>/`, and do not have the production Edge reference the test project. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Decide how simulated data is written based on project needs: construct it directly in C# or read it from files; there is no need to maintain the same sample twice. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Create a read-only replay example for the scraper, from simulated frames to the current snapshot, checking chain-speed conversion and wrong-device input. See [Device integration](skills/development/references/device-integration/drivers.md).
- [x] Provide one complete [collection-pipeline xUnit example](skills/development/assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperCollectionTests.cs) only for the scraper; other machine types refer to its structure and [acceptance samples](skills/development/references/device-integration/drivers.md).
- [ ] Prepare valid, missing, and wrong-device samples for each of the three machine types, and verify state isolation between instances.
- [x] Use the scraper TCP disconnect/reconnect example to demonstrate fixed-interval retries, wait logging, discarding partial frames, fresh-data recovery, and canceling a wait. See [Offline example](skills/development/assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperReconnectTests.cs).
- [x] After restart, recover by data type. Real-time state waits for a new PLC observation; history is queried on demand; incomplete tasks and unacknowledged commands are checked separately. See [System design](skills/architecture/references/system-design/boundaries.md).
- [x] Document [offline replay steps and acceptance criteria](skills/development/references/persistence/transactions.md) for late receipts, duplicate delivery, and another restart, and state the verification limits.

## 8. development · C# coding style and Clean Code

Coding conventions are maintained in the existing [development](skills/development/SKILL.md) skill package. The goal is for developers familiar with Java to be able to read, write, and review consistent C# code. Discuss the items in the order below, pairing each rule with its applicable scenario, recommended form, counterexample, exceptions, and verification method.

### 8.1 Define scope and references

- [x] Take stock of the current baseline. The development skill already has [C# style](skills/development/references/languages/csharp/conventions.md) and the [.editorconfig example](skills/development/assets/editorconfig/.editorconfig.example), covering basic naming, comments, indentation, and some naming checks.
- [x] Naming unification, condition simplification, and new collection features belong to [development](skills/development/SKILL.md); style details are centralized in [C# style](skills/development/references/languages/csharp/conventions.md). Read-only review and release decisions belong to [quality](skills/quality/SKILL.md).
- [x] Select Microsoft C# coding conventions as the first choice for new projects, combined with Clean Code and team business conventions. Existing projects follow explicit rules and fall back to Microsoft conventions where rules are absent. See [Coding style priority](skills/development/references/languages/csharp/conventions.md#coding-style-follows-microsoft-conventions-first).

### 8.2 Coding Style · How to write the same piece of code

- [x] Create the [Java and C# naming comparison table](skills/development/references/languages/csharp/conventions.md#java-and-c-naming-comparison), covering types, members, variables, and industry abbreviations.
- [x] Prefer full words for local variables, such as `configuration`, `message`, and `position`. See [C# naming conventions](skills/development/references/languages/csharp/conventions.md).
- [x] Order code within a class by member kind, with short C# examples when explaining style. See [Member order within a class](skills/development/references/languages/csharp/conventions.md#member-order-within-a-class).
- [x] New projects on C# 10 and later use [file-scoped namespaces](skills/development/references/languages/csharp/conventions.md#file-scoped-namespaces); the [.editorconfig example](skills/development/assets/editorconfig/.editorconfig.example) sets this to suggestion.
- [x] Keep short parameter lists for method declarations and calls on one line; when too long, put one parameter per line with one level of indentation. See [Method parameter line breaks](skills/development/references/languages/csharp/conventions.md#method-parameter-line-breaks).
- [x] New projects are advised to keep each line to at most 120 characters, preferring wrapping, with exceptions such as long URLs. See [Line width](skills/development/references/languages/csharp/conventions.md#line-width) and the [.editorconfig example](skills/development/assets/editorconfig/.editorconfig.example).
- [x] [using grouping and sorting](skills/development/references/languages/csharp/conventions.md#using-grouping-and-sorting) is System, external components, then project-internal, with one blank line between groups and alphabetical sorting within a group.
- [x] [Braces on conditional branches](skills/development/references/languages/csharp/conventions.md#braces-on-conditional-branches) are always kept on their own lines, including single-line early returns.
- [x] Indent four spaces per level. Write within a small step consecutively; put one blank line between business steps and between methods; leave no blank lines at the start or end of a method body. See [Use blank lines between business steps](skills/development/references/languages/csharp/conventions.md#use-blank-lines-between-business-steps).
- [x] C# properties are public read/write by default using `get; set;`. Existing read-only contracts are kept. See [Java read/write methods and C# property example](skills/development/references/languages/csharp/conventions.md#properties-default-to-public-get-and-set).
- [x] Prefer `var` when the right-side type is obvious; otherwise declare explicitly. See [Types of local variables](skills/development/references/languages/csharp/conventions.md#types-of-local-variables).
- [x] Prefer LINQ for simple queries, and ordinary loops for complex business logic and per-item asynchronous operations. See [Device filtering and collection example](skills/development/references/languages/csharp/conventions.md#linq-and-ordinary-loops).
- [x] Prefer expression bodies for simple value retrieval, checks, and calculations; use block-bodied methods for multi-step business flows. See [Scraper snapshot reading and state update](skills/development/references/languages/csharp/conventions.md#expression-bodied-and-block-bodied-methods).

### 8.3 Clean Code · Help maintainers understand the business

- [x] Business methods directly declare at most 5 parameters; if there are more than 5, group related parameters. See [Alarm history query and paging example](skills/development/references/languages/csharp/conventions.md#number-of-method-parameters).
- [x] [A single class has at most 300 lines of effective code](skills/development/references/languages/csharp/conventions.md#class-length); blank lines, whitespace-only lines, and comment-only lines do not count; split by responsibility above the limit.
- [x] [Each method has at most 50 lines of effective code](skills/development/references/languages/csharp/conventions.md#method-length); blank lines, whitespace-only lines, and comment-only lines do not count; split by responsibility above the limit.
- [x] [At most 4 levels of nesting per method](skills/development/references/languages/csharp/conventions.md#at-most-4-levels-of-nesting-per-method); the method body itself is level 0; a fifth level requires refactoring.
- [x] [Prefer separate checks and early returns](skills/development/references/languages/csharp/conventions.md#prefer-separate-checks-and-early-returns). They may be combined when conditions in the same step are simple and handling is exactly the same.
- [ ] Use the scraper collection flow to demonstrate how to divide method responsibilities and simplify parameters, and explain when to keep code simple to avoid over-splitting.
- [ ] Use the chain-speed example to distinguish missing measurements, real zero values, and stale values, and unify the expression of units, nullable types, return values, and exceptions.
- [ ] Use the TCP reconnect example to check async naming, cancellation flow, resource disposal, and duplicate logs, and provide a before/after refactoring comparison that preserves original behavior.
- [x] All classes and public methods must have XML documentation comments; add them to other members as needed. Inline comments explain business constraints and reasons. See [Point table multiplier example](skills/development/references/languages/csharp/conventions.md#xml-documentation-and-inline-comments).
- [x] XML documentation, inline comments, and business explanations are primarily in English, retaining the original spelling of technical terms and code identifiers. See [Comment language example](skills/development/references/languages/csharp/conventions.md#xml-documentation-and-inline-comments).
- [x] [Public method XML comments](skills/development/references/languages/csharp/conventions.md#xml-documentation-and-inline-comments) fully describe the purpose, every parameter, the return value, and the trigger condition of each externally visible exception. Omit the corresponding tag when there is no return value or relevant exception.
- [x] State intent at key business steps; explain reasons and constraints for complex logic; avoid line-by-line restatement. See [Comments inside methods](skills/development/references/languages/csharp/conventions.md#comments-inside-methods).
- [ ] Add business-flow regression tests for the refactoring examples, verifying that existing JSON fields, database mappings, protocol values, and observable results remain compatible.

### 8.4 Automated checks and delivery

- [x] Adopt three levels of checks—suggestion, warning, and error—and distinguish the respective scopes of the formatting tool, analyzers, compiler, and manual review. See [Graded checklist](skills/development/references/languages/csharp/conventions.md#grade-checks-by-severity).
- [ ] Based on the existing template, provide a mergeable `.editorconfig` using SDK built-in capabilities first. Verify the actual effect of suggestions, warnings, and build errors with positive and negative samples.
- [ ] Verify local fixes and CI checks of [dotnet format](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-format) in an example copy. Use `--verify-no-changes` for the format check, and separately run build and tests, to avoid whole-repository changes when an existing project is first onboarded.
- [ ] After finishing the conventions, install `development` separately into a temporary project and verify that the C# guide, configuration template, and refactoring examples can be found from the entry point.

## New idea collection area

<!-- Append below, in the example format "- [ ] In what scenario, what needs to be decided or verified". -->
