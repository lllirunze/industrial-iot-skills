# 让维护者知道去哪里改

先从一个成功用例倒推职责。例如“当前趟完成后只结算一次”：适配器读取回执，规则判断是否属于当前趟，用例协调事务，存储层保证只有一次提交。小功能用一个具名方法即可，跨调用需要保持一致的状态再封装成对象。

## 先找可复用组件，再决定写多少代码

1. 从这次要通过的输入输出样本出发，查项目已有实现、.NET 标准库、`.csproj` 和 `Directory.Packages.props`。已有合适能力时沿用，避免为同一用途再装一套库。
2. 查看 `NuGet.Config` 配置的可用源和团队组件目录。优先用组织维护的二方件，再评估第三方包。无权查看内部源时标注未核实，不能据此断定没有内部包。不要输出包源凭据。
3. 核对包来源、许可、维护和安全公告、目标框架及传递依赖。沿用项目版本管理方式，在实际使用的项目引用兼容版本。按部署条件验证还原、构建和最小行为测试，离线环境另核对包缓存或镜像。
4. 能通过已有扩展点解决的问题只补适配。确需自研时说明查过哪些组件、何处不满足要求、如何验证替代实现。例如复用 MQTT 客户端处理协议收发，自己维护项目的 Topic 与载荷约定。

## Backend 的 REST 入口

在 `Backend/Api` 或已有业务模块的端点中处理身份上下文、路由、请求绑定和响应映射。REST 与 MQTT 入口都调用业务用例，避免 Controller 直接发送 TCP 帧、订阅 MQTT 或拼接 SQL。默认不生成前端或 Unity 工程。

| 示例请求 | 后端行为 |
|---|---|
| `GET /api/devices/D03/state` | 读取授权范围内的当前快照，返回属性、单位、质量与采样时间。没有数据时明确缺测 |
| `GET /api/devices/D03/history?property=BoomExtension&from=...&to=...` | 校验设备权限和时间范围，调用[时序查询](../persistence/transactions.md)，不改变当前状态 |
| `POST /api/devices/D1/commands` | 转交命令用例校验授权、绑定、占用和业务条件。受理记录提交后可返回 202、命令号和查询地址，后续由[消息处理](../messaging/receipts.md)推进 |
| `GET /api/commands/C42` | 核对访问权限，返回后端最后确认的阶段。进度变化通过 SignalR 推送 |

只做查询时不创建命令入口。离线测试用假发布器断言所有 GET 均不发布命令，提交失败时不返回已受理。

## Service 按调用方需要区分的结果选择返回方式

| 场景 | 推荐表达 | 离线验证 |
|---|---|---|
| 成功查询列表 | 直接返回只读列表 | 没有匹配设备时返回空列表 |
| 允许查无记录或测量缺失 | 设备查询返回 `Device?`。位置快照用 `double?` 表达米数，另带质量和采样时间 | 区分缺测和有效的 0 米，保留上次可信值时标明当前质量 |
| 操作可能因业务条件被拒绝 | 例如创建设备返回 `Result<Device>`，失败时提供稳定原因码和可读说明 | 重复编号返回 `DeviceCodeExists`，不重复写入 |
| 外部依赖故障或意外程序错误 | 通过异常传递，保留原始原因 | 模拟数据库连接失败，确认不会被解释为查无记录、空列表或编号可用 |

先复用项目已有的 Result 类型或二方件，缺少时再评估兼容的 NuGet 组件。仅在调用方需要区分业务结果时使用。Service 返回约定与 REST 响应格式分别设计。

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

Edge 通过组合复用驱动，通过多态替换机型行为。避免把所有机型能力塞进共同基类，迫使不支持的机型留空实现。REST 的 DTO 和 MQTT 消息可以只放数据，简单无状态判断仍可用纯函数。

## 什么放在哪里

| 变化原因 | 首选归属 | 判断例子 |
|---|---|---|
| 只依赖输入 | 使用点旁的纯函数 | 字节序转换可共用；各机型“到位”的容差不同则各自维护 |
| 不变量或状态变化 | 业务规则、批次对象或每设备组件 | 一组步骤先验连续性；有版本的脉冲随连接创建和释放 |
| 访问外部资源 | 由用例注入的适配器 | 存储、时钟、发布器便于替换；纯类无需逐个配接口 |
| 多端必须一起遵守 | 轻量契约 | 主题、消息载荷、线码；不引用 ORM、驱动或宿主 |

