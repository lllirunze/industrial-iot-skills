# First establish who may write, then decide how to commit

The team currently prefers SqlSugar for new Backend projects. Existing projects keep their existing ORM and database dialect; do not migrate existing implementations merely to unify the technology choice. This convention applies only to business projects; installing skills does not require introducing an ORM.

- For ordinary business tables, first verify entity mapping, parameter binding, and generated SQL through device queries. For multi-step writes, verify transaction ownership, affected row counts, and rollback on failure.
- For TimescaleDB hypertables, time-bucket aggregation, and bulk writes, verify the selected component and database version against actual requirements. Until verified in an isolated database, do not assume the ORM automatically supports extension features. If a complex query is hard to express, first evaluate parameterized SQL in the existing data access layer, rather than adding a second ORM for a single query.

## Table and column names in new projects

The team convention is that PostgreSQL table and column names in new projects use lowercase snake_case (`snake_case`), while C# types and properties remain PascalCase. For example, `MachineTaskEntity` maps to `machine_task`, and `DeviceId` maps to `device_id`. Do not use the C# `DeviceId` directly as an unquoted SQL column name: PostgreSQL folds it to `deviceid` and does not automatically insert underscores.

Prefer reusing the project's proven SqlSugar naming mappings. If there is no shared mapping, you can use `[SugarTable("machine_task")]` on the entity class and `[SugarColumn(ColumnName = "device_id")]` on the property. Verify that the generated SQL hits the actual table and columns. Existing projects keep their existing database contract; do not migrate old tables merely to unify naming.

**Every business table and every column must have an English database comment**, including shared fields and time-series tables. Table comments describe the purpose; column comments describe the meaning. When physical quantities, status codes, or missing measurements are involved, specify units, value meanings, or missing-data conventions. C# XML comments are maintained as usual and cannot replace database comments. With SqlSugar table creation, use `TableDescription` and `ColumnDescription`; migration scripts can use `COMMENT ON TABLE` and `COMMENT ON COLUMN`. Verify the comments on actual tables and columns in an isolated database; do not check only the entity attributes.

## Store enums as stable English strings

New projects use enums in C# and store English strings in the database. For example, `MachineTaskStatus.Running` is stored in the `task_status` column as `Running`, not as the integer `1` or a localized display label such as “running”. Write the meaning into the column comment, for example `Task status: Pending - awaiting execution, Running - running, Completed - completed, Failed - failed`.

Prefer reusing the project's existing SqlSugar string mapping. Stored values are a persistence contract; renaming a C# member must not silently change historical values. Existing integer columns are not migrated automatically. In offline verification, write `Running` in an isolated database, query the column value directly, and read the enum back through the ORM; an unknown value must not default to pending.

## Ordinary business tables default to database-generated identity keys

New projects' ordinary PostgreSQL business tables use `id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY` by default, with `long Id` in C#. Let the database assign the primary key; do not pass `id` on insert, and do not use `MAX(id) + 1`. Maintain business identifiers such as device numbers and task numbers independently, enforce uniqueness within the business scope, and do not use the auto-increment primary key as a cross-end correlation ID.

Existing tables keep their original primary keys. TimescaleDB hypertables must design primary keys and unique constraints around the partitioning column; do not directly apply a single-column `id` primary key. In offline verification, insert two different tasks consecutively in an isolated database, check that the database-generated primary keys differ, and verify that the corresponding record can be retrieved by task number; primary keys are not required to be consecutive with no gaps.

## Shared fields for ordinary business tables

New projects' ordinary business tables keep four shared fields by default: `id` (identity primary key), `create_time` (record creation time), `update_time` (record modification time), and `is_deleted` (reserved soft-delete flag, `boolean NOT NULL DEFAULT false`). Add `create_by`, `update_by`, and `remark` as needed.

**The abstract base class `BaseEntity` declares only these four properties and their mappings.** Ordinary entities inherit from it directly, for example `MachineEntity : BaseEntity`. Properties needed only by some tables stay in the concrete entity; do not extend the base class or add intermediate inheritance layers. Tables missing any shared field or using a different primary key strategy define their own entities; do not add columns for the sake of inheritance.

```csharp
/// <summary>Shared primary key and record timestamps for ordinary business tables.</summary>
public abstract class BaseEntity
{
    [SugarColumn(ColumnName = "id", ColumnDescription = "Identity primary key", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    [SugarColumn(ColumnName = "create_time", ColumnDescription = "Record creation time")]
    public DateTime CreateTime { get; set; }

    [SugarColumn(ColumnName = "update_time", ColumnDescription = "Record last modified time")]
    public DateTime UpdateTime { get; set; }

    [SugarColumn(ColumnName = "is_deleted", ColumnDescription = "Soft-delete flag (reserved), defaults to false")]
    public bool IsDeleted { get; set; }
}
```

