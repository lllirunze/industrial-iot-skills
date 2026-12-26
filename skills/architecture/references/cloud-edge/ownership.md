# Who decides, who executes

Applies when a site backend coordinates multiple machines. First confirm on-site mode switching, the exclusive writer, the network-loss policy, and responsibility for the emergency stop; unknowns cannot be guessed by software.

| Role | Decision it owns | Not responsible for |
|---|---|---|
| Operator client / upper-level system | Submit intent and display evidence and rejection reasons | Replacing authorization with button visibility |
| Site backend | Device registry, permissions, resource contention, tasks, and settlement | Relying on network timing to execute precise pulses |
| Edge instance | Validate the target, convert units, handshake, collect, and report | Changing warehouses on its own, dispatching orders, or restarting a prior action |
| PLC / electrical | Execute timing, interlocks, and feedback per the agreed protocol | Proving whole-order completion with a single acceptance bit |
| Safety system | Implement safety functions according to the risk assessment and obtain independent acceptance | Being effective only while the ordinary application is online |

**Deployment selection**: By default, one Backend maintains multiple one-to-one bindings between Edge instances and devices. All instances share one release package, with instance identity, device ID, machine type, point table version, and driver configured separately. Even when instances share a gateway host, isolate each instance's connections, queues, receipts, sequence numbers, and state. A PLC has only one approved writer at a time; before switching, isolate the old instance — changing only the client ID is not enough.

**Initial onboarding (provisional)**: Design new projects around the administrator pre-registering the device registry in Backend; confirm this during implementation against the site's existing device registry and onboarding process, and do not develop automatic registration or approval workflows by default. During onboarding, verify the device number, machine type, and Edge binding. Replay one registered and one unregistered device offline; only a matching report may update the formal state of the corresponding device, and the first report itself does not grant control ownership.

**Where changes belong**: Adding another machine of the same model only adds the device registry entry, identity, connection reference, and calibration; changing the point table layout or handshake fields changes the corresponding machine type's `Machines/<MachineType>/Protocol/`; changing the underlying communication library changes `Communication/Tcp/`; changing machine-type business logic changes Machines; and if completion evidence or the meaning of measurement changes, redefine the capabilities and contract. Take the intersection of the capabilities approved by the site and actually supported by Edge, then validate the mode and occupancy. Reject unsupported capabilities explicitly rather than using an empty implementation that returns success.

## Loss of connectivity and recovery

The following is the team's default policy when there is operational control, not shutdown procedures for all machinery. Personnel and machinery safety take priority; on-site safety protections and interlocks always apply.

**Implementation order**: First complete all positive-path business flows, then implement offline buffering and retransmission as needed. When the buffer is full, retain existing data and reject new cache entries. Safety checks and constraints against accidental startup apply from the outset.

1. **Backend and Edge lose connectivity, while Edge and PLC still communicate normally**: Backend marks the Edge as disconnected, blocks related scheduling, and retains occupancy. Edge continues monitoring, buffers critical events, and retains the authorized stop path. Only when the site has approved it and the PLC can execute safely on its own may Edge allow the current action already in progress to complete. A pre-queued next step must not start either. Do not insist on completion when a protective function triggers.
2. **PLC is also unreachable or the action boundary is unclear**: The permission above does not apply. Block new starts and handle existing actions according to the site-approved safety procedures; do not infer from a timeout that the equipment has stopped.
3. **Communication is restored**: The Edge offline buffer uses process memory only by default. Normal state is reported at each interval as the latest snapshot; historical samples are retransmitted as needed. Retain the original occurrence time and correlation identifiers for alarm occurrence and clearing, task results, and command receipts; after reconnection within the same process, retransmit them and reconcile for duplicates. A process restart or power loss discards buffered data not yet sent, so complete history cannot be promised. Historical evidence must not serve as real-time feedback or trigger actions, and unconfirmed commands are not replayed.
4. **Reconcile the original task; do not resume it**: Mark it completed only with whole-order completion evidence; mark it failed only when mid-task termination and failure to achieve the target are confirmed, while retaining verified results. When evidence is insufficient or conflicting, leave it pending reconciliation. A terminal task state does not prove that the machinery has come to rest; verify on-site conditions separately before releasing occupancy.
5. **Create a new task for the remaining work**: After verifying identity, control ownership, mode, interlocks, fresh feedback, and resource conditions, authorized control-room staff manually create a new task according to the remaining work. Do not create tasks or drafts automatically, and do not provide an entry point for resuming after confirmation. If resuming becomes necessary in the future, the team and site must first evaluate it jointly. Starting a new task still requires re-validating safety conditions.

**Verification**: Simulate S1 and D1 under site A's W1 contending for the same resource, with a same-model D2 at W2. In a fake driver, confirm that at most one request acquires W1 and that D2 receives zero writes; restarting D1 does not take over another instance's waiting item. Warehouse-level mutual exclusion is a convention in this example; in practice, partition by physical conflicts such as shared tracks or workstations.

## Deployment method is decided on site

New projects do not prescribe a uniform deployment method; it is determined by the site environment, existing infrastructure, and delivery requirements. Do not require Docker, Windows Service, or any particular process host by default. HTTP or HTTPS is likewise not uniformly mandatory; decide according to the site's deployment requirements. Regardless of the deployment method, site configuration is kept outside the program package, and modifications take effect only after the affected instance is restarted and validation passes. Until the site has explicit deployment requirements, do not introduce container orchestration or additional operational components in advance.

## When site configuration takes effect

By team convention, Backend and Edge keep site-tunable parameters outside the program package and manage them independently per instance. When replacing a DLL or single-file executable, preserve site configuration. Secrets are supplied by a controlled secret source.

**Every configuration file change requires restarting the affected program instance, and takes effect only after startup validation passes.** The same rule applies to log levels, single-file size, and reporting intervals. At runtime, always use the startup snapshot and never restart automatically because a file changed.

| Configuration source | What it maintains |
|---|---|
| Each instance's `appsettings.json` | Basic configuration such as logging and MQTT. For Edge, it also includes PLC connections, instance and device IDs, machine type, point table version, and driver |
| `Config/<MachineType>Config.json` | Business parameters specific to this machine type. For example, the scraper's `Config/ScraperConfig.json` stores chain-speed display precision and does not duplicate the device binding |
| Database | Runtime records and task parameters that require approval or version traceability. Snapshot task parameters according to business rules to avoid maintaining the same field in both files and the database |

Before startup, distinguish required and optional items according to the enabled capabilities. Edge identity, device binding, machine type, point table version, driver, and required communication targets must be explicit. When they are missing or conflicting, block startup of the businesses that depend on them, while retaining independently functioning diagnostics, monitoring, and authorized stop paths. When auxiliary items such as log level are missing, explicit defaults may be used.

Modify both files for one instance while offline, confirm that both categories of parameters retain their original values before restart, and then restart and validate; only that instance uses the new values.