新代码先归业务模块，再按职责分目录，目录名统一用单数。Backend 和 Edge 都从每类首个文件开始分类。例如新增刮板机状态与服务后，检查两个文件分别位于 `Edge/Machines/Scraper/Model/ScraperState.cs` 和 `Edge/Machines/Scraper/Service/ScraperStateService.cs`，避免直接放在机型根目录。应用级配置类放在项目根目录的 `Config/`，通信和业务配置类放在所属模块的 `Config/`。已有工程有明确目录约定时沿用该约定，不为套模板搬文件。

独立业务类一类一文件，测试对应拆分，如 `StepRules.cs` 与 `StepRulesTests.cs`。在真实变化点留替换入口，例如新增机型注册处理器，而不是在每个调用点增加设备号分支。

### 同一条位置数据如何分目录

团队约定按用途区分类型。以 `Backend/Positions/` 收到设备 D1 的 12.3 米位置为例。

| 文件 | 职责与示例字段 |
|---|---|
| `Message/PositionTelemetryMessage.cs` | MQTT 载荷包含设备、位置、单位、质量、采样时间和序号 |
| `Model/DevicePosition.cs` | 判断是否接纳观测，维护最后可信位置及时间 |
| `Entity/PositionEntity.cs` | 映射数据库中的位置记录、主键和写入时间 |
| `Dto/PositionQueryRequest.cs` | 定义 REST 查询入参，例如设备编号 |
| `Dto/PositionResponse.cs` | 定义 REST 响应，例如最后可信位置、采样时间和当前质量 |

### 在所属模块的 Validator 目录校验请求

按操作拆分校验器，例如 `Device/Validator/DeviceCreateValidator.cs` 与 `Device/Validator/DeviceUpdateValidator.cs`。入口绑定请求后，Service 先调用对应校验器，集中检查必填字段、长度和字段间关系。校验失败时返回字段及原因，避免多个入口重复写判断。

设备编号查重由 Service 协调查询，数据库唯一约束防止并发重复写入。设备状态规则仍由业务对象维护，PLC 帧校验仍归机型协议。离线输入空编号，断言返回字段错误且未访问存储。再输入合法编号，验证请求继续进入查重流程。

### 在所属模块的 Mapper 目录复用映射组件

需要在不同用途的对象间转换时，按实际方向创建文件。以 `Backend/Positions/Mapper/` 为例。

| 文件 | 调用位置 | 转换示例 |
|---|---|---|
| `PositionMessageMapper.cs` | MQTT 入口 | `ToObservation(message)` 将遥测消息转为业务观测 |
| `PositionEntityMapper.cs` | PositionRepository | `ToEntity(snapshot)` 将快照映射为数据库实体 |
| `PositionDtoMapper.cs` | REST 入口 | `ToResponse(snapshot)` 将只读快照转为对外响应 |