`IsDeleted` is reserved only; do not enable a global query filter by default, and do not change existing deletion behavior. Verify that both the database default and newly inserted records for new tables are `false`; the C# `bool` default cannot replace the database default constraint.

**SqlSugar AOP maintains record times centrally.** Reuse or register `DataExecuting` handling logic where Backend initializes SqlSugar, and handle only the time properties of `BaseEntity`. On insert, set `CreateTime` and `UpdateTime` to the same instant; on update, refresh only `UpdateTime` and exclude `CreateTime` from the updated columns; not assigning it in the callback alone is not enough to protect the original value. Services do not assign the record times again, nor do they trust record times passed in a request. Record times cannot replace field sampling times or alarm occurrence times.

In an isolated database, add a device registry record and verify that the two times are identical; then modify the name and read it back, confirming that `id` and `create_time` are unchanged and `update_time` has been refreshed. Check the generated SQL and the persisted result separately for each write method the project actually uses. Do not assume bulk writes, expression updates, or raw SQL all trigger the same callback; for uncovered paths, the Repository must add the rules to the corresponding write statement. Design time-series samples according to the collection contract; do not apply the ordinary business table template.

## Physical foreign keys are prohibited

Team hard rule: all tables use logical associations only. Hand-written DDL, SqlSugar Code First, and migration scripts must not generate `FOREIGN KEY`, column-level `REFERENCES`, or database-level cascade operations. Inspect the final generated SQL, not just the entity definitions. If an existing database contains foreign keys, report the impact; do not remove constraints without authorization.

For example, `machine_task.device_id` references `machine.device_id` without a physical foreign key. When creating a task, the Service checks through the Repository that the device exists and belongs to the right place; before deleting a device, check for active references. Concurrent creation and deletion must use a consistent locking or concurrency-control strategy in both transactions to avoid a check-then-write race leaving orphan tasks. Verify that a valid device can create an order, a nonexistent device cannot, and a device still referenced cannot be deleted directly.

## Business modules have their own Repository layers

- **Simple queries** such as a Service calling `await deviceRepository.GetById(id)`. Custom repository methods do not take an `Async` suffix; internally they still call SqlSugar's existing APIs asynchronously. Repositories return already-fetched results, do not return query builders to Services, and do not wrap another generic CRUD framework.
- **Multi-step writes in existing projects**: only when the old contract requires position history and an existing snapshot table to be committed together does the Service define the transaction scope for these two writes. The repository appends history and conditionally updates the snapshot on the same connection and transaction; steps do not commit independently. Notify downstream only after the transaction succeeds. In the old sample, appending only to history is the normal outcome.
- **Verification**: in an isolated database, query a known device and a nonexistent device by ID. Then make the second write throw an exception and check that the first appended history also rolled back, the original snapshot is unchanged, and no uncommitted data was pushed. Storage doubles can only verify call order; actual rollback requires a database test.

## Backend owns PostgreSQL and TimescaleDB

New projects use the TimescaleDB extension in the same PostgreSQL database by default. Backend business use cases decide what to write; Repositories within the module handle parameterized reads and writes and call Mappers as needed; `Persistence` handles connections, ORM registration, and transaction support. Edge reports only over MQTT; the frontend and Unity query via REST and receive updates via SignalR; neither connects to the database directly. Keep the existing database layout, and verify the extension version and Code First support approach before creating tables.

