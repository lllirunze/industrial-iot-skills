# C#：从调用处读懂业务

先从项目目录核对 `global.json` 和 `dotnet --version`，再看项目文件与 `Directory.Build.props` 中生效的 `TargetFramework` / `TargetFrameworks`、`LangVersion`、可空设置和分析器。即使用 SDK 10 构建 `net8.0`，也要按 `net8.0` 选择可用 API。多目标项目逐个验证受影响的目标，未经要求不升级框架。以下是新代码起点，不是要求给旧库集体改名。

## 命名与注释

遵循 Microsoft .NET 常用约定：类型、方法、属性、事件及公开成员用 PascalCase，参数和局部变量用 camelCase，接口如 `IReceiptStore`，返回可等待结果的异步操作如 `LoadAsync`。已有重写、接口实现按原签名。私有字段采用 `_camelCase`、按业务分文件等可作为团队选择。

新项目按团队约定使用小写的仓库级目录（`src/`、`tests/`、`docs/`、`scripts/`）。C# 项目目录及内部源码目录用 PascalCase，模块内的职责目录用单数。检查命名空间时，从项目的根命名空间开始逐段核对。例如根命名空间为 `Edge` 时，`src/Edge/Machines/Scraper/Service/ScraperStateService.cs` 对应 `Edge.Machines.Scraper.Service`，避免把仓库目录 `src` 写入命名空间。已有项目沿用其目录和命名空间约定。

团队应让名字表达事实：`IsOnline` 描述链路，`HasFreshFeedback` 描述证据，`CanStart` 才是综合判定。分开 `RawPositionCount`、`MeasuredPositionM`、`TargetPositionM`、`EstimatedPositionM`；时长用 `TimeSpan` 或标明 `ElapsedMs`。`EnqueueAsync`、`PublishAsync`、`WriteFrameAsync`、`MatchEcho`、`ConfirmCompletion` 各承诺一个阶段，避免 `SendSuccess`。已发布 JSON 字段、数据库列、协议值和公共 API 保持不变，必要时显式映射并用旧样本验证。

先把长条件提取成具名判断，让主流程按发生顺序读下去。注释写给下一位维护者：公开方法说明输入单位、返回值、异常与副作用；复杂分支交代约束来源、为什么和改错后果。比如把 `// 返回 null` 改为 `// 设备断线时位置未知；填 0 会被当成已回原点。` 修改规则时同步改注释和边界测试，不逐行翻译语法。

## 按职责选择依赖注入生命周期

团队默认按状态需要保留多久来注册。一个 Edge 宿主绑定一台设备。下表中的单例只在本宿主内共享。

| 对象 | 注册方式 | 谁管理与释放 |
|---|---|---|
| 启动校验后的只读配置、MachineFactory、选中的机型对象 | Singleton | 宿主共享，不跨实例共享设备状态。并发访问要保护可变状态 |
| TCP 和 MQTT 连接服务 | Singleton | 服务在断开时释放旧会话，重连创建新会话。停止时关闭当前会话 |
| 常驻 Worker | AddHostedService，宿主按单例管理 | 宿主通知取消，Worker 等待在途工作退出，容器释放服务 |
| Backend 业务 Service、Repository、持有事务状态的数据库上下文 | Scoped | HTTP 请求使用请求作用域。后台每个独立工作项创建作用域，执行完成后由作用域释放其创建的可释放依赖 |
| 轻量无状态 Validator | Transient | 每次解析新建。注入同一个 Service 后随该实例复用，不保证每次调用都新建 |

容器创建的单例由宿主容器释放。自行创建后传给容器的可释放实例由创建者负责释放。数据库组件若提供线程安全的共享入口，可按组件约定注册，仍应隔离每个任务的连接使用和事务状态。

### Edge 注册示例

以下是启动处的注册片段，`services` 为当前宿主的服务集合，`config` 为已校验的只读配置。完整机型注册与工厂调用见[机型装配](../../device-integration/drivers.md)。通信实现及其内部依赖由实际项目提供。

```csharp
services.AddSingleton(config);
services.AddSingleton<MachineFactory>();
services.AddKeyedSingleton<IMachine, ScraperMachine>("Scraper");
services.AddSingleton<ITcpService, TcpService>();
services.AddSingleton<IMqttService, MqttService>();
```

### Backend 注册和回执处理示例

假设项目已有 `ReceiptWorker`、`ReceiptService`、`ReceiptRepository`、`ReceiptValidator` 和数据库上下文。Service 通过构造函数接收仓储与校验器，仓储使用当前作用域的数据库上下文。将注册放在启动处，使用 `Microsoft.Extensions.DependencyInjection`。

```csharp
services.AddScoped<ReceiptDbContext>();
services.AddScoped<ReceiptRepository>();
services.AddScoped<ReceiptService>();
services.AddTransient<ReceiptValidator>();
services.AddHostedService<ReceiptWorker>();
```

在 `ReceiptWorker` 中注入作用域工厂。下面是类内片段，接收循环每取到一条回执就调用一次 `ConsumeAsync`。

```csharp
private readonly IServiceScopeFactory _scopeFactory;

public ReceiptWorker(IServiceScopeFactory scopeFactory)
{
    _scopeFactory = scopeFactory;
}

private async Task ConsumeAsync(Receipt receipt, CancellationToken cancellationToken)
{
    await using var scope = _scopeFactory.CreateAsyncScope();
    var service = scope.ServiceProvider.GetRequiredService<ReceiptService>();
    await service.HandleAsync(receipt, cancellationToken);
}
```

不要把 Scoped 仓储或 Service 注入单例 Worker 的构造函数，也不要在作用域结束后继续使用它们。离线开启 `ValidateScopes` 和 `ValidateOnBuild`，用可记录释放次数的数据库替身验证两个并行工作项分别使用独立上下文，同一工作项内重复解析返回同一实例。正常返回和异常退出都应各释放一次。

## 从 Java 迁移一个后台消费单元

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
