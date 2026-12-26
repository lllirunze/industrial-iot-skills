# Backend 与 Edge 的双向通信和存储

默认只交付两个应用。前端和 Unity 是外部调用方，PLC、MQTT Broker 和数据库是对接对象。下图包含可选的命令路径。只读项目保留观测上报、存储、查询和推送，以及轮询协议必需的读请求。用模拟驱动验证采集可以更新看板，控制写入次数为零。需要远程操作时单独核对控制权、目标、互斥、联锁与反馈。只有明确要求自动编排任务时才加入调度模块。图中箭头表示数据流，TCP 建连方和报文时序以现场协议为准。

```mermaid
flowchart LR
    C[前端 / Unity] -->|REST 提交与查询| B[Backend]
    B -->|REST 受理结果 / 快照 / 历史| C
    B -->|SignalR 状态变化 / 报警变化 / 命令进度| C
    B -->|b2e/v1/command/D01| Q[MQTT Broker]
    Q -->|b2e/v1/command/D01| E[Edge · 每机一实例]
    E -->|TCP 请求帧| P[PLC]
    P -->|TCP 应答或主动上报| E
    E -->|e2b · 遥测与回执| Q
    Q -->|e2b · 遥测与回执| B
    B <-->|业务记录与时序查询| D[PostgreSQL + TimescaleDB]
```

| 场景 | 协作方式 | 验收重点 |
|---|---|---|
| 下发命令 | REST 入口 → Backend 授权、目标和占用校验 → 记录命令 → MQTT → 指定 Edge 校验并交给机型对象 → 协议编码 → TCP 写入 | 用命令号跟踪，分别记录受理、发布、本机写入与现场证据 |
| 上报数据 | Edge 接收完整帧，按协议解码。独立观测走 telemetry，能关联命令的反馈走 receipts，同帧可产生两种消息 | PLC 主动上报无需先有 REST 请求。观测更新孪生，回执按证据推进命令 |
| 实时推送 | Backend 用例采纳并提交变化 → SignalR → 有权限的前端或 Unity 连接 | 在线时直接消费推送。首次订阅和重连用 REST 快照衔接，不定时查询，不透传 MQTT 原始报文 |
| 存储与查询 | Backend 用例处理消息，将业务状态和历史样本写入对应表。REST 查询读取当前快照、命令阶段或时间区间内的历史 | 查询不触发 PLC 读写。历史补录不回退当前状态，也不派发命令 |

**依据与限度**：ISO 23247-2:2021 §3、§5.2、§5.3.1 区分域与实现实体。可观测制造域是被表示的现实对象，在孪生框架之外；框架内区分设备通信域、数字孪生域和用户域。这里把边缘、站点服务和消费端映射到这三类职责。域不等于进程；以下文件夹、数据库与消息方案是工程建议，不是标准条款或合规证明。

## 一个 Backend 与多个 Edge

这是新项目的默认组织方式。一个后端集中维护台账、孪生状态和跨机调度。每个 Edge 实例只对接一台机器，所有实例使用同一个发布包。新项目按团队约定使用小写的仓库级目录（`src/`、`tests/`、`docs/`、`scripts/`）。C# 项目目录及内部源码目录采用 PascalCase，例如 `src/Edge/Machines/ShipLoader/`。已有项目沿用原有约定。以下三台机器仅作示范，目录按实际需求创建。

