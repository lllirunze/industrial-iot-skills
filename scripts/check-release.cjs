#!/usr/bin/env node
const fs = require('node:fs');
const { join } = require('node:path');

function versionFromTag(tag) {
  if (typeof tag !== 'string' || !/^v?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(tag)) {
    throw new Error('Expected a stable release tag: x.y.z or vx.y.z.');
  }
  return tag.replace(/^v/, '');
}

// Prepare the release checkout; only the version is synced separately after publication.
function prepareRelease(tag, event, root = join(__dirname, '..')) {
  const version = versionFromTag(tag);
  const release = event.release;
  if (
    event.action !== 'published' ||
    release?.tag_name !== tag ||
    release.draft !== false ||
    release.prerelease !== false
  ) {
    throw new Error('Expected a published stable GitHub Release matching the checked-out tag.');
  }
  const date = new Date(release.published_at).toISOString().slice(0, 10);
  const notes = release.body?.trim() || `See the [GitHub Release](${release.html_url}).`;
  const packagePath = join(root, 'package.json');
  const pkg = JSON.parse(fs.readFileSync(packagePath, 'utf8'));
  if (pkg.private || pkg.name !== 'industrial-iot-skills') {
    throw new Error('Unexpected or private package.');
  }
  pkg.version = version;

  const logPath = join(root, 'CHANGELOG.md');
  const log = fs.readFileSync(logPath, 'utf8');
  const entries = log.split(/^## (?=\d+\.\d+\.\d+ · )/m);
  const history = entries.slice(1).filter(entry => !entry.startsWith(`${version} · `));
  const current = `${version} · ${date}\n\n${notes}\n\n`;
  fs.writeFileSync(logPath, [
    entries[0],
    current,
    ...history,
  ].join('## '));
  fs.writeFileSync(packagePath, JSON.stringify(pkg, null, 2) + '\n');
}

function releaseNotes(tag, root = join(__dirname, '..')) {
  const pkg = JSON.parse(fs.readFileSync(join(root, 'package.json'), 'utf8'));
  if (pkg.private === true) {
    throw new Error('package.json is still private; it cannot be published.');
  }
  if (!/^\d+\.\d+\.\d+$/.test(pkg.version)) {
    throw new Error('package.json version is not a stable x.y.z version: ' + pkg.version);
  }
  if (versionFromTag(tag) !== pkg.version) {
    throw new Error(`Tag ${tag} does not match package.json version ${pkg.version}.`);
  }

  const changelog = fs.readFileSync(join(root, 'CHANGELOG.md'), 'utf8');
  const first = [...changelog.matchAll(/^## (.+)$/gm)][0];
  if (!first) {
    throw new Error('CHANGELOG.md has no version entries.');
  }
  const heading = first[1].trim();
  const prefix = pkg.version + ' · ';
  const date = heading.startsWith(prefix) ? heading.slice(prefix.length).trim() : '';
  const parsed = new Date(`${date}T00:00:00Z`);
  if (
    !/^\d{4}-\d{2}-\d{2}$/.test(date) ||
    Number.isNaN(parsed.getTime()) ||
    parsed.toISOString().slice(0, 10) !== date
  ) {
    throw new Error(
      `CHANGELOG.md must start with a released date (YYYY-MM-DD) for ${pkg.version}; found ${heading}.`
    );
  }
  const rest = changelog.slice(first.index + first[0].length);
  const next = rest.search(/^## \d+\.\d+\.\d+ · /m);
  const notes = rest.slice(0, next < 0 ? undefined : next).trim();
  if (!notes) {
    throw new Error(`CHANGELOG.md has no change notes for ${pkg.version}.`);
  }
  return notes;
}

if (require.main === module) {
  try {
    const args = process.argv.slice(2);
    if (args.includes('--prepare')) {
      prepareRelease(args[0], JSON.parse(fs.readFileSync(process.env.GITHUB_EVENT_PATH, 'utf8')));
    }
    const notes = releaseNotes(args[0]);
    if (args.includes('--notes')) {
      process.stdout.write(notes + '\n');
    } else {
      console.log('Release check passed: ' + args[0]);
    }
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}

module.exports = {
  releaseNotes,
  prepareRelease,
  versionFromTag,
};
