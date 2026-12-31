<h1 align="center">Industrial IoT Skills</h1>

<p align="center">
  <a href="https://www.npmjs.com/package/industrial-iot-skills"><img alt="npm version" src="https://img.shields.io/npm/v/industrial-iot-skills?logo=npm"></a>
  <a href="https://nodejs.org/en/download"><img alt="Required Node.js version" src="https://img.shields.io/node/v/industrial-iot-skills?logo=nodedotjs"></a>
  <a href="https://github.com/lllirunze/industrial-iot-skills/actions/workflows/ci.yml"><img alt="CI" src="https://img.shields.io/github/actions/workflow/status/lllirunze/industrial-iot-skills/ci.yml?branch=master&amp;label=CI"></a>
  <a href="https://github.com/lllirunze/industrial-iot-skills/releases/latest"><img alt="GitHub Release" src="https://img.shields.io/github/v/release/lllirunze/industrial-iot-skills?logo=github"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/npm/l/industrial-iot-skills"></a>
</p>

English-language skill packages for developers building a C# industrial digital twin project from scratch or taking one over. The four skills are independent and answer questions using project facts; no site point table is built in. **Get one observable result working first, then harden it according to risk.**

## Start with one requirement

| What you want to do now | Entry point | What you can ask |
|---|---|---|
| Decide how to build it | [architecture](skills/architecture/SKILL.md) | One warehouse, two vehicles: start with read-only position monitoring. Give me the minimal C# directory structure, responsibility diagram, and first acceptance case; don't write code yet. |
| Turn rules into code | [development](skills/development/SKILL.md) | Using only offline samples, decode big-endian `00 7B` at 0.1 meters per count as 12.3 meters, with `FFFF` indicating a missing measurement. Write C# and tests, without connecting to a PLC. |
| Prove that a change is reliable | [quality](skills/quality/SKILL.md) | Review only the subscriber: could reconnection cause it to register twice? Provide code evidence and simulated cases, and do not change files. |
| Diagnose a problem that has already occurred | [troubleshooting](skills/troubleshooting/SKILL.md) | D1 is waiting for action 17, but the log only shows echo 16. What is the last confirmed point, and what should we check first? |

Development scope defaults to `Backend` and `Edge` only. The frontend and Unity submit requests and read snapshots and history through the REST API, and receive device status and command progress through [SignalR](skills/development/references/messaging/signalr.md), so no periodic polling is required. Backend maintains PostgreSQL business data, keeps real-time state only in memory by default, and saves observation history to TimescaleDB as needed; it sends and receives MQTT messages bidirectionally. Edge communicates bidirectionally with a PLC over TCP.

New projects default to one `Backend` connecting to multiple `Edge` instances, each bound to one machine. The instances share a release package and, at startup, select the machine-type business logic, PLC point table protocol, and communication driver from configuration. Both ends publish and subscribe over MQTT; first agree on the [message contract](skills/architecture/references/data-and-contracts/evidence.md), then extract shared types as needed. See [ten core architecture principles](skills/architecture/references/system-design/principles.md), [project structure and object responsibilities](skills/architecture/references/system-design/boundaries.md), and [machine-type assembly](skills/development/references/device-integration/drivers.md).

For a new project, the recommended order is to first get "a simulated observation → current state → query display → tests" working, then add simulated actions. For an existing project, first pin down the inputs and outputs, extract one rule as needed, and do not format the whole codebase along the way. Leave retries, retransmission, performance tuning, and similar work until there is an actual need; real control must not omit authorization, target validation, mutual exclusion, and feedback evidence.

Java developers moving to C# can first read [C# conventions](skills/development/references/languages/csharp/conventions.md), [project organization](skills/development/references/engineering/implementation.md), and [formatting and naming examples](skills/development/assets/editorconfig/.editorconfig.example). The examples do not automatically override the project's build or editor configuration.

## Communication contracts

