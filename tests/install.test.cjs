const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { spawnSync } = require('node:child_process');

test('project install, preview, and cross-directory conflicts', t => {
  const cwd = fs.mkdtempSync(join(tmpdir(), 'iot skills-'));
  t.after(() =>
    fs.rmSync(cwd, {
      recursive: true,
      force: true,
    })
  );
  const checkInstall = (expected, ...args) => {
    const result = spawnSync(
      process.execPath,
      [
        join(__dirname, '../scripts/install.cjs'),
        ...args,
      ],
      {
        cwd,
        encoding: 'utf8',
      }
    );
    assert.ifError(result.error);
    assert.equal(
      result.status,
      expected,
      `install.cjs ${args.join(' ')} exited with ${result.status}\n${result.stderr}${result.stdout}`
    );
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
  assert.deepEqual(fs.readdirSync(join(cwd, '.dsh/skills')).sort(), [
    'architecture',
    'development',
    'quality',
    'troubleshooting',
  ]);
  const manifest = JSON.parse(
    fs.readFileSync(join(cwd, '.dsh/.industrial-iot-skills.json'), 'utf8')
  );
  assert.equal(manifest.version, require('../package.json').version);
  assert.deepEqual(Object.keys(manifest.skills).sort(), [
    'architecture',
    'development',
    'quality',
    'troubleshooting',
  ]);
});

function fakePackage(t, version, content) {
  const root = fs.mkdtempSync(join(tmpdir(), 'iot skills package-'));
  t.after(() =>
    fs.rmSync(root, {
      recursive: true,
      force: true,
    })
  );
  fs.mkdirSync(join(root, 'scripts'));
  fs.copyFileSync(join(__dirname, '../scripts/install.cjs'), join(root, 'scripts/install.cjs'));
  fs.writeFileSync(
    join(root, 'package.json'),
    JSON.stringify({
      name: 'industrial-iot-skills',
      version,
    })
  );
  fs.mkdirSync(join(root, 'skills/development'), {
    recursive: true,
  });
  fs.writeFileSync(join(root, 'skills/development/SKILL.md'), content);
  return join(root, 'scripts/install.cjs');
}

test('updates to the requested version, keeps the record, and refuses to overwrite local edits', t => {
  const cwd = fs.mkdtempSync(join(tmpdir(), 'iot skills update-'));
  t.after(() =>
    fs.rmSync(cwd, {
      recursive: true,
      force: true,
    })
  );
  const run = (script, ...args) =>
    spawnSync(process.execPath, [
      script,
      ...args,
    ], {
      cwd,
      encoding: 'utf8',
    });
  const output = result => `exited with ${result.status}\n${result.stderr}${result.stdout}`;
  const old = require('../package.json').version;
  const manifestPath = join(cwd, '.agents/.industrial-iot-skills.json');
  const skill = join(cwd, '.agents/skills/development/SKILL.md');
  let result = run(join(__dirname, '../scripts/install.cjs'), '--agents', 'development');
  assert.equal(result.status, 0, output(result));
  const nextMajor = Number(old.split('.')[0]) + 1;
  const nextVersion = `${nextMajor}.0.0`;
  const next = fakePackage(t, nextVersion, 'new version\n');

  result = run(next, '--agents', '--update', '--dry-run');
  assert.equal(result.status, 0, output(result));
  assert.match(result.stdout, /Preview update/);
  assert.equal(JSON.parse(fs.readFileSync(manifestPath, 'utf8')).version, old);
  assert.notEqual(fs.readFileSync(skill, 'utf8'), 'new version\n');

  result = run(next, '--agents', '--update');
  assert.equal(result.status, 0, output(result));
  assert.match(result.stdout, /Updated/);
  assert.equal(fs.readFileSync(skill, 'utf8'), 'new version\n');
  assert.equal(JSON.parse(fs.readFileSync(manifestPath, 'utf8')).version, nextVersion);
  assert.deepEqual(fs.readdirSync(join(cwd, '.agents')).sort(), [
    '.industrial-iot-skills.json',
    'skills',
  ]);

  result = run(next, '--agents', '--update');
  assert.equal(result.status, 0, output(result));
  assert.ok(result.stdout.includes(`Already up to date: ${nextVersion}`));

  fs.appendFileSync(skill, 'local edit\n');
  result = run(fakePackage(t, `${nextMajor}.0.1`, 'newer version\n'), '--agents', '--update');
  assert.equal(result.status, 1, output(result));
  assert.match(result.stderr, /Local files do not match the installation record/);
  assert.equal(fs.readFileSync(skill, 'utf8'), 'new version\nlocal edit\n');
  assert.equal(JSON.parse(fs.readFileSync(manifestPath, 'utf8')).version, nextVersion);
});
