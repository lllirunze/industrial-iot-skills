# 让维护者知道去哪里改

先从一个成功用例倒推职责。例如“当前趟完成后只结算一次”：适配器读取回执，规则判断是否属于当前趟，用例协调事务，存储层保证只有一次提交。小功能用一个具名方法即可，跨调用需要保持一致的状态再封装成对象。

## Backend 的 REST 入口

在 `Backend/Api` 或已有业务模块的端点中处理身份上下文、路由、参数校验和响应映射。REST 与 MQTT 入口都调用业务用例，避免 Controller 直接发送 TCP 帧、订阅 MQTT 或拼接 SQL。默认不生成前端或 Unity 工程。

| 示例请求 | 后端行为 |
|---|---|
| `GET /api/devices/D03/state` | 读取授权范围内的当前快照，返回属性、单位、质量与采样时间。没有数据时明确缺测 |
| `GET /api/devices/D03/history?property=BoomExtension&from=...&to=...` | 校验设备权限和时间范围，调用[时序查询](../persistence/transactions.md)，不改变当前状态 |
| `POST /api/devices/D1/commands` | 转交命令用例校验授权、绑定、占用和业务条件。受理记录提交后可返回 202、命令号和查询地址，后续由[消息处理](../messaging/receipts.md)推进 |
| `GET /api/commands/C42` | 核对访问权限，返回后端最后确认的阶段。进度变化通过 SignalR 推送 |

只做查询时不创建命令入口。离线测试用假发布器断言所有 GET 均不发布命令，提交失败时不返回已受理。

## 业务 Model 与 Service 如何分工

业务 Model 可以包含自身的判断和更新规则。例如 `ScraperState.IsWithinTolerance(target, tolerance)` 只判断有效位置是否落在目标容差内。位置缺测时返回未知。结果只描述位置偏差，不能单独证明机械到位。

以 Backend 收到位置观测后评估待调度任务为例。协调服务位于两个业务模块之外，只依赖它们的公开契约。下图同时展示模块内部实现。

```text
MQTT 回调 → 解码消息，交给 PositionUpdateService
  1. PositionUpdateService → Positions.Interface.IPositionUpdate → PositionService
     ├─ DevicePosition.Observe 判断观测是否更新当前状态
     └─ PositionService 通过存储适配器保存变化，提交后返回只读快照
  2. 更新生效后，协调服务将快照映射为评估输入 → Dispatch.Interface.IDispatchEvaluation → DispatchService
     ├─ DispatchTask 按本任务的质量和时效要求判断位置是否可用
     └─ DispatchService 协调保存评估结果
```

同一位置可以满足一个任务的时效要求，却不满足另一个任务。把时效要求放在调度模块，避免 `DevicePosition` 写死所有任务共用的阈值。若已提取 `PositionEligibility`，由任务复用这条规则。Model 测试直接传入样本和判断时间，无需连接数据库或 MQTT。离线模拟快照提交失败时，验证协调服务不会把未提交的状态交给调度。

### 命令阶段示例

例如 Backend 的 `CommandProgress` 持有设备、命令、期望动作号和只读的当前阶段。调用者提交 `RecordLocalWrite()` 和 `ObserveAcceptance(...)` 等事实，由对象决定是否推进。若 Controller 和消息回调各自给 `Stage` 赋值，规则很容易分叉。测试直接给对象输入动作 17 的本机写入和回显 16，断言阶段仍为 `WrittenLocally`。

Edge 通过组合复用驱动，通过多态替换机型行为。避免把所有机型能力塞进共同基类，迫使不支持的机型留空实现。只有数据传输用途的 DTO 可以只放数据，简单无状态判断仍可用纯函数。

## 什么放在哪里

| 变化原因 | 首选归属 | 判断例子 |
|---|---|---|
| 只依赖输入 | 使用点旁的纯函数 | 字节序转换可共用；各机型“到位”的容差不同则各自维护 |
| 不变量或状态变化 | 业务规则、批次对象或每设备组件 | 一组步骤先验连续性；有版本的脉冲随连接创建和释放 |
| 访问外部资源 | 由用例注入的适配器 | 存储、时钟、发布器便于替换；纯类无需逐个配接口 |
| 多端必须一起遵守 | 轻量契约 | 主题、DTO、线码；不引用 ORM、驱动或宿主 |

