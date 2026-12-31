# Decide the Edge–PLC boundary

For a new machine, agree on the two flows before choosing libraries. The following are team defaults, not properties of TCP. Deployed wire contracts and site safety rules take precedence.

| Decision | Owner | Evidence to request |
|---|---|---|
| Which peer connects? | Edge TCP session owner; client by default, listener when required | Bound device, permitted peer, endpoint, role, retry and timeout policy |
| When is data sent? | Each direction independently: periodic, event-driven or both | A timeline of reports, requests, responses and heartbeats, including permitted silence |
| Where does one frame end? | Communication module applying the selected protocol | Header, length coverage, maximum, integrity variant and recovery rule; a split frame and two adjacent frames |
| What do bytes mean? | Versioned machine protocol | Separate input/output **body** layouts, offsets, reserves, order, scale, missing codes and a known sample |
| Who changes state? | Bound machine owns observations, business decisions and outgoing state | Current/previous snapshot, source, validity, version and control authority |

Inbound: one reader per session → complete checked frame → body → typed observation → machine snapshot. Outbound: machine intent → independent snapshot → body → envelope → single writer. Do not infer a request/response pair from arrival order. If correlation is unavailable, agree on allowed concurrency first. A passive monitor needs no control writes.

Keep connection and logging settings separate from machine-specific protocol settings. Change a point offset without changing the socket service; reverse the connection role without changing the meaning of a position. For a fixed-layout compatibility rule, only a complete body can be padded or truncated. Never interpret absent bytes as observed zeros or interlock evidence.

## Acceptance sketch

Draw an event snapshot at speed 100, a change to 120 and a pending periodic tick. Unless the protocol says otherwise the event retains 100, the tick samples 120 at dispatch, and both writes are serialized. This is not permission to repeat an action. Recheck authorization and one-shot intent at dispatch.

Disconnect before the next tick. No offline backlog, automatic replay or inferred completion. Keep pending command evidence and occupancy. Retain stale telemetry for diagnosis only. The first new valid sample restores that measurement and initializes edge detection; it does not reconstruct downtime. Verify that event-only silence is not mistaken for a failed heartbeat and that a live socket alone cannot enable a start.
