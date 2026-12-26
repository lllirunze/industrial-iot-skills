# Industrial IoT Skills · Repository collaboration guide

This repository maintains English-language skill packages for C# industrial digital twin projects; it is not a device control application. The delivery unit is the entire `skills/<name>/` directory. First read the [README](README.md) and [contribution conventions](CONTRIBUTING.md), then read the relevant skill entry point and consult the materials in its package as needed.

## Choose where to make changes by task

| Problem the user wants to solve | Primary owner | Typical output |
| --- | --- | --- |
| How should the system be built, who has control, and what does an echo mean? | [architecture](skills/architecture/SKILL.md) | Responsibilities, protocol contracts, acceptance evidence |
| The contract is set; how do we implement or fix it? | [development](skills/development/SKILL.md) | C# coding patterns, implementation templates, accompanying tests |
| Is the change reliable, and can it be released? | [quality](skills/quality/SKILL.md) | Read-only review, regression matrix, release criteria |
| The failure has already happened; how far can we confirm it? | [troubleshooting](skills/troubleshooting/SKILL.md) | Read-only evidence collection, timeline, minimum next evidence requirement |

Assign work by intent, not by keywords such as MQTT or PLC. Usually, make changes only in the primary owner's area; when mechanical safety or command evidence is involved, check all four entry points and the [cross-cutting cases](tests/routing.md) one by one.

## Keep each skill independently installable

- `SKILL.md` starts, in order, with `---`, `name: <directory name>`, a single-line non-empty `description: ...`, and `---`. The description must clearly state applicable and excluded scenarios, and the body must retain the `C42` case.
- Put decision steps in the entry point, details in `references/`, and templates and checklists in `assets/`. **Every resource must be indexed directly from the package entry point with a Markdown relative link**, including hidden templates; linking only from secondary documents is not enough. Local links within a package must not point to the repository root or another package.
- New conventions must state the scenario, recommended practice, counterexample, exceptions, and verification method. Distinguish industry standards, team preferences, and site facts; use fictional samples and do not introduce real credentials, addresses, internal paths, or unauthorized code.
- The four entry points are currently pinned by the [package tests](tests/Skills.Tests/SkillPackageTests.cs). When adding, removing, or renaming one, also check the README, routing cases, the copy script's `ValidateSet` and default list, and the name and count assertions in the two test suites.

## Mechanical safety and evidence

Default to offline operation: do not connect to production databases, message brokers, or real PLCs, and do not test-send, resend, reset, or bypass interlocks. When control ownership, target, or feedback is unclear, block new starts while preserving monitoring and authorized stop paths. An ordinary software stop cannot replace an emergency stop.

Use `T37/C42` as the regression baseline: after D1's local write, while waiting for action 17 and seeing only echo 16, the stage must remain at `WrittenLocally`. Do not assert that the PLC accepted the command or did not receive it, and do not redirect it to D2 or release same-warehouse occupancy early. In the teaching protocol, a valid matching echo proves acceptance only; mechanical completion requires independent evidence.

## Validate from the repository root

The test project follows the current .NET SDK major version; CI covers .NET 8 and 10. The copy tests require PowerShell 7. The first restore needs a NuGet package source or cache.

```sh
dotnet test ./tests/Skills.Tests
pwsh -NoProfile -File ./tests/Copy-Skills.Tests.ps1
node --test tests/install.test.cjs tests/release.test.cjs
```

- xUnit checks independent packages and command stages. The [test project](tests/Skills.Tests/Skills.Tests.csproj) compiles `examples/Backend/*.cs` directly; when changing examples, keep the [stage assertions](tests/Skills.Tests/CommandProgressTests.cs) in sync.
- The [copy tests](tests/Copy-Skills.Tests.ps1) use temporary projects; do not try installing into a real project. The [copy script](scripts/Copy-Skills.ps1) must not write to disk under `-WhatIf`, must preflight same-name conflicts in `.dsh/skills` and `.agents/skills`, and only then copy the complete packages into the former without overwriting local modifications.
- Installation tests cover installation records, explicit `--update`, refusal to overwrite local modifications, and release metadata. The installer records versions and file hashes only at installation time; do not pass `master` off as a stable release. For version changes or tagging, follow [Maintainer releases](CONTRIBUTING.md#maintainer-releases); after release, existing release tags must not be moved and version numbers must not be reused.
- When changing routing, add one example that should trigger and one that should not to the [manual acceptance table](tests/routing.md); in a new session, without mentioning the skill name, record the host version, actual selection, and deviations. Automation does not verify host routing, real drivers, occupancy, or mechanical actions. On delivery, state which checks were run, compatibility, and unverified scope.
