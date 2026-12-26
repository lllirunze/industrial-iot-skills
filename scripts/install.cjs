#!/usr/bin/env node
const fs = require('node:fs');
const { join } = require('node:path');
const { homedir } = require('node:os');
const { createHash } = require('node:crypto');
const { version } = require('../package.json');

const manifestName = '.industrial-iot-skills.json';
const flags = ['--agents', '--dry-run', '--update'];

function stat(path) {
  // lstat 也能识别失效的链接，避免沿链接写到项目外。
  return fs.lstatSync(path, { throwIfNoEntry: false });
}

function filesOf(folder) {
  const files = {};
  const visit = (directory, prefix) => {
    const entries = fs.readdirSync(directory, { withFileTypes: true })
      .sort((left, right) => left.name.localeCompare(right.name));
    for (const entry of entries) {
      const relative = prefix ? `${prefix}/${entry.name}` : entry.name;
      const path = join(directory, entry.name);
      if (entry.isDirectory()) visit(path, relative);
      else if (entry.isFile()) {
        files[relative] = createHash('sha256').update(fs.readFileSync(path)).digest('hex');
      } else throw new Error('技能包只支持普通文件和目录：' + path);
    }
  };
  visit(folder, '');
  return files;
}

function differingFiles(expected, actual) {
  return [...new Set([...Object.keys(expected), ...Object.keys(actual)])].sort()
    .filter(file => expected[file] !== actual[file]);
}

function readManifest(path) {
  const item = stat(path);
  if (!item) return null;
  if (!item.isFile()) throw new Error('安装记录不是普通文件：' + path);
  let manifest;
  try {
    manifest = JSON.parse(fs.readFileSync(path, 'utf8'));
  } catch {
    throw new Error('无法解析安装记录：' + path);
  }
  if (!manifest || manifest.schemaVersion !== 1 || typeof manifest.version !== 'string'
    || !manifest.skills || typeof manifest.skills !== 'object' || Array.isArray(manifest.skills)) {
    throw new Error('安装记录格式无效：' + path);
  }
  for (const record of Object.values(manifest.skills)) {
    if (!record || !record.files || typeof record.files !== 'object' || Array.isArray(record.files)
      || Object.values(record.files).some(hash => typeof hash !== 'string')) {
      throw new Error('安装记录格式无效：' + path);
    }
  }
  return manifest;
}

function writeManifest(path, manifest) {
  const temporary = `${path}.${process.pid}.tmp`;
  try {
    fs.writeFileSync(temporary, JSON.stringify(manifest, null, 2) + '\n');
    fs.renameSync(temporary, path);
  } finally {
    fs.rmSync(temporary, { force: true });
  }
}

function copyBundle(source, name, destination) {
  fs.mkdirSync(destination);
  const bundle = join(source, name);
  for (const entry of fs.readdirSync(bundle)) {
    fs.cpSync(join(bundle, entry), join(destination, entry), {
      recursive: true, force: false, errorOnExist: true,
    });
  }
}

function nextManifest(records) {
  const skills = {};
  for (const name of Object.keys(records).sort()) skills[name] = records[name];
  return { schemaVersion: 1, version, skills };
}

function checkHostPaths(root) {
  for (const host of ['.dsh', '.agents']) {
    const folder = join(root, host, 'skills');
    for (const path of [join(root, host), folder]) {
      const item = stat(path);
      if (item && !item.isDirectory()) throw new Error('目标不是普通目录：' + path);
    }
  }
}

function installNew(options) {
  const { root, source, available, names, selected, hostDir, manifestPath, manifest, dryRun } = options;
  if (manifest && manifest.version !== version) {
    throw new Error(`已有安装版本为 ${manifest.version}，请使用 --update 更新到 ${version}。`);
  }
  for (const name of names) {
    if (!available.includes(name) || !stat(join(source, name, 'SKILL.md'))?.isFile()) {
      throw new Error('未知参数或缺少技能入口：' + name);
    }
  }
  for (const host of ['.dsh', '.agents']) {
    for (const name of names) {
      const path = join(root, host, 'skills', name);
      if (stat(path) || stat(path + '.md')) throw new Error('同名技能已存在，整批取消：' + path);
    }
  }

  const records = { ...(manifest ? manifest.skills : {}) };
  for (const name of names) records[name] = { files: filesOf(join(source, name)) };
  const folder = join(hostDir, 'skills');
  if (!dryRun) fs.mkdirSync(folder, { recursive: true });
  for (const name of names) {
    const destination = join(folder, name);
    if (!dryRun) copyBundle(source, name, destination);
    console.log(dryRun ? '预览' : '已安装', destination);
  }
  if (!dryRun) writeManifest(manifestPath, nextManifest(records));
  if (selected.length) return;
  console.log(`${dryRun ? '预览版本' : '已安装版本'} ${version}`);
}

