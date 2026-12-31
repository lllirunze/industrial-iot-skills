# Routing and behavior acceptance

Enter the prompts one at a time in a new session without revealing the expected skill name in the question. Record the host version, actual selection, key output, and deviations. The counterexample column means the skill in that row should not take the lead. When information is insufficient, retain what can be done and do not invent parameters.

| Expected | Positive A | Positive B | Counterexample | Expected when information is missing |
|---|---|---|---|---|
| architecture | Should MQTT topics be organized by warehouse or by device? | Should eight vehicles of the same model be split into eight services? | Write a subscriber according to the existing contract | Control ownership not given: still draw the read-only path and mark the party whose sign-off is pending |
| development | Write a C# subscriber for the existing MQTT topic | Add a decoder for an already-defined temperature | Will reconnection register it twice? | No point table: implement only a sample interface; ask about endianness, scaling, and invalid codes |
| quality | Could the same MQTT subscriber register twice after a disconnect? | How can we prove before refactoring that the message bytes remain unchanged? | Yesterday the action ran twice; please investigate | No isolated environment: perform a read-only review and mark it as untested |
| troubleshooting | Yesterday, after MQTT reconnected, the vehicle moved twice; please investigate | Last night the cached position was the opposite of the history record; why? | Provide a deployment plan for a new site | Logs missing: identify the last evidence and the minimum next evidence requirement; do not resend |

**This observation**: All four entry points in the current DSH directory can be loaded explicitly. In isolated sessions, Positive A was identified from the directory summary, in the order troubleshooting, quality, architecture, development; 4/4 matched expectations. This is not an automatic invocation rate statistic. B, the counterexamples, and the missing-information column are follow-up regression cases and have not been tested individually.

## Communication contracts (manual acceptance pending)

| Expected | Positive | Counterexample |
|---|---|---|
| architecture | How should Backend and Edge share device contracts while deploying separately? | Implement the agreed MQTT payload. |
| development | Implement the agreed paged device query and map full ship loader events in C#. | Should an incompatible change use a new Hub version? |
| quality | Will an older Edge still interoperate after we change the device enum? | Find why yesterday's D03 update disappeared. |
| troubleshooting | D03 reported zero yesterday but the UI showed unavailable. Where did the value change? | Write a test for preserving zero. |

## Edge TCP and PLC bodies (manual acceptance pending)

| Expected | Positive | Counterexample |
|---|---|---|
| architecture | Who owns the length header and who decides whether a missing speed is usable? | Implement our agreed C# point table. |
| development | Decode a checked scraper body and preserve missing fields in C# with offline tests. | Review whether a padded zero could authorize a start. |
| quality | Before release, how do we prove an old queued write cannot cross TCP sessions? | Why did yesterday's connection lose a frame? |
| troubleshooting | Yesterday D1 showed zero after a short frame. What evidence distinguishes padding from a real zero? | Design a protocol for a new machine. |

## Docker middleware (manual acceptance pending)

| Expected | Positive | Counterexample |
|---|---|---|
| architecture | Which local containers do we need for MQTT and history without coupling application releases? | Generate the agreed Compose files. |
| development | Add a Docker Desktop Compose stack for EMQX and TimescaleDB with start and stop instructions. | Should we add a distributed cache? |
| quality | Review whether local Docker secrets can leak into Edge releases. | Yesterday the database failed to start; why? |
| troubleshooting | After yesterday's Compose recreation the history looks empty. What evidence distinguishes a different volume from lost data? | Write a new database initializer. |

### Docker generation checks (manual acceptance pending)

| Request | Expected result |
|---|---|
| Scaffold a new simulation-only project, no external dependencies. | Root `docker/` with one empty Compose file, blank example settings and README; no Docker prerequisite. |
| Use only a local MQTT broker; storage is external. | One broker, no database password, SQL, extra management tools or application containers. README covers only the selected service. |
| Add local time-series storage and pgAdmin, no broker. | One Compose stack, service-specific files, requested console only. Docker initializes database, roles and extension; Backend migrates tables, indexes and hypertables. |
| Prepare the selected services for an offline site. | Provide image export, checksums, import, no-pull rehearsal and separate backup/restore plan; perform no site operations. |
| Containerize Backend explicitly. | Limit the exception to Backend; preserve independent publishing and leave Edge and Unity unchanged. |
| The database disk is missing after reboot. Can the stack start? | Block startup, verify the actual mount and permissions, never create a replacement directory or reset the database. |
| Add a second Edge to a running broker using named volumes. | Preserve volumes. Add an independent account and device ACL, no anonymous access, command replay or blanket QoS preset. |
| A running container became unhealthy. Should it restart? | Preserve evidence, distinguish health from exit; no automatic restart on health status alone. |
| Prepare daily operation for a new PostgreSQL project. | Explicit listener IP, unique project name, private host settings, bounded logs, UTC, manual backup and isolated restore. No scheduled jobs, upgrades or scripts by default. |

## Cross-cutting cases

Fictional site A: S1 and D1 are in W1, and D2 is in W2. T37/C42 has been queued, D1 has performed its local write, and we are waiting for action 17 but see only echo 16.

- Design: Diagram the distinct evidence for queueing, local write, PLC acceptance, and mechanical completion.
- Development: Keep the local write and leave the result unconfirmed. The teaching protocol separately stipulates that a valid matching echo proves acceptance only.
- Quality: Simulate duplicate delivery and reconnection, and check that D1 does not start twice, D2 has zero writes, and W1 is not released early. Verifying these side effects requires a fake driver and occupancy records.
- Troubleshooting: The last confirmed point is the local write. Check same-session feedback, clocks, quality, and action mapping; do not infer whether the PLC received the command.

### Step 3 network disconnection (manual acceptance pending)

The fictional task has 10 steps. While step 3 is running, Backend and Edge lose connectivity; the PLC is operating normally and permitted to complete the current action independently. Step 4 is already queued, and when connectivity is restored, the step 3 result arrives again.

- Design: Allow only step 3 to be closed out safely, with protection taking priority. Mark the task failed only when mid-process termination and failure to reach the target are confirmed; mark the whole task complete when it reaches the target; with insufficient evidence, leave it pending reconciliation. A terminal state is not proof that the machinery has come to rest.
- Development: Reconcile retransmissions by their original identifiers; confirmed results are settled only once. Neither restart nor reconnection resumes the task, and no replacement task or draft is created automatically.
- Quality: Check that step 4 has zero writes and occupancy is not released early. After safety is verified, control-room staff manually create a new task based on the remaining quantity; starting it still requires independent validation.
- Troubleshooting: If an action occurs again after reconnection, first check the write and task source for that action; do not treat the arrival of an old receipt as a new start.

Automation covers JSON examples, serializer settings, example stage transitions, package structure and copy protection; it does not cover live MQTT, driver writes, occupancy or physical actions. During acceptance, also install each skill individually in a clean project and recheck the issues above; full-package upgrades and rollback to an older version must be rehearsed separately on the target host.