```text
src/
  Backend/
    Communication/SignalR/   Hub 管理订阅，推送器发送状态、报警变化和命令进度
    Persistence/             数据库连接、ORM 注册与事务支持
    Communication/Mqtt/      订阅观测和回执，按需发布命令
    Positions/               位置状态、更新规则和只读查询
      Controller/PositionController.cs  位置查询的 REST 请求绑定与响应
      Repository/PositionRepository.cs  位置查询与持久化
    Dispatch/                有调度需求才加任务和占用规则
  Edge/
    Program.cs               读取实例配置，向 DI 容器注册机型、协议和驱动
    Startup/EdgeInitializer.cs  由 .NET Host 调用，协调启动检查和退出
    Factory/MachineFactory.cs  校验实例绑定，按机型键从容器取得业务对象
    appsettings.json         实例基础配置，包括日志、MQTT、PLC 和设备绑定
    Config/EdgeConfig.cs     实例身份与机型选择
    Config/ScraperConfig.json  刮板机实例的专属业务参数示例
    Machines/
      Scraper/               刮板机业务
        ScraperMachine.cs        机型入口，接收观测并管理状态更新
        Model/ScraperState.cs    实时状态及自身判断
        Config/ScraperConfig.cs  刮板机业务配置类
        Rule/ScraperRunningRule.cs  需要独立测试的复杂运行判断
        Protocol/ScraperProtocolV1.cs
      Discharger/            抛料机业务
        Protocol/DischargerProtocolV1.cs
      ShipLoader/            装船机业务
        Protocol/ShipLoaderProtocolV1.cs
    Communication/Tcp/
      Config/TcpConfig.cs
      Interface/ITcpService.cs          其他模块调用 TCP 的统一契约
      Service/TcpService.cs            实现契约，协调内部服务
      Service/TcpConnectionService.cs  管理连接与重连
      Service/TcpReceiveService.cs     每个会话唯一的接收入口
      Service/TcpSendService.cs        统一发送完整报文
      Service/TcpHeartbeatService.cs   仅协议约定应用层心跳时启用
    Communication/Mqtt/      发布观测和回执，按需订阅本机命令
tests/
  Backend.Tests/Positions/
  Edge.Tests/Machines/
```

两端的 `Communication/Mqtt/` 采用相同的职责划分。其他模块通过 `Interface/IMqttService.cs` 调用，`Service/MqttService.cs` 协调连接、发布与订阅。MQTT 业务载荷放在所属业务模块的 `Message/`。发布结果等仅用于进程内调用的类型放在通信模块的 `Model/`。两端通过 Topic 和载荷约定互通。

Backend 和 Edge 可以各自构建部署。机型目录随 Edge 一起发布，无需为每台机器复制项目。两端各自接入 MQTT Broker，按[消息契约](../data-and-contracts/evidence.md)协作，避免互相引用业务实现。首版可将主题表与 JSON 样本放在仓库的 `docs/mqtt/`，两端测试读取同一份样本。仅验证一个离线属性时，可以先在测试进程内组合样本适配器和业务对象。

## 从状态归属推导模块目录

以「看板显示位置，调度判断位置是否可用」为例。先分清不同事实，不用一个 `IsOnline` 或 `Status` 代替它们：

| 事实 | 谁维护、依据是什么 | 断线后如何解释 |
|---|---|---|
| 连接是否可用 | Edge 的 Driver 根据当前会话维护 | 重连只恢复通信，不证明位置已更新 |
| 最后可信位置 | Backend 的 Positions 根据带设备标识、单位、质量和采样时间的观测更新 | 保留最后可信值及时间，标出失联或过期，不用零覆盖 |
| 位置是否满足本次调度 | Dispatch 读取快照，按任务要求判断质量与数据年龄 | 证据不足时不允许新启动，不反写位置质量 |

**Backend 一级按业务或独立技术能力划分，二级按实际职责分组。** `Positions` 和 `Dispatch` 分别维护观测事实与业务决策；`Api`、`Communication`、`Persistence` 负责对接外部系统，不拥有调度规则。团队约定 Backend 业务模块和 Edge 机型模块按职责建目录，目录名统一用单数。即使只有一个模型和一个服务，也分别放进 `Model/` 和 `Service/`。调度需要协调多步操作、维护任务状态并独立测试资格规则时，可这样展开：

```text
Backend/Dispatch/
  Service/DispatchService.cs          读取位置快照，调用规则，协调任务与保存
  Model/DispatchTask.cs               维护任务状态和允许的转换
  Rule/PositionEligibility.cs         判断快照是否满足任务要求
```

应用级配置类放在项目根目录的 `Config/`，通信和业务配置类放在所属模块的 `Config/`。例如 `Backend/Communication/Mqtt/Config/MqttConfig.cs`、`Edge/Machines/Scraper/Config/ScraperConfig.cs`。业务规则文件仍放在所属模块的 `Rule/`。每个枚举单独使用与类型同名的文件。内部枚举放在所属模块的 `Enum/`，例如 `Scraper/Enum/ScraperRunningState.cs`。跨模块公开的枚举放在提供方的 `Enum/`，例如 `Positions/Enum/PositionQuality.cs`。没有对应文件就不建目录。两个模块都需要调度结论时，复用调度入口，不把判定搬进 `Common/Utils`。