function updateInstall(options) {
  const { source, available, selected, skillsDir, hostDir, manifestPath, manifest, dryRun } = options;
  if (selected.length) throw new Error('--update 会整批更新已安装的技能，不能同时指定技能名。');
  if (!manifest) {
    throw new Error('没有找到安装记录，不能安全更新。请先备份并移出旧技能，再安装指定版本。');
  }
  const names = Object.keys(manifest.skills).sort();
  if (!names.length) throw new Error('安装记录中没有技能：' + manifestPath);

  const records = {};
  for (const name of names) {
    if (!available.includes(name) || !stat(join(source, name, 'SKILL.md'))?.isFile()) {
      throw new Error('新版本缺少已安装的技能，整批取消：' + name);
    }
    const destination = join(skillsDir, name);
    if (!stat(destination)?.isDirectory()) throw new Error('缺少已安装的技能目录，整批取消：' + destination);
    const changed = differingFiles(manifest.skills[name].files, filesOf(destination));
    if (changed.length) {
      throw new Error(`本地文件与安装记录不一致，整批取消：${name}/${changed.join(`、${name}/`)}。`
        + '请先备份并移出该宿主安装记录中的全部技能目录和安装记录，再重新安装。');
    }
    records[name] = { files: filesOf(join(source, name)) };
  }

  if (manifest.version === version) {
    console.log('已是最新版本 ' + version);
    return;
  }
  if (dryRun) {
    for (const name of names) console.log('预览更新', join(skillsDir, name) + `（${manifest.version} → ${version}）`);
    return;
  }

  const temporary = fs.mkdtempSync(join(hostDir, '.industrial-iot-skills-update-'));
  let keepTemporary = false;
  try {
    const stage = join(temporary, 'new');
    const backup = join(temporary, 'old');
    fs.mkdirSync(stage);
    for (const name of names) copyBundle(source, name, join(stage, name));
    fs.mkdirSync(backup);

    const moved = [];
    const installed = [];
    try {
      for (const name of names) {
        fs.renameSync(join(skillsDir, name), join(backup, name));
        moved.push(name);
      }
      for (const name of names) {
        fs.renameSync(join(stage, name), join(skillsDir, name));
        installed.push(name);
      }
      writeManifest(manifestPath, nextManifest(records));
    } catch (error) {
      try {
        for (const name of installed.reverse()) {
          fs.rmSync(join(skillsDir, name), { recursive: true, force: true });
        }
        for (const name of moved.reverse()) {
          fs.renameSync(join(backup, name), join(skillsDir, name));
        }
      } catch (restoreError) {
        keepTemporary = true;
        throw new Error(`更新失败且自动恢复未完成：${error.message}；原安装备份在 ${backup}，`
          + `恢复错误：${restoreError.message}`);
      }
      throw new Error('更新失败，原安装已恢复：' + error.message);
    }
  } finally {
    if (!keepTemporary) fs.rmSync(temporary, { recursive: true, force: true });
  }
  for (const name of names) {
    console.log('已更新', join(skillsDir, name) + `（${manifest.version} → ${version}）`);
  }
}

function install(args) {
  const root = process.cwd();
  if (fs.realpathSync(root) === fs.realpathSync(homedir())) {
    throw new Error('请在目标项目根目录运行，不能使用用户主目录。');
  }
  const unknownFlag = args.find(arg => arg.startsWith('--') && !flags.includes(arg));
  if (unknownFlag) throw new Error('未知参数：' + unknownFlag);

  const source = join(__dirname, '..', 'skills');
  const available = fs.readdirSync(source, { withFileTypes: true })
    .filter(entry => entry.isDirectory()).map(entry => entry.name);
  const selected = [...new Set(args.filter(arg => !arg.startsWith('--')))];
  const names = selected.length ? selected : available;
  const host = args.includes('--agents') ? '.agents' : '.dsh';
  const hostDir = join(root, host);
  const manifestPath = join(hostDir, manifestName);
  const dryRun = args.includes('--dry-run');

  checkHostPaths(root);
  const manifest = readManifest(manifestPath);
  const options = {
    root, source, available, selected, names, hostDir, manifestPath, manifest, dryRun,
    skillsDir: join(hostDir, 'skills'),
  };
  if (args.includes('--update')) updateInstall(options);
  else installNew(options);
}

try {
  install(process.argv.slice(2));
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