普通字段优先使用已有映射库或内部二方件。新项目没有合适方案时，优先评估第三方 NuGet 包 [Riok.Mapperly](https://mapperly.riok.app/docs/getting-started/installation/)。在使用它的项目中声明映射方法，由源生成器在构建时生成实现。无需自行编写通用属性复制器。

例如 `Mapper/PositionDtoMapper.cs` 使用项目已有的 `PositionSnapshot` 和 `PositionResponse`。假设两者都包含同名同义的设备编号、可空米数、质量和采样时间。

```csharp
using Riok.Mapperly.Abstractions;

[Mapper]
public partial class PositionDtoMapper
{
    public partial PositionResponse ToResponse(PositionSnapshot snapshot);
}
```

REST 入口调用 `mapper.ToResponse(snapshot)`。检查生成代码和未映射成员诊断。只对同义、类型兼容的字段采用自动映射。字段改名优先用组件配置，特殊语义交给所属业务规则。写入场景只接受明确允许的字段，防止请求覆盖内部标识和审计字段。

Service 协调流程，Mapper 不访问数据库、不发布消息。由 `DevicePosition.Observe` 判断旧观测能否更新状态。Edge 已按点表倍率转换为米的值直接传递，避免再次缩放。

离线分别输入 12.3 米、0 米和缺测，检查 `ToObservation` 保留单位、质量、采样时间和原始数值语义，缺测不能填成零。

避免将数据库实体直接序列化为 REST 响应或 MQTT 消息。同一用途下，字段含义、可见范围和版本要求一致时可复用类型。无需为尚不存在的入口创建副本。

离线输入有效位置后再输入一条缺测消息，检查响应保留上次可信值并标明当前缺测。为实体增加内部审计字段，验证 REST 和 MQTT 的 JSON 样本均未新增该字段。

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
- **纯计算复用**：先用 .NET 标准库，单处逻辑留在调用点或私有方法。同机型多个协议版本共用的位提取先留在该机型的 `Protocol/`；确有独立模块需要且输入、单位、边界行为和变化原因都一致，再按下方示例选择本端根目录的 `Extension/` 或 `Utils/`。
- **通用日志辅助**：一个工具一个文件。需要统一注册、补充公共字段或脱敏时，按[日志规范](../observability/events.md)放在本端 `Utils/LogUtils.cs`，与其他工具并列，不另建日志目录。业务事件仍由观察到事实的模块记录。
- **外部依赖变化**：读库、发布 MQTT、访问 PLC 交给对应适配器，不放进静态工具类。需要切换实现或离线替换时再引入接口，数据库读写统一由所属模块的 Repository 执行。多个 Service 可以复用同一仓储，无需为每个 Service 生成配套仓储。

**离线验证**：固定当前时间，给两个任务同一份质量有效、采样于 3 秒前的位置快照。允许年龄分别为 2 秒和 5 秒，位置年龄判定应分别拒绝和通过，原快照不变。这里只验证年龄条件，不代表允许启动。若修改其中一个阈值需要改解码器或公共工具，重新检查归属。

### 扩展方法与普通静态工具方法怎么选

以多个模块离线分析模拟报文为例，先复用标准库和现有组件。下面的调用仅说明选型，有实际复用需求且现有组件不满足时再补实现。

| 需求 | 调用示例 | 归属与验证 |
|---|---|---|
| 完整字节数组转十六进制 | `Convert.ToHexString(data)` | 直接调用标准库，避免额外包装一层 `ToHex()` |
| 预览一份报文，超过上限时标明省略字节数 | `data.ToHexPreview(2)` | 扩展方法放在 `Extension/ByteExtensions.cs`。输入三个字节时预览前两个并提示省略一个，刚好两个时不提示 |
| 比较两份报文，找出首个差异偏移 | `ByteUtils.FirstDifference(left, right)` | 静态方法放在 `Utils/ByteUtils.cs`。交换两个输入应得到相同偏移 |

设备故障位的含义随点表变化，留在机型的 `Protocol/`。避免把它扩展到所有字节数组上。

### 用一次位置更新选择通信方式

默认只实现当前用例需要的调用。没有订阅者或排队需求时，不创建事件类型、队列或分发框架。

| 位置业务场景 | 选择 |
|---|---|
| 调度需要立即读取当前位置 | 直接调用位置模块的公开查询接口 |
| 先保存位置，提交成功后再评估任务 | 由协调 Service 顺序调用两个接口，提交失败时不触发评估 |
| 同一对象的状态改变，需要简单通知 | 有订阅需求时可用 C# `event`，明确何时取消订阅 |
| 位置更新后，统计和看板需要各自独立响应 | 按需评估进程内事件分发组件，验证重复订阅不会重复处理 |
| 实测发现消费速度跟不上，且允许异步处理 | 再考虑有界 `Channel<T>`，先确定顺序和队满策略。同一队列的多个读取者会分摊消息，不能保证每个模块都收到每条更新 |
| Edge 把观测传到 Backend | 沿用 MQTT，Backend 内部按上述场景选择调用方式 |

离线输入一条有效位置和一条重复观测，确认任务只评估一次。已有协调 Service 负责评估时，不额外订阅同一变化重复触发。

## 哪些工作需要独立 Worker

先看谁触发工作、是否有独立周期，以及慢操作会阻塞谁。Worker 触发 Service 执行业务，复用 .NET Host 的启停与取消机制。

| 场景 | 推荐执行方式 |
|---|---|
| PLC 周期轮询 | Edge 的 `AcquisitionWorker` 定时触发读取，复用 TCP 唯一接收循环。仅主动上报的设备无需额外轮询 |
| MQTT 周期状态上报 | Edge 的 `ReportWorker` 按上报周期读取最新只读快照，保留原采样时间和质量。只在状态变化时通知的场景无需再定时发布同一变化 |
| MQTT 消息到达 | 客户端回调接收并转交，避免再建 Worker 轮询消息或重复注册回调 |
| TCP 字节到达与心跳 | 每个会话由 `TcpReceiveService` 独占异步接收循环。心跳由相应通信模块按协议管理，复用收发入口 |
| 业务状态变化 | 默认直接调用公开接口，多步流程由 Service 协调。多方需要独立响应时再考虑事件 |
| 定时归档 | Backend 有独立归档计划时使用 `ArchiveWorker`，每次任务单独创建数据库作用域，不阻塞实时采集 |

若同一轮只读演示要求采集后立即上报且允许等待，可共用一个循环。避免同时启用逐帧发布和周期上报造成重复。最新快照策略仅适用于允许合并的状态，不能覆盖历史样本或命令回执。

**离线验证** 用可控时钟和模拟发布器暂停一次周期上报。推进两个采集周期，检查新观测仍被处理。恢复发布后核对快照的采样时间和质量。再模拟重连并注入一条消息，验证没有新增重复接收循环或回调。

### 上一轮尚未结束时如何处理（暂定）

先按业务选择触发方式。周期性工作由时钟触发，消息到达或状态变化由事件触发。错过调度时刻不代表上一轮已经失败。以下策略供新项目起步，实际周期、允许延迟和丢失要求由项目确认。

| 工作 | 暂定处理方式 |
|---|---|
| 周期轮询最新位置 | 上一轮未完成时跳过该次触发，保持原有时刻表，禁止并发补读。需要逐条保留的变化另行确认采集方案 |
| 普通实时快照上报 | 发送中出现多次更新时合并待发快照，仅保留最新版本和原始采样时间 |
| 历史样本写入 | 按设备和数据流有界排队、按序处理。队列满时显式报告积压，不能套用快照覆盖策略 |
| 定时归档 | 上一轮结束后再等待约定间隔，避免同一归档任务重叠 |
| 控制命令 | 按互斥范围和协议要求串行处理，超时不自动重发，保留未决状态与占用，保障授权停止路径 |

**离线验证** 用模拟时钟从 0 ms 开始每 100 ms 触发一次轮询，让首轮耗时 250 ms。按暂定策略应跳过 100 和 200 ms，下一轮在 300 ms 开始。此例只验证调度行为。根据实际耗时、跳过次数、数据年龄和队列积压复核策略。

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

### 启动时区分必填项和可选项

| 配置 | 省略时的处理 |
|---|---|
| Edge 的 `EdgeId`、`DeviceId`、`MachineType`、`Protocol`、`Driver` | 必填，缺失或与台账冲突时拒绝装配该实例的机型业务 |
| MQTT 代理地址、PLC 连接目标 | 启用对应通信时必填。Edge 主动连接 PLC 时须明确地址和端口，作为监听方时校验监听端点和对端绑定。离线模拟无需真实地址 |
| 日志等级 | 默认 `Information`，文本显示为 `INFO` |
| 日志单文件大小 | 可用项目约定的正数默认值，标明单位 MiB |
| 普通状态上报间隔 | 仅在默认值已满足下游时效要求并经验证时允许省略，否则要求显式填写 |

仅缺少可选项时补默认值。显式填写的非法值应报告配置文件、字段路径及失败原因，隐藏密钥，阻止受影响功能启动。修正文件后重启校验。

**离线验证** 用模拟连接器检查三组输入。缺少设备编号时不创建业务连接。省略日志等级时使用 `Information`。日志大小填负数时报告字段错误，不能静默套用默认值。

### 发布和升级时保留现场配置

Backend 和 Edge 的配置类随代码编译。现场可编辑的 JSON 独立存放，启动时按实例配置路径读取。普通发布与单文件发布都要检查外置文件可用，避免把现场值写入 DLL、嵌入资源或仅存在于单文件包内。发布包可带示例模板，首次部署时单独初始化，升级前备份现场文件。升级时只替换程序和模板，逐项核对新增必填字段，禁止用默认文件覆盖实例配置。

### 基础配置集中，业务配置独立

1. Backend 和 Edge 启动时从实例的 `appsettings.json` 读取日志、MQTT 等基础配置。Edge 还读取 PLC 连接和设备绑定，核对台账后按机型加载对应的业务文件。例如刮板机从 `Config/ScraperConfig.json` 读取链速显示精度。限定业务文件可提供的字段，禁止覆盖连接和身份。
2. 所有配置文件只在启动时读取。关闭宿主默认配置源及自定义 JSON 源的文件重载，检查日志组件没有另行监听文件。启动校验通过后统一使用该次配置快照。运行中不重新读文件，不自动重启。
3. 重启时若必需文件缺失、JSON 损坏或参数越界，报告文件、字段与原因，隐藏密钥。限制受影响的功能，禁止猜测目标或回退到其他机型。

**离线验证** 在临时实例目录同时修改日志等级和链速显示精度。确认运行中的值均不变，重启并通过校验后两项一起生效。再用损坏的机型文件验证重启时拒绝装配相关业务。模拟替换程序文件，确认两份现场配置均未被覆盖。
