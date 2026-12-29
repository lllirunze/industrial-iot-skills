# How to add a development convention

Provide "scenario, recommended practice, counterexample, exceptions, and how to verify it." For example: **Use a nullable value when a position measurement is missing, rather than defaulting to zero, because zero may represent the origin; verify with a missing sample and a true-zero sample.**

Responsibilities and protocol semantics belong to architecture; implementation patterns and templates to development; assertions and release criteria to quality; and failure evidence to troubleshooting. Make changes only in the primary owner's area; when mechanical boundaries are involved, also check the four entry points for consistency. Rules distinguish industry standards, team preferences, and site facts, and must not include real credentials, addresses, internal paths, or unauthorized code.

Index new resources with relative links from the package entry point. When changing routing, add one example that should trigger a skill and one that should not, run the validation commands in the README, and state compatibility and unverified scope. Do not add mandatory dependencies or automatic installation steps for small changes.

## Maintainer releases

The published GitHub Release tag is the version source for npm. Use `x.y.z` (for example `0.4.0`); legacy `vx.y.z` tags are also accepted. Both spellings map to the same npm version. Never publish both. After npm publication succeeds, `sync-version` checks out the latest `master` and commits only `package.json` if the published version is newer. The generated changelog entry stays in the npm package. Use GitHub Releases for the full release history.

### Initial setup

- The `sync-version` job requests `contents: write` for `GITHUB_TOKEN`. Branch rules must permit its push to `master` for automatic sync. If direct pushes are prohibited, submit the version change via a pull request instead.
- Add an Actions secret named `NPM_TOKEN` to the GitHub repository settings. It must have permission to publish the `industrial-iot-skills` package and must not be committed to the repository. The release workflow publishes with `NPM_TOKEN` and uses GitHub OIDC to generate npm provenance.
- Confirm that the package name and publishing account are available on npm; the repository uses the [MIT License](LICENSE) at its root. License changes are explicitly decided by the maintainers; the release script does not modify the license automatically.
- Only publishing a non-draft, non-pre-release GitHub Release triggers the npm publishing process. The workflow runs CI against the release commit, verifies metadata, then executes `npm publish --access public --provenance`. Never publish separately from a different commit.

### Publish a new version

1. Pick a new stable version higher than `npm view industrial-iot-skills version`. No manual version bump or changelog edit is required. Prepare the release notes in Markdown.
2. Run validation from the repository root:

   ```powershell
   dotnet test ./tests/Skills.Tests
   pwsh -NoProfile -File ./tests/Copy-Skills.Tests.ps1
   node --test tests/contracts.test.cjs tests/install.test.cjs tests/release.test.cjs
   ```

3. Commit and push `master`, and confirm that CI passes. The release tag must point to the verified commit; then create and push an annotated release tag:

   ```powershell
    git tag -a x.y.z -m "Release x.y.z"
    git push origin refs/tags/x.y.z
   ```

4. Pushing the tag alone does not publish to npm. In GitHub → Releases → Draft a new release, select the existing `x.y.z` tag, enter a title and paste the notes. Leave **Set as a pre-release** unchecked. Choose **Publish release** when ready. The workflow uses the tag, not the title, and includes the release date and body in the npm changelog.
5. Check GitHub Actions → Release for successful CI and npm publication. The GitHub Release is visible before npm publication finishes. Verify with `npm view industrial-iot-skills@x.y.z version dist.integrity` and `npm view industrial-iot-skills dist-tags`.

If publication fails, check npm first. If the version is absent and the failure was transient or credential-related, fix the cause and re-run the failed jobs on the original workflow run. Editing the Release does not trigger publication. Never republish an existing npm version or move a release tag. If the source needs a fix, release a new patch version. Version bumps and user upgrades remain explicit.

If only `sync-version` fails, npm publication has already succeeded. For a concurrent push, re-run **only the failed job** against fresh `master`; never force-push. For a protected branch, run `node scripts/sync-version.cjs x.y.z` on a branch from current `master` using the verified published version and submit only `package.json` for review.

After users install a fixed version, they update explicitly with npm's `@latest --update`. The updater handles only skills in the installation record and verifies the original file hashes; it refuses to overwrite local modifications, which require a backup and manual migration first. The local `Copy-Skills.ps1` is a separate offline entry point and does not write an installation record.
