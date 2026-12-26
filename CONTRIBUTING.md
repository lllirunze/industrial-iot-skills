# 如何增加一条开发规范

提供「场景、推荐写法、反例、例外、如何验证」。例如：**位置缺测时用可空值，不默认填零，因为零可能代表原点；用缺测与真实零两个样本验证。**

职责和协议语义归 architecture，写法和模板归 development，断言和放行标准归 quality，故障证据归 troubleshooting。只改主要归属处，涉及机械边界再检查四个入口是否一致。规则区分行业标准、团队偏好和现场事实，不带入真实凭据、地址、内部路径或未授权代码。

新增资源从本包入口用相对链接索引。修改路由时补一个应触发和一个不应触发的例子，运行 README 中的两条验证命令，说明兼容性和未验证范围。不要为小改动增加必装依赖或自动安装步骤。

## 维护者发布

稳定版由同一个已合入 `master` 的提交产生：`package.json` 的 `x.y.z`、npm 的 `industrial-iot-skills@x.y.z` 和 GitHub 标签 `vx.y.z` 一一对应。稳定版不含预发布后缀；`master` 的后续提交仍是开发预览，不会自动影响已发布版本。

### 首次准备

- 在 GitHub 仓库设置中添加 Actions secret `NPM_TOKEN`。它需要有发布 `industrial-iot-skills` 包的权限，不要提交到仓库。发布工作流用 `NPM_TOKEN` 发布，并用 GitHub OIDC 生成 npm provenance。
- 确认 npm 上的包名与发布账号可用；仓库采用根目录 [MIT 许可证](LICENSE)，许可证变更由维护者明确决定，发布脚本不会自动修改。
- 发布工作流会运行 CI、核对元数据、执行 `npm publish --access public --provenance`，再按同一份变更说明创建 GitHub Release。不要手工另发一个不同提交的包。

### 发布新版本

1. 确定新版本号，同步修改 [package.json](package.json) 的 `version` 和 [CHANGELOG.md](CHANGELOG.md) 顶部的版本标题，写成 `## x.y.z · YYYY-MM-DD`，不得保留“未发布”。新版本说明放在文件最上方；README 中写死的稳定版示例也改为本次版本。
2. 在仓库根目录完成验证：

   ```powershell
   dotnet test ./tests/Skills.Tests
   pwsh -NoProfile -File ./tests/Copy-Skills.Tests.ps1
   node --test tests/install.test.cjs tests/release.test.cjs
   node scripts/check-release.cjs vx.y.z
   ```

3. 提交并推送 `master`，确认 CI 通过。标签必须指向已验证的提交，然后创建并推送带注释的标签：

   ```powershell
   git tag -a vx.y.z -m "vx.y.z"
   git push origin vx.y.z
   ```

4. 在 GitHub Actions 的 `Release` 工作流中确认 CI、npm 发布和 GitHub Release 三步都成功。再用 `npm view industrial-iot-skills@x.y.z version dist.integrity` 核对版本与摘要，并在 GitHub Releases 查看同一标签。

不要修改或重用已发布的版本号和标签。发现缺陷时发布新的补丁版本；如果 npm 已成功而 GitHub Release 创建失败，按该标签的变更说明补建 Release，不要重复发布 npm。维护者显式改版本、打标签；当前不自动升级版本号，也不给使用者静默更新。

使用者安装固定版本后用 npm 的 `@latest --update` 主动更新。更新器只处理安装记录中的技能并校验原文件哈希；本地有改动时拒绝覆盖，需要先备份并手动迁移。本地 `Copy-Skills.ps1` 是独立离线入口，不写安装记录。