For new projects, start with the [wire contract](skills/architecture/references/data-and-contracts/evidence.md). Keep published interfaces compatible; these examples are team defaults, not protocol requirements.

| Boundary | Example |
|---|---|
| [REST](skills/development/references/engineering/api.md) | `GET /list`, `POST /page`, DELETE with a JSON body; six-field results with real HTTP status |
| [MQTT](skills/development/references/messaging/receipts.md) | Backend and Edge share only MQTT types and enums through `src/Contracts/`. QoS 0, no retain or offline replay: events can be lost. |
| [SignalR](skills/development/references/messaging/signalr.md) | `/hubs/v1/realtime` manages subscriptions and pushes one full device state per event. Business requests stay on REST. |

Try the [offline checks](skills/quality/references/testing/contracts.md): follow D03's position through the three channels, then distinguish zero from unavailable. For a discrepancy, [trace the first mismatch](skills/troubleshooting/references/communication/trace.md).

## Edge TCP and PLC point tables

Start with [session and data ownership](skills/architecture/references/cloud-edge/tcp.md). Separate [TCP framing and recovery](skills/development/references/device-integration/tcp.md) from [PLC body layouts and conversion](skills/development/references/device-integration/plc-protocol.md). Run the [offline scraper example](skills/development/references/device-integration/drivers.md#running-the-scraper-collection-flow-tests), then [review the affected cases](skills/quality/references/testing/tcp.md) or [trace an incident](skills/troubleshooting/references/communication/tcp.md). A short socket read is not a short business payload.

## Project layout: always include `docker/`, select services as needed

Every new project gets a root `docker/` beside `src/`, even [without local services](skills/development/assets/docker-empty/README.md). Use [one Compose file and service-specific directories](skills/architecture/references/system-design/middleware.md). The [EMQX and TimescaleDB example](skills/development/assets/docker/README.md) is one possible selection, not a default stack. Docker initializes databases, roles and extensions; Backend owns business migrations. Extra dashboards, [offline delivery](skills/development/references/engineering/docker-offline.md) and application containers require explicit requests. Installing skills never starts services or changes Backend, Edge or Unity publishing.

For persistent services, prepare host directories and explicitly set each listener address in a private per-host `.env`. Existing named volumes are not automatically migrated. The example requires separate MQTT users and device-specific permissions; provisioning and manual database recovery are covered in the runbook. Run `node --test tests/docker.test.cjs` for offline template checks; Compose rendering needs Docker Compose v2 but does not start containers.

## Using the skills in another project

The [npm package](https://www.npmjs.com/package/industrial-iot-skills) gets its version from the stable GitHub Release tag after CI passes. Branch pushes, tags alone, drafts, and pre-releases do not publish to npm. `master` is a development preview.

### Install a stable release

Requires Node.js 18+ with npx. Run from the **target project root** to install all four skills into DSH's `.dsh/skills/`:

```sh
npx --yes industrial-iot-skills@latest
```

When using Codex, use the following command instead; it writes to the project's `.agents/skills/`. This example installs only architecture and development; remove the two names at the end to install all four.

```sh
npx --yes industrial-iot-skills@latest --agents architecture development
```

Choose one of the two commands according to your host. Appending `--dry-run` at the end only previews target paths; npx still downloads and executes the code for that version. Run it only for trusted versions.

For reproducible installs, replace `@latest` with a published version such as `@0.4.0`. Check `npm view industrial-iot-skills versions` first. The [release workflow](CONTRIBUTING.md#maintainer-releases) syncs the published version to `master`, but that branch may also contain unreleased changes.

### Update an installed stable release

From the target project root, run the new version explicitly; there is no silent automatic update:

```sh
npx --yes industrial-iot-skills@latest --update
```

When installed under `.agents`, add `--agents`:

```sh
npx --yes industrial-iot-skills@latest --agents --update
```

`--update` updates all installed skills in one batch according to the target host's installation record and does not add skills. It first verifies that existing files still match their state at installation time; if there are any local modifications, missing files, or extra files, the entire batch stops without overwriting anything. Updates handle only the skills in the original installation record; to add a skill, run the install command for the same version after updating and name the skill explicitly. To roll back to an earlier version, replace `@latest` with the target version number; the same validation protection applies. The installation record is at `.dsh/.industrial-iot-skills.json` or `.agents/.industrial-iot-skills.json`, separate from the skill scanning directories.

### Install offline from a local copy

Requires PowerShell 7. Run from this repository root, replacing the path with an existing target project root (for a Git project, choose the directory containing `.git`):

```powershell
$project = 'D:\Code\MyTwin'
./scripts/Copy-Skills.ps1 -Project $project -WhatIf
./scripts/Copy-Skills.ps1 -Project $project
```

To select only the development skill, use `./scripts/Copy-Skills.ps1 -Project $project -Name development` **instead of** the last line. The script copies only complete packages into the target's `.dsh/skills/`, does not access the network, and does not change global settings. It is an offline add-only entry point and does not write an installation record, so `--update` cannot be used; to update, first back up, then manually move out the old package and copy it again.

### Conflicts and manual migration

Both regular installation and `--update` preflight `.dsh/skills/` and `.agents/skills/`. If a same-name directory or Markdown file already exists, regular installation stops the entire batch and does not overwrite local modifications. Metadata with the same name under different filenames, user-level skills, and custom skills require separate checks. Regular installation is not transactional; after a disk error, first verify what was copied.

If `--update` encounters local modifications, it reports the specific files and leaves the existing installation in place. Back up the local modifications, move out all skill directories listed in that host's installation record together with the installation record itself, then reinstall using the specified version. Directories installed from an unversioned preview or with `Copy-Skills.ps1` have no installation record, so the first migration also requires manually backing up and moving out the old skills first. Before upgrading, read the [changelog](CHANGELOG.md) or the GitHub Release; do not leave backups in the skill scanning directories.

Start a session in the target project, verify the available skill names, then ask, "Using development, explain only how to distinguish a missing measurement from zero, and do not change files." It should explain nullable values, quality, and test samples. DSH Desktop 0.3.0-rc.5 has been verified in this repository to discover and load all four entry points through a project-level `.dsh/skills` directory junction; that local junction is not checked in. A fresh clone of the repository contains only source code; copy it for use using the steps above. Other hosts and remote CLIs have not been verified. Before upgrading, record the source, version, and commit; do not leave backups in the skill scanning directories.

## Offline validation

Installing the skills does not require .NET. When running the repository tests, the test project follows the current .NET SDK's major version; for example, .NET SDK 10 corresponds to `net10.0`. CI validates .NET 8 and 10 separately; other versions can be tried locally. The copy tests require PowerShell 7. The first restore needs a NuGet package source or local cache. No on-site connection is required.

```powershell
dotnet test ./tests/Skills.Tests
./tests/Copy-Skills.Tests.ps1
```

Run `node --test tests/contracts.test.cjs tests/install.test.cjs tests/release.test.cjs` for JSON examples, installation, protection of local edits, release validation and cross-directory conflicts. The .NET suite also exercises the [JSON settings](skills/development/assets/contracts/WireJson.cs).

Test coverage: [independent package checks](tests/Skills.Tests/SkillPackageTests.cs), [C42 command-stage examples](examples/Backend/CommandProgress.cs), [stage assertions](tests/Skills.Tests/CommandProgressTests.cs), temporary-project copying and conflict protection, and installation, update, and release metadata validation. See also [routing and manual acceptance](tests/routing.md). The examples are not control programs and cannot prove that a real device acts only once.

## License

This project uses the [MIT License](LICENSE).

[Changelog](CHANGELOG.md) · [How to add a convention](CONTRIBUTING.md) · [Release](CONTRIBUTING.md#maintainer-releases)
