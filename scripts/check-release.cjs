#!/usr/bin/env node
const fs = require('node:fs');
const { join } = require('node:path');

function releaseNotes(tag, root = join(__dirname, '..')) {
  const pkg = JSON.parse(fs.readFileSync(join(root, 'package.json'), 'utf8'));
  if (pkg.private === true) throw new Error('package.json is still private; it cannot be published.');
  if (!/^\d+\.\d+\.\d+$/.test(pkg.version)) {
    throw new Error('package.json version is not a stable x.y.z version: ' + pkg.version);
  }
  if (tag !== 'v' + pkg.version) {
    throw new Error(`Tag ${tag} does not match package.json version ${pkg.version}; expected v${pkg.version}.`);
  }

  const changelog = fs.readFileSync(join(root, 'CHANGELOG.md'), 'utf8');
  const first = [...changelog.matchAll(/^## (.+)$/gm)][0];
  if (!first) throw new Error('CHANGELOG.md has no version entries.');
  const heading = first[1].trim();
  const prefix = pkg.version + ' · ';
  const date = heading.startsWith(prefix) ? heading.slice(prefix.length).trim() : '';
  const parsed = new Date(`${date}T00:00:00Z`);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(parsed.getTime())
    || parsed.toISOString().slice(0, 10) !== date) {
    throw new Error(`CHANGELOG.md must start with a released date (YYYY-MM-DD) for ${pkg.version}; found ${heading}.`);
  }
  const rest = changelog.slice(first.index + first[0].length);
  const next = rest.search(/^## /m);
  const notes = rest.slice(0, next < 0 ? undefined : next).trim();
  if (!notes) throw new Error(`CHANGELOG.md has no change notes for ${pkg.version}.`);
  return notes;
}

if (require.main === module) {
  try {
    const args = process.argv.slice(2);
    const notes = releaseNotes(args[0]);
    if (args.includes('--notes')) process.stdout.write(notes + '\n');
    else console.log('Release check passed: ' + args[0]);
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}

module.exports = { releaseNotes };