新代码先归业务模块，再按职责分目录，目录名统一用单数。Backend 和 Edge 都从每类首个文件开始分类。例如新增刮板机状态与服务后，检查两个文件分别位于 `Edge/Machines/Scraper/Model/ScraperState.cs` 和 `Edge/Machines/Scraper/Service/ScraperStateService.cs`，避免直接放在机型根目录。应用级配置类放在项目根目录的 `Config/`，通信和业务配置类放在所属模块的 `Config/`。已有工程有明确目录约定时沿用该约定，不为套模板搬文件。

独立业务类一类一文件，测试对应拆分，如 `StepRules.cs` 与 `StepRulesTests.cs`。在真实变化点留替换入口，例如新增机型注册处理器，而不是在每个调用点增加设备号分支。

### Service 按业务职责拆分

Backend 和 Edge 都按已有业务流程命名 Service。以 `Edge/Machines/Scraper/Service/` 为例，只做状态上报时只建第一项。其他流程确定由本模块负责时再分别添加。

| 文件 | 负责协调的流程 |
|---|---|
| `ScraperStateService.cs` | 把解码后的观测交给机型对象，取得只读快照并上报 |
| `ScraperAlarmService.cs` | 将故障观测交给报警规则判断，记录并上报报警产生或恢复 |
| `ScraperCommandService.cs` | 将已校验的请求交给机型用例，按已有契约上报命令进度 |

避免把三个流程都塞进 `ScraperService`，也无需为位置和速度各建一个 Service。离线验证时，固定同一组观测，只改报警通知的去重规则，检查状态快照和命令进度保持不变。

### 多个 Service 如何协作

当一次采集需要依次更新状态、判断报警、统一上报时，新增同目录的 `ScraperService.cs` 协调流程。Worker 将解码后的观测交给它。下面三步由它依次调用。

1. `ScraperStateService` 将观测交给机型对象，返回只读状态快照。
2. `ScraperAlarmService` 依据同一次采集的故障观测和相关状态，返回报警变化。位置缺测时仍处理独立有效的故障信号。
3. `ScraperReportService` 接收快照和报警变化，统一交给发布器。采用此分工后，移除前两项原有的直接发布调用，避免重复上报。

协调 Service 只安排步骤和传递结果。同一模块内的简单查询可以直接调用。离线用记录调用的替身验证顺序，输入一帧含有效故障和缺测位置的数据，检查报警仍进入上报步骤，同一份结果只提交一次。

### 跨模块公开哪些内容

以 Backend 的位置模块为例，下列文件按实际调用需求创建。

```text
Positions/
  Interface/IPositionQuery.cs        查询只读快照
  Model/PositionSnapshot.cs         设备标识、位置及单位、采样时间、质量
  Interface/IPositionUpdate.cs       提交观测，返回是否生效及快照
  Event/PositionChanged.cs          多个独立消费者需要时公开变化事件
  Service/PositionService.cs        实现查询和更新接口
  Model/DevicePosition.cs           维护位置状态
```

公开接口与内部接口统一放在 `Interface/`，按 `I` 加能力名称命名。跨模块只依赖明确公开的接口及相关数据类型。目录本身不限制同一程序集内的访问，评审时检查调用方有没有引用内部实现。需要立即拿到结果时直接调用契约方法。需要先后顺序时由 Service 协调。统计等独立消费者可在自己的 `Event/` 下处理提交后的事件。不要用事件订阅顺序安排必经步骤。

`Constant/` 按业务职责分文件存放模块内部业务常量，`Enum/` 存放内部枚举。其他模块需要理解位置质量时，由 Positions 在 `Enum/` 定义公开的 `PositionQuality`，由提供方映射内部值。PLC 缺测码留在协议实现，调度允许的数据年龄留在任务参数。避免把这些值集中到全局常量类。

同一项目内的目录无法强制隔离访问。评审时检查 Dispatch 的类型引用，确认只使用 Positions 的公开契约。离线用假的 `IPositionQuery` 返回过期快照，验证调度拒绝这份位置且无需访问位置表。

### 每个枚举一个同名文件

Backend 和 Edge 的手写枚举都保留业务前缀。例如刮板机的运行状态和控制模式分别定义在 `Scraper/Enum/ScraperRunningState.cs` 和 `Scraper/Enum/ScraperControlMode.cs`。即使两者都描述设备状态，也不合并到 `ScraperStateEnum.cs`。

跨模块公开的枚举同样单独成文件，例如 `Positions/Enum/PositionQuality.cs`。调用方复用该类型。评审时核对每个文件只定义一个枚举，去掉 `.cs` 后的文件名与类型名完全一致。

