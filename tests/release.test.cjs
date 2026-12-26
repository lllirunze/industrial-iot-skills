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
    '# 变更记录', '',
    '## 0.2.0 · 2026-12-27', '', '- 下一版。', '',
    '## 0.1.0 · 2026-12-26', '', '- 稳定版。', '- 第二项。', '',
  ].join('\n'));
  return root;
}

test('发布标签、版本号与 Changelog 一致时提取对应说明', t => {
  const notes = releaseNotes('v0.2.0', fixture(t));
  assert.equal(notes, '- 下一版。');
});

test('拒绝不一致标签、未发布版本和私有包', t => {
  assert.throws(() => releaseNotes('v0.1.0', fixture(t)), /标签 v0\.1\.0 与 package\.json 版本 0\.2\.0 不一致/);
  assert.throws(() => releaseNotes('v0.2.0', fixture(t, { private: true })), /private/);
  assert.throws(() => releaseNotes('v0.1.0', fixture(t, {
    version: '0.1.0', changelog: '# 变更记录\n\n## 0.1.0 · 未发布\n\n- 还没发。\n',
  })), /已发布日期/);
  assert.throws(() => releaseNotes('v0.1.0', fixture(t, {
    version: '0.1.0',
    changelog: '# 变更记录\n\n## 0.1.0 · 2026-12-26\n\n## 0.0.9 · 2026-12-20\n\n- 旧版。\n',
  })), /没有变更说明/);
});
