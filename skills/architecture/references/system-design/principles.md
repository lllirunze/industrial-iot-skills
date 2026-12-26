# Ten core architecture principles

These are team design preferences. When creating a new Backend / Edge, dividing modules, or adjusting dependencies, first choose one real requirement and test the design against the relevant principles. Existing projects retain boundaries that satisfy the requirements; do not rearrange old code just to make directories uniform.

## First determine which capabilities are worth building in-house

When designing general-purpose capabilities, check the project and the standard library first, then internal package sources and existing second-party packages, and then compare third-party components. Select based on target framework, deployment environment, licensing, maintenance status, and key behavior. If an internal source is not visible, state that it has not yet been verified. When configuration or a local extension meets the need, keep the component and implement only the missing business rules.

For example, when converting a position snapshot to a REST response, if an internal second-party package already provides a clear mapping method, call it directly instead of replacing it with hand-written mapping because there are few fields, and do not wrap it in another helper class that only forwards. When no suitable component exists, evaluate Mapperly. Run it once each with a real zero value and a missing value to verify that the component preserves the distinction. If compatibility is genuinely impossible, record the failure sample and the minimum scope requiring an in-house implementation.

## Consider deployment cost when reusing components

The team prefers components that can be referenced directly and meet the requirement. When an existing second-party package provides the needed capability, use its public entry point directly and avoid rebuilding a layer of interfaces, services, and helper classes that merely forward parameters. Check whether the package also requires additional deployed services, account configuration, or maintenance of data replicas.

For example, if a single-instance Backend can already read the latest snapshot from the business module, do not add Redis by default. When a multi-instance sharing requirement appears or measured query latency exceeds the limit, first compare the existing database and in-process approaches. If a gap remains, evaluate the new component's deployment, monitoring, upgrade, failure recovery, and rollback costs. Compare latency, memory usage, and restart-recovery results before and after using the same batch of observations.

## Who owns the business and the object

| Principle | Recommended practice | Counterexample and verification |
|---|---|---|
| 1. One module owns only one kind of business | Positions maintains position facts, and Dispatch decides whether a task may use that position | If changing the data age allowed by scheduling requires changing position collection, check rule ownership |
| 2. One business rule has only one authoritative implementation | One position update rule is maintained by DevicePosition.Observe, and all entry points submit observations | Feed the same batch through the subscription and import entry points separately; the results must match. Check whether the two entry points each implemented their own decision logic |
| 3. One class should have as few reasons to change as possible | The machine-type object maintains business state, Protocol interprets point table fields, and Driver handles communication | If changing byte order and changing a business tolerance both require modifying the same class, test decoding and business decisions separately |
| 4. Aggregate by business to reduce reading cost | Put the position model, update rules, and queries in Backend/Positions, with tests matching the business structure | Trace one position query into the update logic; avoid assembling rules across multiple unrelated Services and Helpers |

## How modules collaborate

| Principle | Recommended practice | Counterexample and verification |
|---|---|---|
| 5. Core business must not depend directly on a concrete device protocol | Edge's Protocol converts bytes into observations with units, and machine-type objects consume the observations | Run machine-type rules with offline samples; no vendor SDK, register addresses, or connection should be needed |
| 6. Modules interact through explicit entry points | Dispatch obtains a read-only snapshot through Positions' query entry point | Check whether callers write the position table directly, modify shared objects, or duplicate decoding logic |
| 7. Circular dependencies are forbidden | Let use cases coordinate participants, keeping module references and constructor dependencies one-way | Follow references from a newly added dependency; if you can return to the starting point, reassign coordination responsibilities. Hiding mutual calls behind interfaces does not remove the cycle |

## How much changes when something changes

| Principle | Recommended practice | Counterexample and verification |
|---|---|---|
| 8. No abstraction without an actual need | Extract shared observation behavior once multiple machine types exist. Abstraction is also appropriate when external I/O needs an offline substitute | A new interface should identify a current caller and a concrete substitution need; avoid giving every class an interface, factory, and base class |
| 9. Add features with as little local change as possible | Adding a machine type adds its implementation, startup mapping, and sample tests | If the shared Worker, subscription callback, and backend all need the same added machine-type branch, check the assembly point. When reporting semantics change, adjust the contract and consumers together |
| 10. Simple needs may have simple implementations | Use one named function for fixed-factor conversion; hand over to an object only when state must be protected across observations | Validate the conversion directly with input/output samples. If the whole host must be started first, check whether unrelated dependencies were introduced |

## Test a design with one change

By team convention, business modules in the same process collaborate through interfaces that the provider exposes in `Interface/`. To query a position, `DispatchService` calls the `IPositionQuery` exposed by `Positions` to obtain a read-only snapshot. To request a change, pass the request to the owning module through an operation interface for validation and saving. Do not directly reference another module's internal Service, mutable Model, cache, or data table.

Take "re-evaluate pending tasks after a position update" as an example and compare two call relationships.

```text
Circular dependency   PositionService → DispatchService → PositionService
Centralized coordination  PositionUpdateService (outside both modules)
            ├─ 1. Positions.Interface.IPositionUpdate submits an observation and returns the update result
            └─ 2. Dispatch.Interface.IDispatchEvaluation evaluates tasks only when the update takes effect
```

If Positions calls Dispatch while Dispatch queries Positions, the two modules depend on each other. Have the Backend use case first call Positions to receive the observation, and pass the read-only snapshot to Dispatch only when the update takes effect. Neither module needs to reference the other's implementation. With offline input consisting of one valid update and one rejected stale observation, only one evaluation should be triggered.

If statistics and dashboards both need to respond independently to position changes, publish a `PositionChanged` event after the in-memory snapshot is updated. The same evaluation already triggered by the coordinating Service must not also subscribe to that event. In an offline check, adding a statistics subscriber must leave the original evaluation count unchanged. Use public interfaces and a coordinating Service by default. Do not prebuild an event framework when there is no independent subscription need; consider a bounded queue only when asynchronous buffering is explicitly required.

**FIFO within each queue.** By team convention, process every queued message one at a time, including real-time observations, historical samples, alarm changes, task results, and command receipts. Even when there is a backlog, do not merge or skip intermediate messages. Order follows each queue's actual enqueue order, and devices remain isolated from one another. One-at-a-time processing includes freshness, deduplication, and correlation checks: a late observation must not overwrite newer state, and a duplicate receipt must not advance a task twice.

**Queue capacity is configured uniformly.** When using bounded consumer queues, specify the capacity of each queue with `Queue.Capacity` in the instance's external `appsettings.json`. Each queue counts independently and uses the same capacity value. Restart the affected instance for a change to take effect.

**Wait for space when a receive queue is full.** When a bounded consumer queue for real-time observations or command receipts is full, its respective business writer waits asynchronously, keeping pending writes and continuing when space becomes available. Waiting must not block the shared receive loop, heartbeat, or authorized stop path. Do not add middleware for occasional backlogs by default. Sending a new control command still follows the admission rules and is explicitly rejected when capacity is full.

Distinguish code dependencies from message flow. Backend sends a request and Edge reports a result; they can share a message contract without referencing each other's business projects. If you are only adding a read-only dashboard, reuse the query directly; there is no need to introduce the coordination use case above.