### 业务常量按职责拆分

Backend 和 Edge 统一采用“模块名 + 职责 + Constant”，类名与文件名一致。以下是刮板机模块中三种职责都有业务常量时的示例。

```text
Scraper/Constant/
  ScraperAlarmConstant.cs
  ScraperStateConstant.cs
  ScraperCommandConstant.cs
```

即使只有报警服务使用某个固定的内部报警分类标识，也放进 `ScraperAlarmConstant`。不要把三类常量集中到 `ScraperConstant.cs`，也不预建空类。检查新增报警分类时，状态和命令常量文件应保持不变。现场可调的报警阈值由配置或任务参数提供。

### 服务接口与实现的命名

已有服务接口时，检查接口和实现是否分别位于 `Interface/IMqttService.cs` 和 `Service/MqttService.cs` 这样的同级目录。接口名以 `I` 开头，默认实现使用服务名。避免 `Service/Impl/MqttServiceImpl.cs`。同一接口有多个实现时，用具体用途区分，例如 `TcpService` 和 `SimulatedTcpService`。没有替换需求的内部服务可以只保留实现类。

### 什么时候给 Service 配接口

只有一种实现且调用方无需替换时，直接使用具体类。比如在统一上报的方案中，离线测试 `ScraperReportService` 时，只需把 MQTT 发布器换成记录消息的替身，就给发布器定义接口。验证同一组观测能产生预期消息且无需连接代理。给上报服务额外配一个同名接口并不能替换发布器。

如果调用方确实需要在两种报警处理实现之间切换，可以定义 `IScraperAlarmService`。只列出调用方需要的方法，并验证切换实现时调用方的业务代码无需修改。

### 新增代码前，先问什么变化会让它跟着改

- **业务变化**：例如 MQTT Handler 映射位置观测，Positions 更新可信快照；调度 Service 读取快照、调用规则并协调保存。任务对象维护合法状态转换。判断位置年龄是否满足任务要求，即使写成静态纯函数也归 `Dispatch`，复杂到需要独立测试时可放 `Dispatch/Rule/PositionEligibility.cs`。不要在回调和 Service 各写一遍。
- **固定值变化**：业务常量从首次使用起就按职责放入所属模块的 `Constant/`。枚举跟随使用它表达状态的业务。现场可调的阈值走配置或任务参数，点表缺测码跟协议版本，多端约定的线码跟契约。数值相同不代表应共享。
- **纯计算复用**：先用 .NET 标准库，单处逻辑留在调用点或私有方法。同机型多个协议版本共用的位提取先留在该机型的 `Protocol/`；确有独立模块需要且输入、单位、边界行为和变化原因都一致，再考虑本端根目录 `Utils/`。按能力命名，优先无状态静态方法，不默认套 `Common/`。扩展方法也按同一标准归属。
- **通用日志辅助**：一个工具一个文件。需要统一注册、补充公共字段或脱敏时，按[日志规范](../observability/events.md)放在本端 `Utils/LogUtils.cs`，与其他工具并列，不另建日志目录。业务事件仍由观察到事实的模块记录。
- **外部依赖变化**：读库、发布 MQTT、访问 PLC 交给对应适配器，不放进静态工具类。需要切换实现或离线替换时再引入接口，不为每个 Service 固定生成接口、Manager 和 Repository。

**离线验证**：固定当前时间，给两个任务同一份质量有效、采样于 3 秒前的位置快照。允许年龄分别为 2 秒和 5 秒，位置年龄判定应分别拒绝和通过，原快照不变。这里只验证年龄条件，不代表允许启动。若修改其中一个阈值需要改解码器或公共工具，重新检查归属。

## 一次只解决一个可验证的问题

例如看板要显示当前位置。首版用离线样本验证解码、更新和查询，复用现有查询入口。若后来复现「较早的采样覆盖了新位置」，先确认协议是否提供同一设备、同一会话内严格递增的序号。若有，只在位置更新处比较序号，避免在每个订阅器和页面重复过滤。依次输入 10、12、11，查询应保留 12 的位置，再输入 13 应正常更新。序号能回绕或跨会话重置时，先核对排序约定，不能直接套用大小比较。

## 规则先返回决定，执行者再做 I/O

以下方法只处理已验证身份、任务、批次和完成证据的候选回执。调用者提供非空当前步骤，`isExecuting` 来自当前持久状态；返回值不是事务结果。

