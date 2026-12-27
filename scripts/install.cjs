#!/usr/bin/env node
const fs = require('node:fs');
const { join } = require('node:path');
const { homedir } = require('node:os');
const { createHash } = require('node:crypto');
const { version } = require('../package.json');

const manifestName = '.industrial-iot-skills.json';
const flags = [
  '--agents',
  '--dry-run',
  '--update',
];

function stat(path) {
  // lstat also detects broken links so writes cannot follow a link outside the project.
  return fs.lstatSync(path, {
    throwIfNoEntry: false,
  });
}

function filesOf(folder) {
  const files = {};
  const visit = (directory, prefix) => {
    const entries = fs
      .readdirSync(directory, {
        withFileTypes: true,
      })
      .sort((left, right) => left.name.localeCompare(right.name));
    for (const entry of entries) {
      const relative = prefix ? `${prefix}/${entry.name}` : entry.name;
      const path = join(directory, entry.name);
      if (entry.isDirectory()) {
        visit(path, relative);
      } else if (entry.isFile()) {
        files[relative] = createHash('sha256').update(fs.readFileSync(path)).digest('hex');
      } else {
        throw new Error('Skill packages may contain only regular files and directories: ' + path);
      }
    }
  };
  visit(folder, '');
  return files;
}

function differingFiles(expected, actual) {
  return [...new Set([
    ...Object.keys(expected),
    ...Object.keys(actual),
  ])]
    .sort()
    .filter(file => expected[file] !== actual[file]);
}

