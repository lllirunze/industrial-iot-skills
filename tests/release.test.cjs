const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { syncVersion } = require('../scripts/sync-version.cjs');
const {
  releaseNotes,
  prepareRelease,
  versionFromTag,
} = require('../scripts/check-release.cjs');

function fixture(t, {
  version = '0.2.0',
  private: isPrivate = false,
  changelog,
} = {}) {
  const root = fs.mkdtempSync(join(tmpdir(), 'iot skills release-'));
  t.after(() =>
    fs.rmSync(root, {
      recursive: true,
      force: true,
    })
  );
  fs.writeFileSync(
    join(root, 'package.json'),
    JSON.stringify({
      name: 'industrial-iot-skills',
      version,
      ...(isPrivate
        ? {
            private: true,
          }
        : {}),
    })
  );
  fs.writeFileSync(
    join(root, 'CHANGELOG.md'),
    changelog ??
      [
        '# Changelog',
        '',
        '## 0.2.0 · 2026-12-27',
        '',
        '- Next release.',
        '',
        '## 0.1.0 · 2026-12-26',
        '',
        '- Stable release.',
        '- Second item.',
        '',
      ].join('\n')
  );
  return root;
}

test('sync advances numerically and preserves source metadata and changelog', t => {
  const root = fixture(t, { version: '0.9.9' });
  const log = fs.readFileSync(join(root, 'CHANGELOG.md'), 'utf8');
  for (const tag of ['v0.10.0', '0.10.1', '1.0.0']) {
    syncVersion(tag, root);
    assert.deepEqual(JSON.parse(fs.readFileSync(join(root, 'package.json'))), {
      name: 'industrial-iot-skills',
      version: tag.replace(/^v/, ''),
    });
    assert.equal(fs.readFileSync(join(root, 'CHANGELOG.md'), 'utf8'), log);
  }
});

test('sync skips retries and older releases without rewriting the manifest', t => {
  const root = fixture(t, { version: '1.10.2' });
  const path = join(root, 'package.json');
  const original = fs.readFileSync(path, 'utf8');
  for (const tag of ['v1.10.2', '1.10.1', '1.9.99', '0.99.99']) {
    syncVersion(tag, root);
    assert.equal(fs.readFileSync(path, 'utf8'), original);
  }
  assert.throws(() => syncVersion('2.0.0-rc.1', root), /stable release tag/);
  assert.throws(() => syncVersion('2.0.0', fixture(t, { private: true })), /private/);
});

test('extracts matching notes when release tag, version, and changelog agree', t => {
  const notes = releaseNotes('v0.2.0', fixture(t));
  assert.equal(notes, '- Next release.');
});

test('published tag overrides source version and supplies npm changelog without duplicate entries', t => {
  const root = fixture(t);
  for (const tag of [
    '0.2.0',
    'v1.2.3',
  ]) {
    const body = '## Changes\n\n- Updated package.\n\n## Usage\n\nRun `npx`.';
    const release = {
      tag_name: tag,
      draft: false,
      prerelease: false,
      body,
      published_at: '2026-12-28T00:00:00Z',
    };
    prepareRelease(
      tag,
      {
        action: 'published',
        release,
      },
      root
    );
    assert.equal(releaseNotes(tag, root), body);
    assert.equal(
      JSON.parse(fs.readFileSync(join(root, 'package.json'))).version,
      tag.replace(/^v/, '')
    );
    const log = fs.readFileSync(join(root, 'CHANGELOG.md'), 'utf8');
    assert.equal(log.match(/^## 0\.2\.0 · /gm).length, 1);
    assert.match(log, /Stable release/);
  }
});

test('rejects invalid tags, mismatched events, drafts and pre-releases before writing', t => {
  for (const tag of [
    '0.2',
    'v01.2.3',
    '1.2.3-rc.1',
    '1.2.3+meta',
    'latest',
  ]) {
    assert.throws(() => versionFromTag(tag), /stable release tag/);
  }
  const root = fixture(t);
  const release = {
    tag_name: '1.0.0',
    draft: false,
    prerelease: false,
  };
  for (const change of [
    {
      draft: true,
    },
    {
      prerelease: true,
    },
    {
      tag_name: '2.0.0',
    },
  ]) {
    assert.throws(
      () =>
        prepareRelease(
          '1.0.0',
          {
            action: 'published',
            release: {
              ...release,
              ...change,
            },
          },
          root
        ),
      /published stable/
    );
  }
  assert.throws(
    () =>
      prepareRelease(
        '1.0.0',
        {
          action: 'edited',
          release,
        },
        root
      ),
    /published stable/
  );
  assert.equal(releaseNotes('0.2.0', root), '- Next release.');
});

test('rejects mismatched tags, unreleased versions, and private packages', t => {
  assert.throws(
    () => releaseNotes('v0.1.0', fixture(t)),
    /Tag v0\.1\.0 does not match package\.json version 0\.2\.0/
  );
  assert.throws(
    () =>
      releaseNotes(
        'v0.2.0',
        fixture(t, {
          private: true,
        })
      ),
    /private/
  );
  assert.throws(
    () =>
      releaseNotes(
        'v0.1.0',
        fixture(t, {
          version: '0.1.0',
          changelog: '# Changelog\n\n## 0.1.0 · Unreleased\n\n- Not shipped yet.\n',
        })
      ),
    /released date/
  );
  assert.throws(
    () =>
      releaseNotes(
        'v0.1.0',
        fixture(t, {
          version: '0.1.0',
          changelog:
            '# Changelog\n\n## 0.1.0 · 2026-12-26\n\n## 0.0.9 · 2026-12-20\n\n- Old version.\n',
        })
      ),
    /no change notes/
  );
});