**Service 按实际业务职责拆分。** 这是 Backend 和 Edge 共用的团队约定。刮板机只需上报状态时，一个 `ScraperStateService` 就够了。位置和速度随同一份快照上报，无需按字段拆分。若 Edge 还要独立跟踪 PLC 上报的报警变化，就在同一 `Service/` 下增加 `ScraperAlarmService`。若只需展示 PLC 故障码，随状态上报即可。

**设备报警只由 PLC 产生和解除。** 按团队约定，Edge 依照机型协议解析并上报故障位或故障码，Backend 记录并展示。即使刮板机温度升高，软件也不自行判定电机过热。通信中断单独记录为运行诊断。

离线回放一次 PLC 过热报警，随后模拟断线和重连。断线期间保留最后一次报警并标明当前状态未知，重连本身不能解除报警。只有收到协议规定的有效解除信号才能记录恢复。若以故障码消失表示解除，须确认收到的是完整有效的故障清单。

**一次持续故障只记一条报警。** Backend 按设备编号和故障码查找未恢复记录。首次上报时新增，持续上报时保留原开始时间，收到 PLC 有效解除信号后在原记录填入恢复时间。解除后再次发生才新增。不同设备的相同故障码分别记录。若同一设备多个部件可独立上报同一码，按机型协议再区分部件。

**中控查看报警，无需人工确认。** Backend 将报警发生和恢复写入数据库，提交成功后通过 SignalR 推送变化。中控台通过 REST 查询当前报警和历史记录。看到电机过热时，中控同事直接通知现场技术人员处理。软件不要求点击确认、登记维修或关闭工单。即使现场已通知修复，仍以 PLC 有效解除信号为准。

**报警字段按项目需要精简。** 只保留能满足故障识别、展示和查询的字段。恢复时间可空时，直接用它筛选未恢复记录，无需另存恢复标志。等中控台确实需要按等级筛选时，再增加报警等级。

**业务数据访问归所属模块的 `Repository/`。** 即使只是按编号查询，调用路径也为 `DeviceService → DeviceRepository → SqlSugar`。跨模块查询走提供方公开接口，避免直接引用其他模块的 Repository。根目录的 `Persistence/` 负责共用的数据库基础设施。无需访问数据库的模块不创建仓储文件。

**数据类型按用途分目录。** 以位置模块为例，`Message/` 定义 MQTT 载荷，`Model/` 维护业务状态，`Entity/` 映射数据库表，`Dto/` 定义 REST 请求和响应。对象间的字段转换集中在本模块的 `Mapper/`，按消息、实体和 REST 用途分别组织，普通字段优先由现成组件映射。Service 协调调用，Model 判断是否采纳观测。检查新增数据库审计字段时，REST 响应和 MQTT 载荷应保持原样。只负责采集上报的 Edge 机型无需创建 `Entity/` 和 `Dto/`。

**业务常量按职责分文件。** Backend 和 Edge 在所属模块的 `Constant/` 下按“模块名 + 职责 + Constant”命名。刮板机的报警常量放入 `ScraperAlarmConstant.cs`，状态常量放入 `ScraperStateConstant.cs`。只有报警常量时只建前一个文件。检查改变报警常量时是否需要改动无关的状态定义。可调参数、协议码和对外契约各随其归属维护。

**扩展方法与工具类按用途选择。** 先查标准库、已有组件和可用包。确需补充跨模块通用能力时，围绕单个类型且适合点号调用的扩展放在 `Extension/`，多个输入地位相同的计算放在 `Utils/`。设备规则和协议解析留在所属模块。

**通用工具默认一个工具一个文件。** Backend 和 Edge 各自在本端根目录的 `Utils/` 放跨模块复用、与业务无关的计算或技术辅助代码，不套 `Common/`。需要统一日志辅助时，直接用 `Utils/LogUtils.cs`，与其他工具文件并列，不为单个文件建 `Logging/`。业务模块决定记录什么，宿主负责日志输出。只有多个独立类确实需要分组时才增设子目录。