function readManifest(path) {
  const item = stat(path);
  if (!item) {
    return null;
  }
  if (!item.isFile()) {
    throw new Error('Install record is not a regular file: ' + path);
  }
  let manifest;
  try {
    manifest = JSON.parse(fs.readFileSync(path, 'utf8'));
  } catch {
    throw new Error('Cannot parse install record: ' + path);
  }
  if (
    !manifest ||
    manifest.schemaVersion !== 1 ||
    typeof manifest.version !== 'string' ||
    !manifest.skills ||
    typeof manifest.skills !== 'object' ||
    Array.isArray(manifest.skills)
  ) {
    throw new Error('Invalid install record format: ' + path);
  }
  for (const record of Object.values(manifest.skills)) {
    if (
      !record ||
      !record.files ||
      typeof record.files !== 'object' ||
      Array.isArray(record.files) ||
      Object.values(record.files).some(hash => typeof hash !== 'string')
    ) {
      throw new Error('Invalid install record format: ' + path);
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
    fs.rmSync(temporary, {
      force: true,
    });
  }
}

function copyBundle(source, name, destination) {
  fs.mkdirSync(destination);
  const bundle = join(source, name);
  for (const entry of fs.readdirSync(bundle)) {
    fs.cpSync(join(bundle, entry), join(destination, entry), {
      recursive: true,
      force: false,
      errorOnExist: true,
    });
  }
}

function nextManifest(records) {
  const skills = {};
  for (const name of Object.keys(records).sort()) {
    skills[name] = records[name];
  }
  return {
    schemaVersion: 1,
    version,
    skills,
  };
}

function checkHostPaths(root) {
  for (const host of [
    '.dsh',
    '.agents',
  ]) {
    const folder = join(root, host, 'skills');
    for (const path of [
      join(root, host),
      folder,
    ]) {
      const item = stat(path);
      if (item && !item.isDirectory()) {
        throw new Error('Target is not a regular directory: ' + path);
      }
    }
  }
}

function installNew(options) {
  const {
    root,
    source,
    available,
    names,
    selected,
    hostDir,
    manifestPath,
    manifest,
    dryRun,
  } = options;
  if (manifest && manifest.version !== version) {
    throw new Error(
      `Existing installation is version ${manifest.version}; use --update to update to ${version}.`
    );
  }
  for (const name of names) {
    if (!available.includes(name) || !stat(join(source, name, 'SKILL.md'))?.isFile()) {
      throw new Error('Unknown argument or missing skill entry: ' + name);
    }
  }
  for (const host of [
    '.dsh',
    '.agents',
  ]) {
    for (const name of names) {
      const path = join(root, host, 'skills', name);
      if (stat(path) || stat(path + '.md')) {
        throw new Error(
          'A skill with the same name already exists; cancelling the whole batch: ' + path
        );
      }
    }
  }

  const records = {
    ...(manifest ? manifest.skills : {}),
  };
  for (const name of names) {
    records[name] = {
      files: filesOf(join(source, name)),
    };
  }
  const folder = join(hostDir, 'skills');
  if (!dryRun) {
    fs.mkdirSync(folder, {
      recursive: true,
    });
  }
  for (const name of names) {
    const destination = join(folder, name);
    if (!dryRun) {
      copyBundle(source, name, destination);
    }
    console.log(dryRun ? 'Preview' : 'Installed', destination);
  }
  if (!dryRun) {
    writeManifest(manifestPath, nextManifest(records));
  }
  if (selected.length) {
    return;
  }
  console.log(`${dryRun ? 'Preview version' : 'Installed version'} ${version}`);
}

function updateInstall(options) {
  const {
    source,
    available,
    selected,
    skillsDir,
    hostDir,
    manifestPath,
    manifest,
    dryRun,
  } = options;
  if (selected.length) {
    throw new Error(
      '--update updates all installed skills as a batch and cannot be combined with skill names.'
    );
  }
  if (!manifest) {
    throw new Error(
      'No installation record found; cannot update safely. Back up and move out the old skills first, then install the requested version.'
    );
  }
  const names = Object.keys(manifest.skills).sort();
  if (!names.length) {
    throw new Error('No skills in install record: ' + manifestPath);
  }

  const records = {};
  for (const name of names) {
    if (!available.includes(name) || !stat(join(source, name, 'SKILL.md'))?.isFile()) {
      throw new Error(
        'The new version does not contain an installed skill; cancelling the whole batch: ' + name
      );
    }
    const destination = join(skillsDir, name);
    if (!stat(destination)?.isDirectory()) {
      throw new Error(
        'Installed skill directory is missing; cancelling the whole batch: ' + destination
      );
    }
    const changed = differingFiles(manifest.skills[name].files, filesOf(destination));
    if (changed.length) {
      throw new Error(
        `Local files do not match the installation record; cancelling the whole batch: ${name}/${changed.join(`, ${name}/`)}. ` +
          'Back up and move out all skill directories recorded for this host and the installation record, then reinstall.'
      );
    }
    records[name] = {
      files: filesOf(join(source, name)),
    };
  }

  if (manifest.version === version) {
    console.log('Already up to date: ' + version);
    return;
  }
  if (dryRun) {
    for (const name of names) {
      console.log('Preview update', join(skillsDir, name) + ` (${manifest.version} → ${version})`);
    }
    return;
  }

  const temporary = fs.mkdtempSync(join(hostDir, '.industrial-iot-skills-update-'));
  let keepTemporary = false;
  try {
    const stage = join(temporary, 'new');
    const backup = join(temporary, 'old');
    fs.mkdirSync(stage);
    for (const name of names) {
      copyBundle(source, name, join(stage, name));
    }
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
          fs.rmSync(join(skillsDir, name), {
            recursive: true,
            force: true,
          });
        }
        for (const name of moved.reverse()) {
          fs.renameSync(join(backup, name), join(skillsDir, name));
        }
      } catch (restoreError) {
        keepTemporary = true;
        throw new Error(
          `Update failed and automatic restore did not finish: ${error.message}; the original installation backup is at ${backup}, ` +
            `restore error: ${restoreError.message}`
        );
      }
      throw new Error('Update failed; the original installation was restored: ' + error.message);
    }
  } finally {
    if (!keepTemporary) {
      fs.rmSync(temporary, {
        recursive: true,
        force: true,
      });
    }
  }
  for (const name of names) {
    console.log('Updated', join(skillsDir, name) + ` (${manifest.version} → ${version})`);
  }
}

function install(args) {
  const root = process.cwd();
  if (fs.realpathSync(root) === fs.realpathSync(homedir())) {
    throw new Error('Run this in the target project root, not in the user home directory.');
  }
  const unknownFlag = args.find(arg => arg.startsWith('--') && !flags.includes(arg));
  if (unknownFlag) {
    throw new Error('Unknown argument: ' + unknownFlag);
  }

  const source = join(__dirname, '..', 'skills');
  const available = fs
    .readdirSync(source, {
      withFileTypes: true,
    })
    .filter(entry => entry.isDirectory())
    .map(entry => entry.name);
  const selected = [...new Set(args.filter(arg => !arg.startsWith('--')))];
  const names = selected.length ? selected : available;
  const host = args.includes('--agents') ? '.agents' : '.dsh';
  const hostDir = join(root, host);
  const manifestPath = join(hostDir, manifestName);
  const dryRun = args.includes('--dry-run');

  checkHostPaths(root);
  const manifest = readManifest(manifestPath);
  const options = {
    root,
    source,
    available,
    selected,
    names,
    hostDir,
    manifestPath,
    manifest,
    dryRun,
    skillsDir: join(hostDir, 'skills'),
  };
  if (args.includes('--update')) {
    updateInstall(options);
  } else {
    installNew(options);
  }
}

try {
  install(process.argv.slice(2));
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
