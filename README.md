# Industrial IoT Skills · 中文版

[![CI](https://github.com/lllirunze/industrial-iot-skills/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/lllirunze/industrial-iot-skills/actions/workflows/ci.yml)

给从零建设或接手 C# 工业数字孪生项目的开发者。四个 Skill 各自独立，用项目事实回答问题，不内置现场点表。**先跑通一个可观察的结果，再按风险加固。**

## 从一句需求开始

| 你现在想做什么 | 入口 | 可以直接问 |
|---|---|---|
| 决定怎么建 | [architecture](skills/architecture/SKILL.md) | 一仓两车，先做只读位置监视。给我最小 C# 目录、职责图和第一条验收用例，先别写代码。 |
| 把规则写成代码 | [development](skills/development/SKILL.md) | 只用离线样本，把大端 `00 7B` 按每计数 0.1 米解成 12.3 米，`FFFF` 表示缺测。写 C# 和测试，不接 PLC。 |
| 证明变更可靠 | [quality](skills/quality/SKILL.md) | 只审查订阅器，重连会不会重复注册？给出代码证据和模拟用例，不改文件。 |
| 定位已经发生的问题 | [troubleshooting](skills/troubleshooting/SKILL.md) | D1 等待动作 17，但日志只有回显 16。最后能确认到哪？下一步先看什么？ |

开发范围默认只有 `Backend` 和 `Edge`。前端与 Unity 通过 REST API 提交请求、读取快照和历史，通过 [SignalR](skills/development/references/messaging/signalr.md) 接收设备状态与命令进度，无需定时查询。Backend 维护 PostgreSQL 业务数据，实时状态默认只在内存，观测历史按需求保存到 TimescaleDB；通过 MQTT 双向收发消息。Edge 通过 TCP 与 PLC 双向通信。

新项目默认由一个 `Backend` 对接多个 `Edge` 实例，每个实例绑定一台机器。各实例共用发布包，启动时按配置选择机型业务、PLC 点表协议和通信驱动。两端通过 MQTT 发布与订阅，先约定[消息契约](skills/architecture/references/data-and-contracts/evidence.md)，按需提取共享类型。参见[十条核心架构原则](skills/architecture/references/system-design/principles.md)、[项目结构与对象职责](skills/architecture/references/system-design/boundaries.md)和[机型装配](skills/development/references/device-integration/drivers.md)。

新项目推荐先做「一条模拟观测 → 当前状态 → 查询显示 → 测试」，再加模拟动作。旧项目先固定输入输出，按需求提取一个规则，不顺手全库格式化。重试、补传、性能调优等留到有实际需求时；真实控制不能省略授权、目标校验、互斥和反馈证据。

从 Java 转 C# 可先读 [C# 写法](skills/development/references/languages/csharp/conventions.md)、[工程组织](skills/development/references/engineering/implementation.md) 和 [格式与命名示例](skills/development/assets/editorconfig/.editorconfig.example)。示例不会自动覆盖项目的编译或编辑器配置。

## 在另一个项目中使用

稳定版以 npm 包版本和 GitHub 的 `v*` 标签发布；`master` 是开发预览，不作为稳定版入口。需要复现同一版本时使用完整版本号，`@latest` 只用于主动更新。

### 安装稳定版

需要带 npx 的 Node.js 18+。在**目标项目根目录**运行，默认把四个完整包安装到 DSH 的 `.dsh/skills/`。下面以 `0.1.0` 为例，安装其他版本时替换版本号。

```sh
npx --yes industrial-iot-skills@0.1.0
```

使用 Codex 时改用下面这条，写入项目的 `.agents/skills/`。这里以只装架构和开发为例，去掉末尾两个名称可安装全部。

```sh
npx --yes industrial-iot-skills@0.1.0 --agents architecture development
```

两条命令按宿主选一条。末尾加 `--dry-run` 只预览目标路径，npx 仍会下载并执行对应版本的代码。仅对可信版本运行。

不经过 npm 也可以直接使用同一版本的 GitHub 标签，例如 `npx --yes "github:lllirunze/industrial-iot-skills#v0.1.0"`。包版本、GitHub 标签和 npm 发布由维护者按[版本发布流程](CONTRIBUTING.md#维护者发布)同步。

### 更新已安装的稳定版

在目标项目根目录主动运行新版本，不提供静默自动更新：

```sh
npx --yes industrial-iot-skills@latest --update
```

安装到 `.agents` 时加 `--agents`：

```sh
npx --yes industrial-iot-skills@latest --agents --update
```

`--update` 按目标宿主的安装记录整批更新已安装的技能，不新增技能。它先校验现有文件是否仍与安装时一致；有任何本地修改、缺失或额外文件就整批停止，不覆盖。更新只处理原安装记录中的技能；要新增技能，更新后用同版本的安装命令写出技能名。回退到较早版本时把 `@latest` 换成目标版本号即可，同样受上述校验保护。安装记录位于 `.dsh/.industrial-iot-skills.json` 或 `.agents/.industrial-iot-skills.json`，与技能扫描目录分开。

### 从本地副本离线安装

PowerShell 7，在本仓库根目录运行，替换为已存在的目标项目根目录（Git 项目选含 `.git` 的目录）：

```powershell
$project = 'D:\Code\MyTwin'
./scripts/Copy-Skills.ps1 -Project $project -WhatIf
./scripts/Copy-Skills.ps1 -Project $project
```

只选开发技能时，用 `./scripts/Copy-Skills.ps1 -Project $project -Name development` **替代**最后一行。脚本只复制完整包到目标的 `.dsh/skills/`，不联网、不改全局设置。它是离线新增入口，不写安装记录，因此不能使用 `--update`；更新时先备份再手动移出旧包并重新复制。

### 冲突与手动迁移

普通安装与 `--update` 都会预检 `.dsh/skills/` 和 `.agents/skills/`。已有同名目录或同名 Markdown 时普通安装整批停止，不会覆盖本地修改。不同文件名但同名元数据、用户级和自定义技能需另核对。普通安装不是事务性的，磁盘错误后先核对已复制内容。

`--update` 遇到本地改动时会报告具体文件并保持原安装；请备份修改，移出该宿主安装记录中的全部技能目录和安装记录后，再用指定版本重新安装。预览版或 `Copy-Skills.ps1` 安装的目录没有安装记录，首次迁移也要先手动备份并移出旧技能。升级前先看[变更记录](CHANGELOG.md)或 GitHub Release；不要把备份留在技能扫描目录中。

在目标项目启动会话，核对可用技能名，再问「使用 development，仅解释缺测和零值如何区分，不改文件」。预期能说明可空值、质量和测试样本。DSH Desktop 0.3.0-rc.5 已在本仓库通过项目级 `.dsh/skills` 目录联接发现并加载四个入口；该本地联接不入库。新克隆仓库只有源码，按上述步骤复制使用。其他宿主和远程 CLI 未验证。升级前记录来源、版本与提交，不要把备份留在技能扫描目录中。

## 离线验证

安装技能无需 .NET。运行仓库测试时，测试项目跟随当前 SDK 的主版本，例如 SDK 10 对应 `net10.0`。CI 分别验证 .NET 8 和 10，其他版本可在本地试跑。复制测试需要 PowerShell 7。首次还原需要 NuGet 包源或本地缓存。无需现场连接。

```powershell
dotnet test ./tests/Skills.Tests
./tests/Copy-Skills.Tests.ps1
```

若修改安装、更新或发布入口，另用 Node.js 运行 `node --test tests/install.test.cjs tests/release.test.cjs`，覆盖安装、更新拒绝本地修改、发布版本校验及跨目录冲突。

测试内容：[独立包检查](tests/Skills.Tests/SkillPackageTests.cs)、[C42 命令阶段示例](examples/Backend/CommandProgress.cs)、[阶段断言](tests/Skills.Tests/CommandProgressTests.cs)、临时项目复制与冲突保护、安装更新与发布元数据校验。另见 [路由与人工验收](tests/routing.md)。示例不是控制程序，不能证明真实设备只动作一次。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。

[变更记录](CHANGELOG.md) · [如何补充规范](CONTRIBUTING.md) · [版本发布](CONTRIBUTING.md#维护者发布)
