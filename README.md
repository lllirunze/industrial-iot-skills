# Industrial IoT Skills · 中文预览版 0.1.0

给从零建设或接手 C# 工业数字孪生项目的开发者。四个 Skill 各自独立，用项目事实回答问题，不内置现场点表。**先跑通一个可观察的结果，再按风险加固。**

## 从一句需求开始

| 你现在想做什么 | 入口 | 可以直接问 |
|---|---|---|
| 决定怎么建 | [architecture](skills/architecture/SKILL.md) | 一仓两车，先做只读位置监视。给我最小 C# 目录、职责图和第一条验收用例，先别写代码。 |
| 把规则写成代码 | [development](skills/development/SKILL.md) | 只用离线样本，把大端 `00 7B` 按每计数 0.1 米解成 12.3 米，`FFFF` 表示缺测。写 C# 和测试，不接 PLC。 |
| 证明变更可靠 | [quality](skills/quality/SKILL.md) | 只审查订阅器，重连会不会重复注册？给出代码证据和模拟用例，不改文件。 |
| 定位已经发生的问题 | [troubleshooting](skills/troubleshooting/SKILL.md) | D1 等待动作 17，但日志只有回显 16。最后能确认到哪？下一步先看什么？ |

新项目推荐先做「一条模拟观测 → 当前状态 → 查询显示 → 测试」，再加模拟动作。旧项目先固定输入输出，按需求提取一个规则，不顺手全库格式化。重试、补传、性能调优等留到有实际需求时；真实控制不能省略授权、目标校验、互斥和反馈证据。

从 Java 转 C# 可先读 [C# 写法](skills/development/references/languages/csharp/conventions.md)、[工程组织](skills/development/references/engineering/implementation.md) 和 [格式与命名示例](skills/development/assets/editorconfig/.editorconfig.example)。示例不会自动覆盖项目的编译或编辑器配置。

## 在另一个项目中使用

Windows PowerShell 7，在本仓库根目录运行，替换为已存在的目标项目根目录（Git 项目选含 `.git` 的目录）：

```powershell
$project = 'D:\Code\MyTwin'
./scripts/Copy-Skills.ps1 -Project $project -WhatIf
./scripts/Copy-Skills.ps1 -Project $project
```

只选开发技能时，用 `./scripts/Copy-Skills.ps1 -Project $project -Name development` **替代**最后一行。脚本只复制完整包到目标的 `.dsh/skills/`，不联网、不改全局设置。两处项目技能目录有同名目录或同名 Markdown 时整批停止；不同文件名但同名元数据、用户级和自定义技能需另核对。脚本非事务性，磁盘错误后先核对已复制内容。

在目标项目启动会话，核对可用技能名，再问「使用 development，仅解释缺测和零值如何区分，不改文件」。预期能说明可空值、质量和测试样本。DSH Desktop 0.3.0-rc.5 已在本仓库通过项目级 `.dsh/skills` 目录联接发现并加载四个入口；该本地联接不入库。新克隆仓库只有源码，按上述步骤复制使用。其他宿主和远程 CLI 未验证。

升级前记录来源、版本与提交，备份旧包到技能扫描目录之外，对比本地差异。手动移出待换包后复制新版，复测同一问题；失败时移出新版并恢复备份。不要把备份留在扫描目录中。当前为未发布预览，不提供自动更新。

## 离线验证

需要 .NET 8 SDK 或兼容 SDK、.NET 8 运行时及 PowerShell 7。首次还原需要 NuGet 包源或本地缓存。无需现场连接。

```powershell
dotnet test ./tests/Skills.Tests
./tests/Copy-Skills.Tests.ps1
```

测试内容：[独立包检查](tests/Skills.Tests/SkillPackageTests.cs)、[C42 命令阶段示例](examples/Station/CommandProgress.cs)、[阶段断言](tests/Skills.Tests/CommandProgressTests.cs)、临时项目复制与冲突保护。另见 [路由与人工验收](tests/routing.md)。示例不是控制程序，不能证明真实设备只动作一次。

[变更记录](CHANGELOG.md) · [如何补充规范](CONTRIBUTING.md)
