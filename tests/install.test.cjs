const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { spawnSync } = require('node:child_process');

test('项目安装、预览和跨目录冲突', t => {
  const cwd = fs.mkdtempSync(join(tmpdir(), 'iot skills-'));
  t.after(() => fs.rmSync(cwd, { recursive: true, force: true }));
  const run = (...args) => {
    const result = spawnSync(process.execPath, [join(__dirname, '../scripts/install.cjs'), ...args], { cwd });
    return result.status;
  };

  assert.equal(run('--dry-run'), 0);
  assert.equal(run('--unknown'), 1);
  assert.deepEqual(fs.readdirSync(cwd), []);
  assert.equal(run('--agents', 'development'), 0);
  const skill = join(cwd, '.agents/skills/development');
  assert.ok(fs.existsSync(join(skill, 'assets/editorconfig/.editorconfig.example')));
  fs.writeFileSync(join(skill, 'SKILL.md'), 'local');
  assert.equal(run(), 1);
  assert.equal(run('--agents'), 1);
  assert.equal(fs.readFileSync(join(skill, 'SKILL.md'), 'utf8'), 'local');
  assert.deepEqual(fs.readdirSync(join(cwd, '.agents/skills')), ['development']);
  assert.ok(!fs.existsSync(join(cwd, '.dsh')));

  fs.renameSync(skill, join(cwd, 'backup'));
  const conflict = skill + '.md';
  fs.writeFileSync(conflict, 'local');
  assert.equal(run(), 1);
  fs.unlinkSync(conflict);
  assert.equal(run(), 0);
  assert.deepEqual(fs.readdirSync(join(cwd, '.dsh/skills')).sort(),
    ['architecture', 'development', 'quality', 'troubleshooting']);
});