**Edge 按设备变化点组合，不照搬后端分层。** 例如检查只有两个文件的刮板机模块，应看到 `Scraper/Model/ScraperState.cs` 和 `Scraper/Service/ScraperStateService.cs`，不应看到两个文件直接放在 `Scraper/` 下或空的 `Rule/`。PLC 点表、字段编解码、单位换算与握手映射由各机型的 `Protocol/` 按版本维护。点表倍率归对应协议版本，不归机型常量或两端共享工具。若换点表但解码后仍是同一物理值，Backend 不应跟着改。

## 按触发方式划分后台任务

Edge 每到上报时刻读取一份完整快照，包含约定的全部状态字段。无需维护上一份发送副本、逐字段比对或另建变化上报通道。命令回执和协议要求独立传递的报警沿用各自契约。

周期采集、周期上报和定时归档各有独立周期时，分别由 Worker 触发。通信组件负责接收与心跳，业务状态变化按需通知独立消费者。仅当两步总在同一次触发中顺序完成且允许相互等待时，才共用一个执行循环。例如周期上报受网络延迟影响时，采集应能独立推进。

## 数据库只用逻辑关联

团队硬性约定：所有表一律不建物理外键，不依赖数据库级联更新或删除。普通业务表和时序表均无例外。用明确的关联字段表达关系，由 Service 通过 Repository 维护引用完整性。主键、唯一约束和索引仍按需使用。

## 按业务划分模块，按对象职责选择继承或组合

**Model 判断自身状态，Service 负责向外的业务。** 例如 `ScraperMachine.IsStateNormal()` 只回答本机状态是否正常，不主动查询料堆、仓库或数据库。`ReclaimService` 调用各对象的判断，结合仓库占用等条件评估本次能否取料。本机正常不等于获准启动。复杂计算可按需提取纯规则，但不把跨对象协调交给 Rule。

Backend 和 Edge 都适用。Backend 优先按设备、任务、报警等业务划分模块。新增机型的专属行为可以留在模块内的子类，不因增加机型就新建一级模块。只有形成独立业务职责时才考虑拆分。

当多种对象确实属于同一类、遵守共同规则且能在同一调用处互换时，用 `Base` 前缀的基类维护共性，子类实现差异。例如 `BaseMachineTask` 维护通用生命周期，`ReclaimTask` 与 `StackingTask` 分别判断各自的完成条件。仅共享工具或通信能力时用组合，不为每个模块预建基类。

**基类默认声明为 `abstract`，只保留所有子类都需要且含义一致的最小能力。** 先看实际调用方和子类，只有部分子类使用的属性和方法留在子类；局部共用的能力优先通过组合复用。例如链速只属于刮板机，不让其他机型继承一个永远不用的链速属性。若没有稳定的共同规则，不建基类。

**自定义类默认只允许一层继承**：具体类直接继承基类，例如 `BaseMachine → ScraperMachine`。不为轨道行走等局部能力插入中间基类；多种机型确需复用时，组合独立组件。此限制针对团队自定义的类层次，不计框架自身的继承链。

同一模块内职责相同的基类与子类放在同一目录，各用同名文件，不单设 `Base/`。例如 `BaseMachine` 和 `ScraperMachine` 都放在 `Device/Model/`。

## 多机型默认用接口与组合复用能力

`Machines/Interface/IMachine.cs` 只声明公共调用方确实需要、所有机型都能履行的能力。各机型分别实现接口，通过构造函数引入可复用的组件，各自持有状态。默认不建 `BaseMachine`。只有多种机型长期遵守同一套固定流程，且组合已造成明显重复时，再评估抽象基类。

验证时给装船机增加臂架观测，检查刮板机、抛料机和公共采集循环都无需增加空方法或机型分支。

## 一台机器的实时状态由谁维护

每台机器在自己的 Edge 实例内由一个 Machine 对象维护实时业务状态。以刮板机为例，`ScraperMachine` 持有 `ScraperState`，接收观测后统一更新位置、速度和质量。上报、报警等消费者通过公开接口获取只读快照。避免各模块写全局静态字段或另设可写缓存，造成同一台设备出现两份相互冲突的状态。