| Purpose | Recommended storage | Read/write rules |
|---|---|---|
| Device registries, bindings, tasks, commands, and occupancy | Ordinary PostgreSQL tables | Update by business identifier and version. Advance only after a receipt is correlated with the command; do not infer action completion from historical curves |
| Edge local state | Machine in memory | Hold observations and quality from the current run; wait for new observations after restart. The communication service re-establishes the connection session |
| Backend real-time queries | `MachineManager` in-memory snapshot | REST and SignalR share the same version, retaining the last valid value, original sampling time, and latest quality; do not create a separate current-state table |
| Historical observations | TimescaleDB [hypertables](https://www.tigerdata.com/docs/learn/hypertables/understand-hypertables) | Store device, property, value, unit, quality, session, sequence, sampling time, and receive time. Define the time partition basis explicitly; without a sampling time, do not pass off the receive time as the sampling time |

**History storage is off by default.** New projects store no observation history by default and keep only in-memory real-time state. Only when a project explicitly requests history curves, traceability, or analysis should storage be added for specific devices and properties; do not build in advance a configuration system for “whether to store each property”, and do not store every frame or save all snapshots periodically by default. When there is no retention requirement, real-time queries and pushes do not depend on database writes. Necessary business records such as tasks, commands, occupancy, and alarms are still stored under their respective transaction rules.

**Disconnected display** exposes the last trusted value, original sampling time, and current quality by default. Under site agreements, some properties may appear unknown in the real-time view. Do not zero out persisted records or overwrite the sampling time with the reconnection time. Restore the live flag for each property separately once a fresh, valid observation arrives for it.

**Restart verification**: when only position is displayed, enter 12.3 m and verify that the real-time query and push show it and that the number of observation writes to the database is zero. After clearing memory, the real-time position is unknown. If history retention is separately required, query the most recent trusted sample as needed and display “Last 12.3 m, waiting for a new observation” without refreshing the original sampling time. A heartbeat alone does not restore the live value. After a new observation of 0 m arrives with the correct binding and valid quality, the live value becomes 0 m; late history query results must not overwrite it.

**When history curves are needed**, reuse the [ship loader observation sample](../messaging/receipts.md). In this example, retain D03's boom extension samples. When times are trustworthy, query by UTC sampling time, filter by site, device, property, and a left-closed, right-open interval, sort by time, and limit the number of rows returned per request. First support raw sample queries; add time-bucket aggregation once statistical requirements arise. Missing measurements do not participate in valid-value averages.

For the offline assertion, use the 12.3 m sample with sequence number 105: both the current query and a history query covering that instant should return 12.3 m. Then add an earlier 104 sample from the same session; two rows are visible in history while the current value remains 105. Use a storage double only when verifying the use case; use an isolated test database whenever actual SQL and hypertables are involved.

## Categorized Retransmission and Task Reconciliation

Complete all forward business flows first; do not build an offline retransmission mechanism in advance. When implementing it later, if the offline cache is full, retain existing entries and reject new ones; do not overwrite old data, and do not block PLC communication or safety handling. This applies only to the offline cache and does not change the convention of waiting asynchronously when an ordinary consumer queue is full. Mechanical safety checks are not postponed.

When Backend and Edge lose connectivity, first block new starts for affected tasks and retain occupancy. Edge keeps monitoring and the authorized stop path. Only when PLC communication is normal, the site permits it, and interlocks are valid may the PLC independently complete the current action already started; if protection trips or the device loses communication, follow the site safety procedure. Retransmission must not block safety-related communication.

**The Edge offline cache uses process memory only by default**; it does not write local files and does not introduce SQLite or another database. The cache belongs to the instance and must not be cleared when the MQTT session is rebuilt. Entries not yet sent are lost when the process exits or power is lost; records already committed by Backend are unaffected. After restart, collect anew; missing events cannot be inferred from the current snapshot. When a receipt is missing, retain the last provable stage and occupancy; do not resend or continue work.

| Data | Handling during loss of connectivity and reconnection |
|---|---|
| Normal real-time state | Resume periodic full reporting of the latest snapshot, retaining sampling time and quality; do not replay frames as real-time state. Messages already enqueued are still validated in order. |
| Historical samples | Cache and retransmit as required by the project; write only history and do not trigger real-time scheduling. |
| Alarm occurrence and clearing, task results, command receipts | Edge caches and retransmits them, preserving the original occurrence time, device, and event identifier, and deduplicates by the original task, step, and command correlation. Retain both occurrence and clearing; do not send only the final state. |
| Start commands | Not treated as retransmission data. Do not resend unacknowledged commands on reconnection, restart, queue recovery, or receipt of a late receipt. |

When task control is in use, Backend saves the fact of the interruption, and both before scheduling and before Edge writes, check whether the original task is still authorized to execute. Check old queue entries one by one; do not let them through merely because connectivity is restored. Restoring communication and collection does not resume the original task and does not generate a replacement order or draft.

- **Pending reconciliation**: evidence is insufficient or contradictory; retain occupancy. A heartbeat, echo, or completion of a single step cannot substitute for whole-task completion evidence.
- **Completed or failed**: record completed only after verifying the whole-task objective was achieved; record failed only after confirming termination midway without achieving the objective. Verified work is settled only once. Neither outcome can substitute for evidence that the machine has stopped and resources are released.
- **Work remains**: after verifying on-site safety, only authorized central-control personnel manually create a new task for the remaining work, using a new task number. Before starting, re-verify the device, control authority, mode, interlocks, feedback freshness, and occupancy. The original task provides no resume entry point.

## Offline verification of unfinished tasks and late receipts

For projects with task control only. Use a persistence double to save site A's unfinished task T37, its current step, D1's occupancy of W1, and command C42. In the old session, D1 already performed one local write and was expecting action 17 but observed only echo 16. The saved stage is `WrittenLocally`. S1 is in the same warehouse as D1; D2 is in another warehouse.

| Replay step | Expected observation |
| --- | --- |
| Discard Edge and Backend memory, keep the simulated database and driver call history, and reinitialize the instances | Read the original task and step, and mark them for reconciliation. The command stage remains `WrittenLocally`; whether the PLC accepted it and whether the machine completed remain unknown. |
| Establish a new session, receive only a heartbeat, then redeliver C42 | The task does not advance; D1's cumulative start writes remain 1 and D2's are 0. W1 occupancy still belongs to the original task, and S1 cannot start. |
| Inject a late echo 17 from the old session, then inject it again | An old-session echo cannot serve as valid confirmation for the new session. Retain the original evidence for reconciliation; the command stage, occupancy, and write count are all unchanged. |
| Simulate a restart again | Re-query task, command, and occupancy history, and check the driver call records. There are no new starts, duplicate settlements, or brief release of occupancy. |

If a real project is missing local write records, do not infer `WrittenLocally` from the fact that the command was enqueued. Retain the last provable stage and reconcile separately. Even with valid acceptance evidence that can be uniquely correlated, mechanical completion still requires independent verification. The above offline steps verify only software behavior and cannot prove actual field device state.

## Initialization, gap filling, and upgrades

**Table structures are maintained entirely by SqlSugar Code First from entities.** New projects use Code First to create tables, add columns, and create entity-declared indexes; do not maintain a separate set of hand-written table-creation or upgrade scripts. After entity changes, Code First applies the schema changes; verify the actual table names, column names, types, defaults, comments, and constraints in an isolated database. Existing databases keep their original schema management approach.

| Scenario | Implementation and acceptance |
|---|---|
| Empty database | Create tables and indexes from entities via SqlSugar Code First, then import dictionaries, warehouses, devices, and bindings in order; validate parent entries before importing child entries. |
| Import | Keep the site manifest external; first validate version, duplicate keys, and references. Fill gaps by business unique key; do not reset existing calibration, inventory, or tasks, and do not delete devices just because the manifest lacks a row. If a D1 binding conflicts, retain the original value, report it, and block commissioning. |
| Routine startup | The runtime account checks key tables and bindings and reconciles open tasks; it does not reload seeds or automatically continue issuing commands. When the schema changes, Code First applies and validates it, avoiding unconditional changes on every startup. |
| Upgrade of a live system | First verify that the backup can be restored, and rehearse entity differences and old-version compatibility on a copy. Let Code First apply schema updates and verify the result; on failure, stop exposing affected capabilities and restore according to the rehearsal plan. |

Isolated verification: importing twice keeps row counts unchanged; after deleting a dictionary entry that is allowed to be refilled, it can be restored, while values changed on site are preserved. Unknown inventory and device states must not be seeded as zero or idle.

## The same receipt can advance only once

Keep external computation outside the transaction and retain the task and configuration version. The following is a parameterized SQL fragment, assuming feedback provenance, allowed transitions, and completion evidence have been verified. Bind parameters via the ORM and read the actual affected row count.

```sql
UPDATE job_step
SET state = @nextState, revision = revision + 1
WHERE site_id = @site AND warehouse_no = @warehouse AND device_id = @device
  AND task_id = @task AND step_id = @step AND command_id = @command
  AND state = @expectedState AND revision = @revision;
```

- **Inside the transaction**: continue only if exactly one row matched; on zero rows, re-read to distinguish a duplicate from a conflict, and roll back with an alarm on multiple rows. Write the unique event and the actual settlement in the same transaction; add an outbox only when reliable notification is needed. Do not wait for the PLC inside the transaction.
- **Occupancy**: for same-warehouse mutual exclusion, contend for the single shared occupancy record keyed by site and warehouse; releasing it must verify the owner, version, and actual release condition. A per-device in-process lock cannot block another device in the same warehouse or another replica; lease expiry does not prove the machine has stopped.
- **After commit**: then update the cache and publish. If committed but not published, restore the notification from the persisted record and deduplicate by event number; if sent but the result is unrecorded, verify the field state first and do not replay mechanical actions directly. Receiving completion while stopping only enters reconciliation and does not dispatch the next step.

Verify that two concurrent updates to the same version settle only once; after injecting a commit failure, the cache is unchanged and no notification is sent. A database rollback cannot undo external actions.
