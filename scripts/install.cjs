#!/usr/bin/env node
const fs = require('node:fs');
const { join } = require('node:path');
const { homedir } = require('node:os');

function install(args) {
  const root = process.cwd();
  if (fs.realpathSync(root) === fs.realpathSync(homedir())) {
    throw new Error('请在目标项目根目录运行，不能使用用户主目录。');
  }

  const source = join(__dirname, '..', 'skills');
  const available = fs.readdirSync(source, { withFileTypes: true })
    .filter(entry => entry.isDirectory()).map(entry => entry.name);
  const selected = [...new Set(args.filter(arg => !['--agents', '--dry-run'].includes(arg)))];
  const names = selected.length ? selected : available;
  const target = args.includes('--agents') ? '.agents' : '.dsh';

  // lstat 也能识别失效的链接，避免沿链接写到项目外。
  const stat = path => fs.lstatSync(path, { throwIfNoEntry: false });
  for (const name of names) {
    if (!available.includes(name) || !stat(join(source, name, 'SKILL.md'))?.isFile()) {
      throw new Error('未知参数或缺少技能入口：' + name);
    }
  }
  for (const host of ['.dsh', '.agents']) {
    const folder = join(root, host, 'skills');
    for (const path of [join(root, host), folder]) {
      const item = stat(path);
      if (item && !item.isDirectory()) throw new Error('目标不是普通目录：' + path);
    }
    for (const name of names) {
      const path = join(folder, name);
      if (stat(path) || stat(path + '.md')) throw new Error('同名技能已存在，整批取消：' + path);
    }
  }

  const folder = join(root, target, 'skills');
  const preview = args.includes('--dry-run');
  if (!preview) fs.mkdirSync(folder, { recursive: true });
  for (const name of names) {
    const destination = join(folder, name);
    if (!preview) {
      // 独占创建技能目录，只向尚不存在的子路径复制，避免 cpSync 报 EEXIST。
      fs.mkdirSync(destination);
      const bundle = join(source, name);
      for (const entry of fs.readdirSync(bundle)) {
        fs.cpSync(join(bundle, entry), join(destination, entry), {
          recursive: true, force: false, errorOnExist: true,
        });
      }
    }
    console.log(preview ? '预览' : '已安装', destination);
  }
}

try {
  install(process.argv.slice(2));
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