**Backend 每个进程使用一个单例 `MachineManager`**，由设备模块按设备标识统一管理各机型实例，对其他模块只提供已提交的只读快照。不按机型分别维护集合，也不在 `DeviceService` 中另存一份。设备台账增删改查和业务协调仍归 Service，通信连接状态仍归通信服务。

PostgreSQL 保存最后可信值、原采样时间和最新质量，TimescaleDB 保存观测历史。重启后从数据库读出的值仅作上次记录展示。只有新鲜、有效且来源匹配的观测才能恢复实时标记，重连不能刷新采样时间。

### 重启后按数据类型恢复

| 数据 | 重启后如何处理 |
| --- | --- |
| 实时设备状态 | Edge 等待 PLC 新观测，Backend 等待 Edge 有效上报。旧值带原采样时间显示为“上次记录”，心跳不能恢复实时标记。 |
| 历史记录 | Backend 按需查库，保留原时间和质量。查询历史无需等待设备上线，也无需启动时加载全部历史。 |
| 未完成任务 | Backend 读取任务、当前步骤及资源占用，先核对现场进度。恢复任务记录不会触发自动续跑。 |
| 未确认命令 | 保留最后有证据的阶段，按设备、命令和原会话核对。证据不足时保留占用，不自动重发或改派。 |

只做采集展示的项目用前两行即可。启用控制时，核对期间阻止受影响的新启动，保留监测和授权停止路径。

## 先画对象如何协作

业务 Model 可以根据自身数据做判断并维护状态。Service 安排调用顺序，通过适配器读写数据库或收发消息。以显示设备位置为例，先确定谁能改变哪项事实，再决定文件名。

1. Edge 的 Driver 读取原始数据，Protocol 按点表版本解码成带单位的观测。机型对象解释该观测在本机的业务含义，采集循环只调用已装配的对象。
2. Backend 通过 `MachineManager` 定位设备。`DevicePosition` 通过 `Observe` 判断位置更新，Service 协调持久化，提交后才由 `MachineManager` 发布新版本。API、定时器和消息回调不直接改设备属性。
3. REST 提供当前快照，SignalR 推送后续变化。两者共用只读视图与版本规则。若需要调度，由调度对象判断这份快照是否满足本次任务要求。驱动与数据库实现在启动处装配。简单的无状态换算可以保留为函数。

不要让 Dispatch 直接改位置表或自己解码设备帧。同一进程内直接调用查询方法即可，已有跨进程边界时再定义消息或 API。用两次变化验证分工：改报文字节序时调度测试不变，改调度允许的数据年龄时驱动测试不变。

Backend 内部先按模块组织，出现独立发布或隔离需求时再拆分后端服务。默认由 Backend 统一维护 PostgreSQL 普通表和 TimescaleDB 超表，Edge 不直连业务库。普通表保存台账、任务、命令与当前快照，超表保存按时间查询的观测历史；以设备数 × 每秒样本数 × 单条字节 × 保留秒数估算，再实测峰值和索引。历史写入拖慢实时更新时再分离写入与存储；有多站分析需求再增加中心汇聚。

## 用需求变化检查目录边界

| 需求 | 预计改动 | 应保持不变 |
|---|---|---|
| 加一台同型号刮板机 | 新实例的台账、绑定与配置 | Edge 发布包和原实例的状态 |
| 新增装船机，沿用现有协议和观测契约 | Edge/Machines/ShipLoader、启动映射和对应测试 | 公共采集循环、已有机型、Backend 查询 |
| 更换报文字节序，物理含义不变 | `Edge/Machines/<机型>/Protocol/` 中对应的解码器和样本测试 | 机型业务、调度判断 |
| 更换底层 PLC 通信库 | Edge/Communication/Tcp 和启动注册 | 点表、机型规则与 MQTT 消息 |
| 更换 MQTT 客户端库 | 对应端的 Communication/Mqtt 和启动注册 | 机型、PLC 点表、消息语义 |
| 只收紧调度允许的位置年龄 | Dispatch 的资格规则或任务参数及边界测试 | Positions 的可信值、看板快照、Edge 解码 |
| 增加只读看板 | 复用已有快照与推送契约 | 位置质量规则和写入入口 |

若改动超出预期，先定位新增的依赖或契约变化，再用[十条核心架构原则](principles.md)判断是否需要调整职责。
