#!/usr/bin/env node
const fs = require('node:fs');
const { join } = require('node:path');

function releaseNotes(tag, root = join(__dirname, '..')) {
  const pkg = JSON.parse(fs.readFileSync(join(root, 'package.json'), 'utf8'));
  if (pkg.private === true) throw new Error('package.json 仍为 private，不能发布。');
  if (!/^\d+\.\d+\.\d+$/.test(pkg.version)) {
    throw new Error('package.json 的版本不是稳定的 x.y.z 版本：' + pkg.version);
  }
  if (tag !== 'v' + pkg.version) {
    throw new Error(`标签 ${tag} 与 package.json 版本 ${pkg.version} 不一致，应为 v${pkg.version}。`);
  }

  const changelog = fs.readFileSync(join(root, 'CHANGELOG.md'), 'utf8');
  const first = [...changelog.matchAll(/^## (.+)$/gm)][0];
  if (!first) throw new Error('CHANGELOG.md 缺少版本记录。');
  const heading = first[1].trim();
  const prefix = pkg.version + ' · ';
  const date = heading.startsWith(prefix) ? heading.slice(prefix.length).trim() : '';
  const parsed = new Date(`${date}T00:00:00Z`);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(parsed.getTime())
    || parsed.toISOString().slice(0, 10) !== date) {
    throw new Error(`CHANGELOG.md 顶部必须是 ${pkg.version} 的已发布日期（YYYY-MM-DD），当前为 ${heading}。`);
  }
  const rest = changelog.slice(first.index + first[0].length);
  const next = rest.search(/^## /m);
  const notes = rest.slice(0, next < 0 ? undefined : next).trim();
  if (!notes) throw new Error(`CHANGELOG.md 的 ${pkg.version} 没有变更说明。`);
  return notes;
}

if (require.main === module) {
  try {
    const args = process.argv.slice(2);
    const notes = releaseNotes(args[0]);
    if (args.includes('--notes')) process.stdout.write(notes + '\n');
    else console.log('发布检查通过：' + args[0]);
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}

module.exports = { releaseNotes };
