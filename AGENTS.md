# Industrial IoT Skills · 仓库协作指南

本仓库维护面向 C# 工业数字孪生项目的中文技能包，不是设备控制应用。交付单元是 `skills/<name>/` 整个目录。先读 [README](README.md) 和 [贡献约定](CONTRIBUTING.md)，再读相关技能入口，按需查阅包内资料。

## 按任务选修改位置

| 用户要解决的问题 | 主要归属 | 典型产物 |
| --- | --- | --- |
| 系统怎么建，谁有控制权，回显代表什么？ | [architecture](skills/architecture/SKILL.md) | 职责、协议契约、验收证据 |
| 契约已定，怎么实现或修复？ | [development](skills/development/SKILL.md) | C# 写法、实现模板、配套测试 |
| 改动是否可靠，能否放行？ | [quality](skills/quality/SKILL.md) | 只读评审、回归矩阵、放行标准 |
| 故障已经发生，最后能确认到哪一步？ | [troubleshooting](skills/troubleshooting/SKILL.md) | 只读取证、时间线、下一项最小取证需求 |

按意图而非 MQTT、PLC 等关键词分工。通常只改主要归属处；涉及机械安全或命令证据时，逐一核对四个入口和 [交叉案例](tests/routing.md)。

## 保持技能可单独安装

- `SKILL.md` 开头依次为 `---`、`name: <目录名>`、单行非空 `description: ...`、`---`。描述写清适用和排除场景，正文保留 `C42` 案例。
- 入口放决策步骤，细节放 `references/`，模板和清单放 `assets/`。**每个资源都必须由本包入口直接用 Markdown 相对链接索引**，包括隐藏模板；仅从二级文档链接不够。包内本地链接不得指向仓库根目录或其他包。
- 新规范写明场景、推荐写法、反例、例外和验证方法。区分行业标准、团队偏好和现场事实；使用虚构样本，不引入真实凭据、地址、内部路径或未授权代码。
- 当前四个入口由 [包测试](tests/Skills.Tests/SkillPackageTests.cs) 固定。增删或改名时同步检查 README、路由用例、复制脚本的 `ValidateSet` 和默认列表，以及两套测试中的名称与数量断言。

## 机械安全与证据

默认离线，不连接生产库、消息代理或真实 PLC，不试发、重发、复位或绕过联锁。控制权、目标或反馈不明时阻止新启动，保留监测和授权停止路径。普通软件停止不能替代急停。

以 `T37/C42` 为回归基准：D1 本机写入后等待动作 17，只见回显 16，阶段应停在 `WrittenLocally`。不能断言 PLC 已接受或未收到，不能改发 D2 或提前释放同仓占用。教学协议中有效匹配回显只证明接受，机械完成需要独立证据。

## 从仓库根目录验证

测试项目跟随当前 .NET SDK 主版本，CI 覆盖 .NET 8 和 10。复制测试需要 PowerShell 7。首次还原需要 NuGet 包源或缓存。

```sh
dotnet test ./tests/Skills.Tests
pwsh -NoProfile -File ./tests/Copy-Skills.Tests.ps1
node --test tests/install.test.cjs tests/release.test.cjs
```

- xUnit 检查独立包和命令阶段。[测试项目](tests/Skills.Tests/Skills.Tests.csproj) 直接编译 `examples/Backend/*.cs`；改示例时同步维护 [阶段断言](tests/Skills.Tests/CommandProgressTests.cs)。
- [复制测试](tests/Copy-Skills.Tests.ps1) 使用临时项目，不要拿真实项目试装。[复制脚本](scripts/Copy-Skills.ps1) 应保持 `-WhatIf` 不落盘，预检 `.dsh/skills` 和 `.agents/skills` 的同名冲突后才向前者复制整包，不覆盖本地修改。
- 安装测试覆盖记录、显式 `--update`、拒绝本地修改与发布元数据。安装器只在安装时记录版本和文件哈希；不要用 `master` 冒充稳定版。改版本或打标签按 [维护者发布](CONTRIBUTING.md#维护者发布) 执行，发布后不能移动既有标签或重用版本号。
- 改路由时在 [人工验收表](tests/routing.md) 补一个应触发和一个不应触发的例子，在新会话中不提示技能名，记录宿主版本、实际选择和偏差。自动化不验证宿主路由、真实驱动、占用或机械动作。交付时说明已跑检查、兼容性和未验证范围。
