# C#：从调用处读懂业务

先从项目目录核对 `global.json` 和 `dotnet --version`，再看项目文件与 `Directory.Build.props` 中生效的 `TargetFramework` / `TargetFrameworks`、`LangVersion`、可空设置和分析器。即使用 SDK 10 构建 `net8.0`，也要按 `net8.0` 选择可用 API。多目标项目逐个验证受影响的目标，未经要求不升级框架。

**新项目默认启用可空引用类型检查**，在项目文件中设置 `<Nullable>enable</Nullable>`。可为空的引用类型写成 `string?`，不应为了消除警告到处用 `!` 掩盖可能为空的事实；缺测和真实值分别表达。已有项目沿用原设置，不为统一风格批量迁移。

## 编码风格以微软约定为先

- **新项目**优先采用 [Microsoft 常用 C# 编码约定](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions)。微软未明确规定或有多种写法时，优先选团队容易读懂和维护的写法。需要偏离默认约定时，写明业务理由和适用范围。
- **已有项目**先检查生效的 `.editorconfig`、分析器和相邻代码。沿用已有明确规则，空白处采用微软约定。例如旧模块使用制表符时，保持该模块缩进，避免顺手重排整份文件。提交前检查差异，确保改动范围符合预期。
- **区分规则来源**。语法和可用特性受项目的 C# 版本约束。接口名加 `I` 属于 .NET 命名惯例。机型目录使用单数、物理量标明单位属于团队约定。用 Clean Code 原则评估命名是否清楚、方法职责是否集中，并用原业务测试验证重构前后行为一致。

## 命名与注释

遵循 Microsoft .NET 常用约定：类型、方法、属性、事件及公开成员用 PascalCase，参数和局部变量用 camelCase，接口如 `IReceiptStore`。私有字段采用 `_camelCase`、按业务分文件等可作为团队选择。

**团队命名例外：Backend 和 Edge 自定义方法统一不加 `Async` 后缀。** 方法名表达业务动作，异步性由 `Task`、`Task<T>`、`ValueTask` 等返回类型和调用处的 `await` 表达。不要因此改成同步调用。框架和第三方 API、既有接口实现及重写保留规定签名，例如 `StartAsync`。不要仅为去后缀包装库方法或破坏已发布接口。若同步和异步版本参数相同，不能仅靠返回类型重载，优先保留实际需要的版本。

**专门供继承的基类统一用 `Base` 前缀**，不论抽象还是具体基类。这是团队约定，适用于两端所有模块。例如 `public abstract class BaseMachineTask`，子类声明为 `public class ReclaimTask : BaseMachineTask`。不用 `MachineTaskBase` 后缀，接口仍用 `IMachine`。检查新增基类与文件同名；已有项目遵循明确约定，不为统一前缀批量改名。

### Java 与 C# 命名对照

| 用途 | Java 示例 | C# 示例 |
| --- | --- | --- |
| 类 | `ScraperService` | `ScraperService` |
| 接口 | `ReceiptStore` | `IReceiptStore` |
| 方法 | `readPosition()` | `ReadPosition()` |
| 属性读取 | `getSpeed()` | `Speed` |
| 私有实例字段 | `deviceId` | `_deviceId` |
| 局部变量、参数 | `deviceId` | `deviceId` |
| 常量 | `MAX_FRAME_LENGTH` | `MaxFrameLength` |
| 枚举成员 | `RUNNING` | `Running` |
| 布尔值 | `isOnline()` | `IsOnline` |
| 自定义异步方法 | `load()` | `await Load()` |
| 行业缩写 | `MQTTClient`、`PLCDriver` | `MqttClient`、`PlcDriver` |

**局部变量优先用完整单词。** 这是团队约定。读取设备配置时用 `configuration`，收到报文时用 `message`，读取位置时用 `position`，避免 `config`、`msg`、`pos`。同一作用域内若有多个位置，用 `measuredPosition` 和 `targetPosition` 区分含义。设备标识、协议名和单位沿用项目约定的通用写法，如 `deviceId`、`mqttClient`、`plcDriver`。

评审时从变量使用处检查能否读懂它代表的业务数据。重命名前检查 `nameof` 和匿名对象推断出的属性名，避免意外改变日志或 JSON 字段。

### using 分组与排序

普通 `using` 指令按来源依次分为三组。第一组是 `System` 和 `System.*`，第二组是外部组件，第三组是当前项目内部的命名空间。组间空一行，组内按完整命名空间的字母顺序排列，跳过空组。只引入实际使用的命名空间。

```csharp
using System.Globalization;
using System.Text;

using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

using Edge.Config;
using Edge.Machines.Scraper.Model;
```

例如 `Edge.Config` 虽然以 E 开头，仍排在外部组件之后。模板中的 [.NET 格式选项](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/dotnet-formatting-options) 支持 System 优先和组间空行。执行自动整理后，检查工具是否混排了外部组件与项目代码，或将同一来源拆成多组。按实际来源调整，无需为此额外安装组件。

### 文件范围命名空间

新项目使用 C# 10 或更高版本时，单一命名空间的文件统一采用文件范围声明。命名空间以分号结束，类声明无需再缩进一层。

```csharp
namespace Edge.Machines.Scraper.Model;

public sealed record ScraperState(decimal? ChainSpeedMps);
```

已有项目沿用生效的配置。语言版本低于 C# 10 或同一文件需要声明多个命名空间时，保留块级写法。不要在同一文件混用两种形式。转换时保留命名空间全名，核对 `using` 作用域，构建受影响的项目。

### 目录与业务语义

新项目按团队约定使用小写的仓库级目录（`src/`、`tests/`、`docs/`、`tool/`）。C# 项目目录及内部源码目录用 PascalCase，模块内的职责目录用单数。检查命名空间时，从项目的根命名空间开始逐段核对。例如根命名空间为 `Edge` 时，`src/Edge/Machines/Scraper/Service/ScraperStateService.cs` 对应 `Edge.Machines.Scraper.Service`，避免把仓库目录 `src` 写入命名空间。已有项目沿用其目录和命名空间约定。

团队应让名字表达事实：`IsOnline` 描述链路，`HasFreshFeedback` 描述证据，`CanStart` 才是综合判定。分开 `RawPositionCount`、`MeasuredPositionM`、`TargetPositionM`、`EstimatedPositionM`；时长用 `TimeSpan` 或标明 `ElapsedMs`。`Enqueue`、`Publish`、`WriteFrame`、`MatchEcho`、`ConfirmCompletion` 各承诺一个阶段，避免 `SendSuccess`。已发布 JSON 字段、数据库列、协议值和公共 API 保持不变，必要时显式映射并用旧样本验证。

先把长条件提取成具名判断，让主流程按发生顺序读下去。注释写给下一位维护者：公开方法说明输入单位、返回值、异常与副作用；复杂分支交代约束来源、为什么和改错后果。比如把 `// 返回 null` 改为 `// 设备断线时位置未知；填 0 会被当成已回原点。` 修改规则时同步改注释和边界测试，不逐行翻译语法。

## XML 文档与行内注释

**注释以中文为主，保留英文专业术语。** XML 文档、行内注释和业务说明用中文表达意图。MQTT、PLC、TCP、DTO 等术语保留通用拼写。引用参数名、类型名和配置键时沿用代码原文，例如 `cancellationToken` 和 `Queue.Capacity`。评审时核对术语和标识符能否在代码或协议中直接查到。

```csharp
// MQTT 断线时只跳过本轮上报，PLC 采集由独立任务继续执行。
if (!mqttClient.IsConnected)
{
    return;
}
```

团队约定所有类和公共方法都写 XML 文档注释，包括测试类和公开测试方法。用 `<summary>` 说明用途或调用者可观察到的结果。与接口约定完全一致的实现可用 `<inheritdoc/>`。属性、字段和非公共方法按需注释。公共接口方法和公开构造函数也遵循以下约定。

- 每个参数写一个 `<param>`，每个泛型参数写一个 `<typeparam>`，名称与签名完全一致。标明单位、可空含义和适用范围。
- 有返回值就写 `<returns>`。返回 `Task` 时说明何时完成，返回 `Task<T>` 时还要说明结果含义。构造函数和 `void` 方法省略此项。
- 每种调用方需要处理的异常分别写 `<exception cref="异常类型">`，说明触发条件。内部已处理的异常不用列出，不虚构异常。

```csharp
/// <summary>按刮板机教学点表换算链速。</summary>
public static class ScraperV1
{
    /// <summary>将原始计数换算为米/秒。</summary>
    /// <param name="count">教学点表规定每计数代表 0.01 米/秒。</param>
    /// <returns>实际链速，单位为米/秒。</returns>
    /// <exception cref="ArgumentOutOfRangeException">计数超出无符号 16 位范围。</exception>
    public static decimal ToSpeed(int count)
    {
        if (count < 0 || count > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        return count / 100m;
    }
}
```

### 方法内部注释

在关键业务步骤前用一句话说明业务意图。复杂分支、协议换算和容易误改的判断要交代规则来源、处理原因或改错后果。同一个步骤只需说明一次，含义清楚的赋值和调用省略注释。

下面是刮板机教学协议的链速解码片段。

```csharp
// 载荷长度异常表示缺测，填 0 会让中控台误显示链速为零。
if (payload.Length != 2)
{
    return null;
}

// 按 PLC 教学点表换算链速，每计数代表 0.01 米/秒。
ushort count = BinaryPrimitives.ReadUInt16BigEndian(payload);
return count / 100m;
```

避免写“检查长度”“除以 100”这类复述语法的注释。修改点表时同步核对注释、倍率与验收样本。离线输入 `00 50` 应得到 0.8 米/秒，`00 00` 应得到 0 米/秒，只有一个字节时应返回 `null`。文档中的局部语法片段可省略无关声明，完整示例遵循上述规则。

## 类内成员顺序

团队约定按成员类型排列。常量 → 静态字段 → 私有实例字段 → 构造函数 → 属性 → 公有方法 → 私有方法。缺少的类别直接跳过，无需用 `#region` 或分类注释占位。

例如下面的链速显示类只负责生成显示文本，格式常量仅用于本类。

```csharp
using System.Globalization;

public sealed class SpeedDisplay
{
    private const string SpeedFormat = "0.00";
    private static readonly CultureInfo s_culture = CultureInfo.InvariantCulture;
    private readonly string _deviceName;

    public SpeedDisplay(string deviceName)
    {
        _deviceName = deviceName;
    }

    public decimal? SpeedMps { get; set; }

    public string GetText() => $"{_deviceName} {FormatSpeed()}";

    private string FormatSpeed() => SpeedMps is decimal speed
        ? $"{speed.ToString(SpeedFormat, s_culture)} m/s"
        : "未知";
}
```

避免在公有方法之间穿插字段声明。整理旧代码时检查字段初始化的先后依赖，必要时保留原顺序。用链速 0 和缺测两个样本核对显示结果，分别应包含 `0.00 m/s` 和“未知”。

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

以下是启动处的注册片段，`services` 为当前宿主的服务集合，`configuration` 为已校验的只读配置。完整机型注册与工厂调用见[机型装配](../../device-integration/drivers.md)。通信实现及其内部依赖由实际项目提供。

```csharp
services.AddSingleton(configuration);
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

在 `ReceiptWorker` 中注入作用域工厂。下面是类内片段，接收循环每取到一条回执就调用一次 `Consume`。

```csharp
private readonly IServiceScopeFactory _scopeFactory;

public ReceiptWorker(IServiceScopeFactory scopeFactory)
{
    _scopeFactory = scopeFactory;
}

private async Task Consume(Receipt receipt, CancellationToken cancellationToken)
{
    await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
    var service = scope.ServiceProvider.GetRequiredService<ReceiptService>();
    await service.Handle(receipt, cancellationToken);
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

## 按操作类型选择同步或异步

数据库读写、HTTP 请求、MQTT 发布、TCP 收发和文件读写优先使用组件提供的异步 API。内存查询、业务状态判断、PLC 报文编解码和普通计算默认同步。不要为了统一签名给同步判断加 `async`，也不要用 `Task.Run` 包装普通同步方法。已有接口或框架要求的异步签名保持兼容。

例如先 `await stream.ReadAsync(buffer, cancellationToken)` 接收数据，组出完整帧后同步调用 `ScraperV1.DecodeSpeed(payload)`。离线用分段输入验证完整帧只解码一次，并检查取消令牌传到读取操作。

## 属性默认公开读写

团队默认使用 `public ... { get; set; }`。普通业务类和数据对象都可以直接赋值，无需为单纯赋值再写一层 `UpdateSpeed`。例如 Java 的 `reading.setSpeedMps(value)` 和 `reading.getSpeedMps()` 在 C# 中分别写作 `reading.SpeedMps = value` 和 `reading.SpeedMps`。

```csharp
public sealed class ScraperReading
{
    public decimal? SpeedMps { get; set; }
}
```

**Model 更新也优先直接赋值。** 只有需要校验状态转换、同步更新关联字段等明确约束时，才用业务方法。例如 `machine.DeviceName = name` 直接改名；任务完成必须核对完成证据并同时记录完成时间时，用 `task.MarkCompleted(evidence)`，不让调用方分两次赋值。验证证据不足时状态和完成时间都不变，证据有效时两者一起更新。

只有明确的约束才收窄写权限。计算属性只提供 `get`，必须由类内部维护的值可用 `private set`，只允许初始化时赋值可用 `init`。已有只读快照继续遵守其契约。例如用下面的记录类型保存一次采样值。

```csharp
public sealed record ScraperSnapshot(decimal? SpeedMps);
```

这个位置记录的 `SpeedMps` 使用 `init`。若含可变集合，还要复制或使用不可变集合。不要直接把可写的内部对象当快照返回。验证时从读数创建快照，再修改读数，已发布快照的链速应保持原值。

## 局部变量的类型

看赋值右侧就能确定类型时优先用 `var`，例如字面量和显式构造。需要跳转到方法定义才能确定返回类型时，写出具体类型。匿名类型仍使用 `var`。

```csharp
var deviceId = "D01";
var machine = new ScraperMachine(deviceId);
ScraperState snapshot = machine.GetSnapshot();
```

例如 `var speed = ReadSpeed();` 让读者无法区分整数、浮点数和可空值。若签名返回 `decimal?`，写成 `decimal? speed = ReadSpeed();`。改写时保持原有类型、可空性和精度。

[微软的 IDE0007 和 IDE0008 规则](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0007-ide0008)将内置类型单独归类。模板对这类声明关闭统一提示，评审时按右侧表达式判断，避免对字符串字面量和返回字符串的方法给出相同建议。

## LINQ 与普通循环

简单的筛选、排序、投影和分组优先用 LINQ。复杂业务判断、写日志、修改状态或逐条等待异步操作时，优先用 `foreach`。同一段流程可以先筛选，再执行操作。

例如离线批量采集时，从内存中的模拟设备列表筛选在线设备，再按原顺序逐台采集。

```csharp
IEnumerable<Device> onlineDevices = devices.Where(device => device.IsOnline);

foreach (Device device in onlineDevices)
{
    await deviceService.Collect(device, cancellationToken);
}
```

仅遍历一次时无需额外调用 `ToList()`。需要先固定入选名单时，可在循环前调用 `ToList()`。避免在 `Where` 或 `Select` 里触发采集，重复枚举可能导致重复调用。

离线验证时，依次传入在线 D01、离线 D02 和在线 D03，用采集替身记录调用。预期只调用 D01 和 D03 各一次，且 D01 完成后才开始 D03。

## 表达式体与块体方法

简单取值、判断或计算能一眼读懂时，优先用 `=>`。涉及多步处理、提前返回或复杂分支时，用大括号写出执行顺序。例如刮板机读取快照只需返回当前状态，接收观测则要先核对设备，再更新状态。

```csharp
public ScraperState GetSnapshot() => _state;

public void Observe(string sourceId, ReadOnlySpan<byte> payload)
{
    if (_state.DeviceId != sourceId)
    {
        return;
    }

    decimal? speed = ScraperV1.DecodeSpeed(payload);
    _state = new ScraperState(sourceId, speed, _state.Version + 1);
}
```

避免为保留 `=>` 把多个判断压成嵌套三元表达式。重构时用同一组采集样本核对快照，确认本机有效报文更新链速和版本，其他设备的报文不会改变快照。

## 类的长度

团队约定单个类最多 300 行有效代码，达到 301 行时必须按职责拆分。从类声明首行计到结束大括号，包含成员和单独的大括号。空行、纯空白行和纯注释行不计，代码后带注释仍算一行。同一 `partial` 类的各部分合并计数。

例如刮板机服务同时负责状态更新和报警处理且超过上限时，可以把两项职责分别交给已有的状态服务和报警服务，原服务保留调用顺序。下面只展示拆分后的协调方法。

```csharp
public void HandleObservation(ScraperObservation observation)
{
    _stateService.Update(observation);
    _alarmService.Handle(observation);
}
```

只有状态采集需求时无需预建报警服务。不要靠压缩排版或拆成多个 `partial` 文件规避上限。拆分后逐类复核行数，并用同一份观测验证状态更新和报警处理的顺序、次数与原来一致。

## 方法长度

团队约定每个方法最多 50 行有效代码。按以下口径计数，达到 51 行就按职责拆分。

- 从方法声明首行数到结束大括号或表达式体末尾。多行参数、单独的大括号、方法内的局部函数都按实际代码行计入。
- 跳过空行、仅含空白字符的行和纯注释行。代码后带注释仍算一行。
- 保留业务步骤之间的空行，不靠删注释或把多条语句挤到一行来缩短方法。

下例共 6 行有效代码。校验和状态更新之间的空行不计入。

```csharp
public void Apply(ScraperReading reading)
{
    ArgumentNullException.ThrowIfNull(reading);

    SpeedMps = reading.SpeedMps;
    UpdateDisplay();
}
```

例如 [TCP 重连示例](../../../assets/scraper-collection/src/Edge/Communication/Tcp/Service/TcpConnectionService.cs) 将恢复入口、等待重试和单次连接分别放入 `Reconnect`、`WaitForSession` 和 `TryConnect`。拆分后核对方法长度，并复跑断线恢复与取消等待测试。

## 方法参数数量

团队约定新写的业务方法最多直接声明 5 个参数。5 个以内可以直接传，达到 6 个时将相关参数封装成有业务含义的对象，优先复用已有类型。按方法签名计数，`CancellationToken` 也占一个位置，保留为独立参数。已有公共接口或框架规定的签名保持兼容。

例如报警历史查询原有设备编号、开始时间、结束时间、页码、每页条数和取消令牌，共 6 项。将页码和每页条数合并为 `PageRequest` 后，方法只需 5 个参数。避免用无类型的数组凑数。

```csharp
public sealed class PageRequest
{
    public int PageIndex { get; set; }
    public int PageSize { get; set; }
}
```

重构后用相同的时间范围和分页条件核对返回记录，确认取消令牌仍传到查询层。

## 代码行宽

新项目建议每行最多 120 个字符，计入缩进。已有项目沿用明确的行宽约定。超过建议值时优先在参数或表达式边界换行，保留完整的业务名称。长 URL 等拆开后不便复制的内容可以例外。行宽只作提示，不因超长单独阻止构建。

例如下面的调用合成一行超过 120 个字符，拆开后更容易检查时间范围和分页参数。

```csharp
IReadOnlyList<AlarmRecord> history = await scraperAlarmRepository.GetAlarmHistory(
    machineCode,
    startTime,
    endTime,
    pageRequest,
    cancellationToken);
```

## 方法参数换行

团队约定声明和调用都按可读性换行。短列表保留一行，如 `GetSnapshot(deviceId)`。列表过长时，在左括号后换行，每个参数独占一行，统一缩进一级，右括号跟在最后一个参数后。参数数量符合上限时，仍按行宽决定是否换行。

例如 MQTT 发布接口中的方法声明和对应的调用可分别写成下面这样。

```csharp
Task Publish(
    string deviceId,
    string topic,
    string message,
    CancellationToken cancellationToken);
```

```csharp
await mqttService.Publish(
    deviceId,
    topic,
    message,
    cancellationToken);
```

不要把首个参数留在方法名旁边，再用空格对齐后续参数。检查时看方法名变长后各参数是否仍只缩进一级。仅调整换行时，保持原来的参数顺序和表达式。

## 条件分支的大括号

`if`、`else if` 和 `else` 的分支体始终使用大括号，左右大括号各自独占一行。即使只有一句 `return` 或 `throw` 也保持相同写法。

```csharp
if (message is null)
{
    return;
}
```

避免写成 `if (message is null) return;`。为已有分支补大括号时，确认只有原来受条件控制的语句被包入，后续无条件执行的语句仍留在分支外。

## 优先分开判断并提前返回

默认给每个独立的业务条件写一个 `if`，条件不满足时提前返回，正常流程放在外层。即使几个条件都返回，也可以分开写。只有条件简短、属于同一步骤且处理完全相同时，才考虑用 `||` 合并。

例如处理刮板机消息时，先检查设备归属，再检查载荷。设备不匹配要单独记录，载荷为空引用或长度为零都交给同一缺测处理逻辑。

```csharp
if (message.DeviceId != _deviceId)
{
    _logger.LogWarning("设备编号不匹配，收到 {DeviceId}", message.DeviceId);
    return;
}

if (message.Payload is null || message.Payload.Length == 0)
{
    MarkSpeedUnavailable();
    return;
}

ProcessPayload(message.Payload);
```

不要把设备不匹配和载荷缺失合并成一次返回，否则可能漏记日志或错误更新本机状态。重构前后核对四种输入。错设备只记录日志，空引用和空载荷各触发一次缺测处理，有效载荷只解析一次。若分支后还有必须执行的收尾操作，先确认提前返回不会跳过它们。

## 方法内最多 4 层嵌套

团队约定方法体为第 0 层，类和方法自身的大括号不计。每进入一层控制结构就加 1，退出时减 1，按最深位置判断。并列的 `if` 互不累加，`else if` 和 `else` 与对应的 `if` 同层，`catch` 和 `finally` 与对应的 `try` 同层。

下面的离线样本检查恰好达到上限。层数注释仅用于演示。

```csharp
public void CheckSamples(IEnumerable<Station> stations)
{
    foreach (Station station in stations) // 第 1 层
    {
        foreach (Device device in station.Devices) // 第 2 层
        {
            foreach (Sample sample in device.Samples) // 第 3 层
            {
                if (!sample.IsValid) // 第 4 层
                {
                    RecordInvalidSample(device, sample);
                }
            }
        }
    }
}
```

若要在第 4 层内再加判断，先用 `return`、`continue` 减少嵌套，或将单台设备的样本检查提取成方法。重构后用有效与无效样本核对记录次数和设备归属。

## 按业务步骤留空行

新项目每级缩进四个空格。同一个小步骤内的语句连续写，切换到下一个业务步骤时空一行。整个方法只做一件小事时，内部可以没有空行。方法之间空一行，方法体首尾不留空行，避免连续多个空行。

例如读取报文和检查是否读到报文属于同一步，解析报文和更新设备状态属于下一步。

```csharp
public async Task Collect(CancellationToken cancellationToken)
{
    byte[]? message = await _tcpService.Read(cancellationToken);
    if (message is null)
    {
        return;
    }

    ScraperObservation observation = _protocol.Parse(message);
    _machine.Observe(observation);
}
```

评审时看每段能否用一个动作概括。不要仅因为遇到 `if`、变量声明或方法调用就插入空行。

## 按严重程度分级检查

团队采用三级检查。先确定问题的影响，再选择检查方式。下表是新项目的起点，已有项目接入前检查警告是否会被提升为构建错误。

| 级别 | 规则 | 检查方式 |
| --- | --- | --- |
| 提示（Suggestion） | 缩进、空格、换行 | 编辑器或 `dotnet format whitespace` 检查，模板将 IDE0055 设为提示。业务分段、120 字符建议行宽和 using 来源由人工复核。 |
| 警告（Warning） | 类型、接口、方法、参数与局部变量命名 | 模板将 [IDE1006](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/naming-rules) 设为警告。完整单词、物理单位和业务含义由人工检查。 |
| 警告（Warning） | 类和公共方法缺少 XML 文档，参数、返回值或异常说明不完整 | 人工核对签名和说明。启用 XML 文档输出后可参考 [CS1591](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/compiler-messages/cs1591)，它还可能提示公共属性，不能精确覆盖团队约定。 |
| 警告（Warning） | 类超过 300 行、方法超过 50 行、参数超过 5 个、方法内嵌套超过 4 层 | 按本指南口径人工检查，超限时按职责重构。模板未自动统计这些指标。 |
| 错误（Error） | 编译错误和项目明确列为错误的严重缺陷 | 由构建验证。新增阻止构建的分析器规则前，先用正反样例确认诊断范围。 |

例如接口命名为 `ReceiptStore` 应提示命名警告，改为 `IReceiptStore` 后该警告应消失。仅调整缩进时检查格式提示。用类型不兼容的赋值验证编译错误会阻止构建。分别记录工具实际输出，避免把人工检查项当成已启用的自动诊断。

## 先统一格式，再逐步启用命名检查

无既有约定时用 UTF-8、四空格缩进、花括号另起一行，分支带花括号，一行一条语句。按业务步骤留空行，避免用空格对齐一大片等号。新项目可从配置示例起步。旧库只检查改动文件，避免格式化噪声淹没行为变化，例如 `dotnet format whitespace Demo.csproj --no-restore --include Service/ReceiptHandler.cs --verify-no-changes`（替换为实际路径）。

从入口所列配置示例按需合并规则到目标 `.editorconfig` 的 `[*.cs]`，核对上层继承、更近目录和已有 `IDE1006` 严重度。不要整文件覆盖或改全局设置。先在隔离样本中比较 `ReceiptStore` 与 `IReceiptStore` 作为接口名时的诊断，确认 IDE 加载规则；已还原且启用 SDK 样式分析器的项目可用以下只检查命令（替换项目名）：

```sh
dotnet format style Demo.csproj --no-restore --diagnostics IDE1006 --severity info --verify-no-changes
```

记录 SDK、诊断和退出码。工具不支持相应修复或未加载分析器时，不能以零退出代替验证；需要构建约束时再按项目策略启用 `EnforceCodeStyleInBuild` 和 `dotnet_diagnostic.IDE1006.severity`，先评估存量影响。单位、证据语义及非 `async` 的 Task 返回方法仍需人工评审。
