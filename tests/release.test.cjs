const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { releaseNotes } = require('../scripts/check-release.cjs');

function fixture(t, { version = '0.2.0', private: isPrivate = false, changelog } = {}) {
  const root = fs.mkdtempSync(join(tmpdir(), 'iot skills release-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  fs.writeFileSync(join(root, 'package.json'), JSON.stringify({
    name: 'industrial-iot-skills', version, ...(isPrivate ? { private: true } : {}),
  }));
  fs.writeFileSync(join(root, 'CHANGELOG.md'), changelog ?? [
    '# Changelog', '',
    '## 0.2.0 · 2026-12-27', '', '- Next release.', '',
    '## 0.1.0 · 2026-12-26', '', '- Stable release.', '- Second item.', '',
  ].join('\n'));
  return root;
}

test('extracts matching notes when release tag, version, and changelog agree', t => {
  const notes = releaseNotes('v0.2.0', fixture(t));
  assert.equal(notes, '- Next release.');
});

test('rejects mismatched tags, unreleased versions, and private packages', t => {
  assert.throws(() => releaseNotes('v0.1.0', fixture(t)), /Tag v0\.1\.0 does not match package\.json version 0\.2\.0/);
  assert.throws(() => releaseNotes('v0.2.0', fixture(t, { private: true })), /private/);
  assert.throws(() => releaseNotes('v0.1.0', fixture(t, {
    version: '0.1.0', changelog: '# Changelog\n\n## 0.1.0 · Unreleased\n\n- Not shipped yet.\n',
  })), /released date/);
  assert.throws(() => releaseNotes('v0.1.0', fixture(t, {
    version: '0.1.0',
    changelog: '# Changelog\n\n## 0.1.0 · 2026-12-26\n\n## 0.0.9 · 2026-12-20\n\n- Old version.\n',
  })), /no change notes/);
});
