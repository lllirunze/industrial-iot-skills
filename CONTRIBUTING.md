# How to add a development convention

Provide "scenario, recommended practice, counterexample, exceptions, and how to verify it." For example: **Use a nullable value when a position measurement is missing, rather than defaulting to zero, because zero may represent the origin; verify with a missing sample and a true-zero sample.**

Responsibilities and protocol semantics belong to architecture; implementation patterns and templates to development; assertions and release criteria to quality; and failure evidence to troubleshooting. Make changes only in the primary owner's area; when mechanical boundaries are involved, also check the four entry points for consistency. Rules distinguish industry standards, team preferences, and site facts, and must not include real credentials, addresses, internal paths, or unauthorized code.

Index new resources with relative links from the package entry point. When changing routing, add one example that should trigger a skill and one that should not, run the validation commands in the README, and state compatibility and unverified scope. Do not add mandatory dependencies or automatic installation steps for small changes.

## Maintainer releases

Each stable release comes from a single commit merged into `master`: the `x.y.z` in `package.json`, `industrial-iot-skills@x.y.z` on npm, and the GitHub release tag `vx.y.z` correspond one-to-one. Stable releases do not include a prerelease suffix; later commits on `master` remain development previews and do not automatically affect published versions.

### Initial setup

- Add an Actions secret named `NPM_TOKEN` to the GitHub repository settings. It must have permission to publish the `industrial-iot-skills` package and must not be committed to the repository. The release workflow publishes with `NPM_TOKEN` and uses GitHub OIDC to generate npm provenance.
- Confirm that the package name and publishing account are available on npm; the repository uses the [MIT License](LICENSE) at its root. License changes are explicitly decided by the maintainers; the release script does not modify the license automatically.
- The release workflow runs CI, verifies metadata, executes `npm publish --access public --provenance`, and then creates a GitHub Release from the same release notes. Do not manually publish a separate package from a different commit.

### Publish a new version

1. Decide the new version number; update `version` in [package.json](package.json) and the version heading at the top of [CHANGELOG.md](CHANGELOG.md) together, writing it as `## x.y.z · YYYY-MM-DD`; "Unreleased" must not remain. Place the new version's notes at the top of the file; also change the hard-coded stable release examples in the README to this version.
2. Run validation from the repository root:

   ```powershell
   dotnet test ./tests/Skills.Tests
   pwsh -NoProfile -File ./tests/Copy-Skills.Tests.ps1
   node --test tests/install.test.cjs tests/release.test.cjs
   node scripts/check-release.cjs vx.y.z
   ```

3. Commit and push `master`, and confirm that CI passes. The release tag must point to the verified commit; then create and push an annotated release tag:

   ```powershell
   git tag -a vx.y.z -m "vx.y.z"
   git push origin vx.y.z
   ```

4. In the GitHub Actions `Release` workflow, confirm that all three steps—CI, npm publication, and GitHub Release—have succeeded. Then use `npm view industrial-iot-skills@x.y.z version dist.integrity` to verify the version and digest, and check the same release tag in GitHub Releases.

Do not modify or reuse a published version number or release tag. When a defect is found, publish a new patch version; if npm publication succeeded but GitHub Release creation failed, create the missing Release from the release notes for that release tag, and do not republish to npm. Maintainers change versions and create release tags explicitly; version numbers are not currently bumped automatically, and users are not given silent updates.

After users install a fixed version, they update explicitly with npm's `@latest --update`. The updater handles only skills in the installation record and verifies the original file hashes; it refuses to overwrite local modifications, which require a backup and manual migration first. The local `Copy-Skills.ps1` is a separate offline entry point and does not write an installation record.
