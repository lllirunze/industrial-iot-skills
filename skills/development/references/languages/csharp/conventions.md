# C#：从调用处读懂业务

先从项目目录核对 `global.json` 和 `dotnet --version`，再看项目文件与 `Directory.Build.props` 中生效的 `TargetFramework` / `TargetFrameworks`、`LangVersion`、可空设置和分析器。即使用 SDK 10 构建 `net8.0`，也要按 `net8.0` 选择可用 API。多目标项目逐个验证受影响的目标，未经要求不升级框架。以下是新代码起点，不是要求给旧库集体改名。

## 命名与注释

遵循 Microsoft .NET 常用约定：类型、方法、属性、事件及公开成员用 PascalCase，参数和局部变量用 camelCase，接口如 `IReceiptStore`，返回可等待结果的异步操作如 `LoadAsync`。已有重写、接口实现按原签名。私有字段采用 `_camelCase`、按业务分文件等可作为团队选择。

新项目按团队约定使用小写的仓库级目录（`src/`、`tests/`、`docs/`、`scripts/`）。C# 项目目录及内部源码目录用 PascalCase，模块内的职责目录用单数。检查命名空间时，从项目的根命名空间开始逐段核对。例如根命名空间为 `Edge` 时，`src/Edge/Machines/Scraper/Service/ScraperStateService.cs` 对应 `Edge.Machines.Scraper.Service`，避免把仓库目录 `src` 写入命名空间。已有项目沿用其目录和命名空间约定。

团队应让名字表达事实：`IsOnline` 描述链路，`HasFreshFeedback` 描述证据，`CanStart` 才是综合判定。分开 `RawPositionCount`、`MeasuredPositionM`、`TargetPositionM`、`EstimatedPositionM`；时长用 `TimeSpan` 或标明 `ElapsedMs`。`EnqueueAsync`、`PublishAsync`、`WriteFrameAsync`、`MatchEcho`、`ConfirmCompletion` 各承诺一个阶段，避免 `SendSuccess`。已发布 JSON 字段、数据库列、协议值和公共 API 保持不变，必要时显式映射并用旧样本验证。

先把长条件提取成具名判断，让主流程按发生顺序读下去。注释写给下一位维护者：公开方法说明输入单位、返回值、异常与副作用；复杂分支交代约束来源、为什么和改错后果。比如把 `// 返回 null` 改为 `// 设备断线时位置未知；填 0 会被当成已回原点。` 修改规则时同步改注释和边界测试，不逐行翻译语法。

## 从 Java 迁移一个后台消费单元

Spring Bean 的作用域不能机械照搬。常驻消费者通常为 `Singleton`，共享状态需并发保护；仓储或上下文常为 `Scoped`，每个独立单元创建作用域；`Transient` 每次解析新建。下面是使用 Microsoft.Extensions.DependencyInjection 的类内片段，`Receipt` 与 `IReceiptHandler` 由项目提供。

```csharp
private async Task ConsumeAsync(Receipt receipt, CancellationToken cancellationToken)
{
    // 并行回执各用自己的数据库上下文，避免共享跟踪状态。
    await using var scope = _scopeFactory.CreateAsyncScope();
    var handler = scope.ServiceProvider.GetRequiredService<IReceiptHandler>();
    await handler.HandleAsync(receipt, cancellationToken);
}
```

| Java 习惯 | C# 落点与验证 |
|---|---|
| `CompletableFuture.join()` | I/O 直接 `await` 并透传取消令牌，不用 `.Result`、`.Wait()` 或 `Task.Run` 包装。取消等待后仍能查到未决命令。 |
| `Optional`、基本类型默认值 | 用可空引用标注和 `decimal?`，必要时单独保留字段存在性与质量码；测缺失和真实 0 两种输入。 |
| Stream、ORM 查询 | `IQueryable` 可能延迟执行，在作用域内过滤、投影并物化；查 SQL、索引和调用次数，避免每帧重复远程枚举。 |
| `try-with-resources` | 自建资源用 `using` / `await using`，容器所建由容器释放。取得信号量后才进入 `try/finally` 释放；测试取消和异常后无泄漏。 |
| 捕获后包装异常 | 已知拒绝给原因码；基础设施错误在责任边界记录上下文，原样重抛用 `throw;`。并发两条回执，一条失败不能提交另一条的更改。 |

## 先统一格式，再逐步启用命名检查

无既有约定时用 UTF-8、四空格缩进、花括号另起一行，分支带花括号，一行一条语句。用空行隔开准备、判断、提交；不要对齐一大片等号。新项目可从配置示例起步。旧库只检查改动文件，避免格式化噪声淹没行为变化，例如 `dotnet format whitespace Demo.csproj --no-restore --include Service/ReceiptHandler.cs --verify-no-changes`（替换为实际路径）。

从入口所列配置示例按需合并规则到目标 `.editorconfig` 的 `[*.cs]`，核对上层继承、更近目录和已有 `IDE1006` 严重度。不要整文件覆盖或改全局设置。先在隔离样本中比较 `ReceiptStore` 与 `IReceiptStore` 作为接口名时的诊断，确认 IDE 加载规则；已还原且启用 SDK 样式分析器的项目可用以下只检查命令（替换项目名）：

```sh
dotnet format style Demo.csproj --no-restore --diagnostics IDE1006 --severity info --verify-no-changes
```

记录 SDK、诊断和退出码。工具不支持相应修复或未加载分析器时，不能以零退出代替验证；需要构建约束时再按项目策略启用 `EnforceCodeStyleInBuild` 和 `dotnet_diagnostic.IDE1006.severity`，先评估存量影响。单位、证据语义及非 `async` 的 Task 返回方法仍需人工评审。
