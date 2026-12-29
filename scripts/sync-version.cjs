const fs = require('node:fs');
const { join } = require('node:path');
const { versionFromTag } = require('./check-release.cjs');

function syncVersion(tag, root = join(__dirname, '..')) {
  const version = versionFromTag(tag);
  const path = join(root, 'package.json');
  const pkg = JSON.parse(fs.readFileSync(path, 'utf8'));
  if (pkg.private || pkg.name !== 'industrial-iot-skills') {
    throw new Error('Unexpected or private package.');
  }
  const current = versionFromTag(pkg.version).split('.').map(BigInt);
  const next = version.split('.').map(BigInt);
  const index = next.findIndex((part, i) => part !== current[i]);
  if (index === -1 || next[index] < current[index]) return;

  pkg.version = version;
  fs.writeFileSync(path, JSON.stringify(pkg, null, 2) + '\n');
}

if (require.main === module) syncVersion(process.argv[2]);

module.exports = { syncVersion };
