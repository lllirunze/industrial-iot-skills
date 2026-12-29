# Feature Delivery Self-Check

Fill this in by stage. For anything not verified, state why; for anything not applicable, state the basis. Initially, cover only the positive-path closed loop and relevant hard constraints; later items are not prerequisites for every development task.

## This Implementation

- [ ] User goal and scope: ___; basis, version, and adjacent implementation: ___; out of scope: ___.
- [ ] When module collaboration is involved, the rule is maintained by ___ and other modules call it through ___. New dependencies are acyclic; existing behavior ___ has been verified with ___.
- [ ] Normal sample ___ → expected ___ → actual ___; when fixing a defect, retain the regression test, record results before and after the fix, and re-run the normal flow.
- [ ] Minimal change; each independent business class has its own file; test by business path. Explain stages, units and missing values in XML comments, not unit suffixes on physical quantities.
- [ ] For changed public contracts, compare OpenAPI, `docs/mqtt.md` or `docs/signalr.md` with captured offline JSON. Exercise old/new readers and writers, explicit nulls versus zero and false, and empty collections. Version incompatible changes; obtain approval before creating missing documents.
- [ ] Verified isolation target and stop conditions: ___; actual verification commands and results: ___; unverified items: ___.

## Check Immediately When Machinery or Data Is Involved

- [ ] Identity, site, binding, control ownership, feedback, and occupancy all have a basis; when uncertain, block startup and preserve authorized stop and fault handling.
- [ ] Record the last confirmed stage ___; while unconfirmed, there are no duplicate actions, mis-sent commands, early releases, or duplicate settlements. Log and skip bad frames; invalid values must not masquerade as zero.
- [ ] When changing configuration or the database, list the effective scope, conflicts, and recovery path: ___; no credentials are leaked.

## Follow-up Hardening and Handoff

- [ ] Select concurrency, out-of-order, disconnect, restart, resource exhaustion, log correlation, and rollback drills according to risk: ___.
- [ ] Handoff summary: changes ___; prohibited behavior ___; results and verification level ___; remaining risks, owners, and next steps ___.