```csharp
public enum Decision { Ignore, VerifyStop, TrySettle }

public static class StepRules
{
    public static Decision Decide(string currentStep, string? reportedStep,
        bool stopRequested, bool isExecuting)
    {
        if (string.IsNullOrWhiteSpace(reportedStep) || reportedStep != currentStep)
        {
            return Decision.Ignore;
        }

        // 停止与完成可能交错，必须先核对停止结果，避免结算后自动派下一趟。
        if (stopRequested)
        {
            return Decision.VerifyStop;
        }

        return isExecuting ? Decision.TrySettle : Decision.Ignore;
    }
}
```

验证：当前 B、回执 B、执行中且未停 → 尝试条件结算；A 的迟到回执 → 忽略；B 已请求停止 → 核对停止。按设备取“第一条运行任务”再置完成会把 A 的结果算给 B。业务拒绝返回稳定原因码与可读说明；坏数据隔离到受影响字段；基础设施异常回滚并保留原异常，查库失败不能当作仓空闲。

## 参数何时生效

问清单位、范围、修改权和生效点。连接目标与绑定来自部署配置，启动强类型校验，切换前隔离旧写入者。工艺容差等若需审批和追溯，用版本化参数，任务开始时保存快照；测试改参只影响下一单。点位偏移留在 `Edge/Machines/<机型>/Protocol/` 的对应版本，互锁写成规则，运行事实存库，秘密取自受控密钥源。缺关键值时给出字段名和原因，限制受影响能力；配置文件统一在重启时重新读取。

### 配置类按应用、通信和业务职责归属

项目根目录的 `Config/` 仅放应用级配置类。通信模块与机型模块各自维护配置类。外置 JSON 路径保持不变。类名采用“用途或机型名 + Config”，一类一个同名文件。启动时按以下对应关系绑定并校验。

| 源码文件 | 部署时读取的配置 |
|---|---|
| `Backend/Communication/Mqtt/Config/MqttConfig.cs` | Backend 实例的 `appsettings.json` 中的 MQTT 配置节 |
| `Edge/Config/EdgeConfig.cs` | Edge 实例的 `appsettings.json` 中的身份和机型选择 |
| `Edge/Communication/Mqtt/Config/MqttConfig.cs` | Edge 实例的 `appsettings.json` 中的 MQTT 配置节 |
| `Edge/Communication/Tcp/Config/TcpConfig.cs` | Edge 实例的 `appsettings.json` 中 PLC 连接的 TCP 参数 |
| `Edge/Machines/Scraper/Config/ScraperConfig.cs` | 刮板机实例的 `Config/ScraperConfig.json` |

新增抛料机配置时，检查 `Edge/Machines/Discharger/Config/DischargerConfig.cs` 位于抛料机模块内，项目根目录下不重复定义。两种配置类随同一份程序发布，每个实例只加载自身机型的业务 JSON。

### 发布和升级时保留现场配置

Backend 和 Edge 的配置类随代码编译。现场可编辑的 JSON 独立存放，启动时按实例配置路径读取。普通发布与单文件发布都要检查外置文件可用，避免把现场值写入 DLL、嵌入资源或仅存在于单文件包内。发布包可带示例模板，首次部署时单独初始化，升级前备份现场文件。升级时只替换程序和模板，逐项核对新增必填字段，禁止用默认文件覆盖实例配置。

### 基础配置集中，业务配置独立

1. Backend 和 Edge 启动时从实例的 `appsettings.json` 读取日志、MQTT 等基础配置。Edge 还读取 PLC 连接和设备绑定，核对台账后按机型加载对应的业务文件。例如刮板机从 `Config/ScraperConfig.json` 读取链速显示精度。限定业务文件可提供的字段，禁止覆盖连接和身份。
2. 所有配置文件只在启动时读取。关闭宿主默认配置源及自定义 JSON 源的文件重载，检查日志组件没有另行监听文件。启动校验通过后统一使用该次配置快照。运行中不重新读文件，不自动重启。
3. 重启时若必需文件缺失、JSON 损坏或参数越界，报告文件、字段与原因，隐藏密钥。限制受影响的功能，禁止猜测目标或回退到其他机型。

**离线验证** 在临时实例目录同时修改日志等级和链速显示精度。确认运行中的值均不变，重启并通过校验后两项一起生效。再用损坏的机型文件验证重启时拒绝装配相关业务。模拟替换程序文件，确认两份现场配置均未被覆盖。
