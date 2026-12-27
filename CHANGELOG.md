# Changelog

## 0.2.0 · 2026-12-27

- Publish to npm only after a stable GitHub Release passes CI. Pushing commits or tags, saving drafts, and publishing pre-releases do not publish to npm.
- Derive the npm package version from the Release tag (`0.2.0` or `v0.2.0`) and include the Release notes in the packaged changelog without writing back to `master`.
- Refresh the README with npm, Node.js, CI, release, and license badges. Add regression tests for release validation and installer updates.

## 0.1.0 · 2026-12-26

- architecture: Select the minimal architecture for on-site needs and provide digital twin and action evidence cards.
- development: Positive-path-first C# development, formatting configuration examples, and protocol and data integration guides.
- quality: Provide behavior baselines, regression matrices, commissioning acceptance, and stop conditions.
- troubleshooting: Reconstruct a timeline from the same command, distinguishing facts, inferences, and the unknown.
- New project framework defaults: safety first; retransmit by data type after loss of connectivity, and do not resume interrupted tasks; keep real-time state in memory only and do not save observation history by default; use SqlSugar Code First for table creation; standardize REST paths, HTTP methods, pagination, and responses; enable authentication as needed and enable API documentation and health checks by default; code reuse, inheritance, and naming conventions.
- Small tools and scripts are kept separately under `tool/` at the repository root: organize them into subdirectories by function, primarily use simple scripts, and exclude them from the main C# project's solution, build, tests, and deployment; commit only shareable tools, and write all generated results to `tool/output/`, which is ignored by `.gitignore`. Deployment for new projects is decided on site.
- Releases: npm versions, GitHub release tags, and release notes correspond one-to-one; installation records the version and file hashes, `--update` updates installed skills, and the whole batch is rejected rather than overwritten when local modifications are found.
- License: MIT, allowing others to use, modify, and distribute it.

This release introduces the four short names for the first time. Check for skills with the same names before installation. This is the first public release through npm and GitHub Releases; no existing business project has been migrated.
