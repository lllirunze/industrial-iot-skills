const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { spawnSync } = require('node:child_process');

test('项目安装、预览和跨目录冲突', t => {
  const cwd = fs.mkdtempSync(join(tmpdir(), 'iot skills-'));
  t.after(() => fs.rmSync(cwd, { recursive: true, force: true }));
  const checkInstall = (expected, ...args) => {
    const result = spawnSync(process.execPath, [join(__dirname, '../scripts/install.cjs'), ...args], {
      cwd, encoding: 'utf8',
    });
    assert.ifError(result.error);
    assert.equal(result.status, expected,
      `install.cjs ${args.join(' ')} exited with ${result.status}\n${result.stderr}${result.stdout}`);
  };

  checkInstall(0, '--dry-run');
  checkInstall(1, '--unknown');
  assert.deepEqual(fs.readdirSync(cwd), []);
  checkInstall(0, '--agents', 'development');
  const skill = join(cwd, '.agents/skills/development');
  assert.ok(fs.existsSync(join(skill, 'assets/editorconfig/.editorconfig.example')));
  fs.writeFileSync(join(skill, 'SKILL.md'), 'local');
  checkInstall(1);
  checkInstall(1, '--agents');
  assert.equal(fs.readFileSync(join(skill, 'SKILL.md'), 'utf8'), 'local');
  assert.deepEqual(fs.readdirSync(join(cwd, '.agents/skills')), ['development']);
  assert.ok(!fs.existsSync(join(cwd, '.dsh')));

  fs.renameSync(skill, join(cwd, 'backup'));
  const conflict = skill + '.md';
  fs.writeFileSync(conflict, 'local');
  checkInstall(1);
  fs.unlinkSync(conflict);
  checkInstall(0);
  assert.deepEqual(fs.readdirSync(join(cwd, '.dsh/skills')).sort(),
    ['architecture', 'development', 'quality', 'troubleshooting']);
});
