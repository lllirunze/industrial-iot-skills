---
name: development
description: 在已有工业数字孪生、IoT 与机械控制契约内实现功能、修复已定位缺陷并补测，适用于 C#/.NET、PLC 驱动、MQTT 订阅、持久化与日志接入；不替代架构决策、只读评审或现场故障调查。
---

# 把已确认的行为写进代码

“按现有 Topic 实现订阅器”“修复旧回执推进新任务”用此流程。先满足用户指定的目标和交付形式：只问写法就给小例子，只要求方案或审查就不改文件。若问题是如何定协议、是否可靠或昨天为何重复动作，分别先做设计、评审或取证，不抢先实施。

**通用能力优先复用。** 先查项目已有实现和 .NET 标准库，再查组织内部共享的 NuGet 包（二方件），其次评估成熟的第三方包。能满足需求就直接复用，只为剩余缺口写代码，并说明原因。避免重复封装。Edge 普通设备状态按配置周期全量上报，即使数值不变也照发。优先用现有进程和存储解决问题，新增中间件前说明具体需求、现有方案的局限和额外运维成本。

1. **找依据。** 读项目约束、同模块入口到副作用的调用链、相邻测试、协议与台账版本。用一句话写出正常输入、预期结果及不得发生的动作。没有设计记录时可从项目取证，缺失事实单列。
2. **圈定最小改动。** 写 C# 或按要求重构时，先看下方「C# 写法」。新项目优先采用微软约定。讲解编码风格时，每条规则配一个简短的 C# 示例，只展示相关代码。沿用已有类型、配置入口与风格，每处改动都要能对应到本次行为或验证。无关改名、格式化、依赖升级和相邻重构留在范围外。涉及更改外部字段、完成条件、控制权或互斥范围时，说明影响和选项，待确认后再改相关部分。
3. **新功能先跑通一条正向链路。** 从最小输入走到用户能观察的结果，补一条正常流程测试。日常开发不预先穷举异常场景，发现问题后补对应的回归测试。契约、数据正确性和机械安全要求的检查仍随功能验证。没有明确要求或已观察到的问题，就停在这里，不预加重试、补偿、缓存或通用框架。专题资料按本次需求选用。
4. **修缺陷或补 DFX 时仍做最小改动。** 先用离线样本复现，或用明确的验收指标建立基线。找到最先偏离预期的位置，只在负责该行为的模块修正。复跑原正向用例和新增回归用例，达标即停。验证前核对连接目标和隔离方式，真实资源改用替身。

新增类、常量或提取工具方法前，按下方「工程组织」确认业务归属和最小复用范围。先找已有规则，通过明确入口跨模块调用，避免反向依赖或循环依赖。Model 判断和更新自身状态；涉及其他对象、跨模块协作或外部读写的业务由 Service 负责。独立周期任务由 Worker 触发与转交，通信接收和心跳复用组件已有机制。

新项目默认只实现采集、查询和展示。仅做监测时不生成控制端点、命令订阅、PLC 控制写入或调度模块。远程控制和自动调度分别按已确认的需求增加。

默认只实现一个 `Backend` 和多个单机 `Edge` 实例。Backend 向前端和 Unity 提供 REST API 和 SignalR 实时推送，负责 PostgreSQL 业务数据；实时状态默认只存内存，观测历史默认不保存，项目明确提出曲线、追溯或分析需求时才按设备和属性增加 TimescaleDB 历史。Edge 通过 TCP 收发 PLC 报文。实现 Edge 时先读下方「设备接入」，在启动处按配置组合机型对象、PLC 协议和驱动。Backend 和 Edge 通过各自的 Communication/Mqtt 适配器发布与订阅，业务对象只处理业务数据。

新项目的仓库级目录用小写（如 `src/`、`tests/`），C# 项目目录及内部源码目录用 PascalCase。Backend 业务模块和 Edge 机型模块从每类首个文件起就按职责建目录，目录名用单数（如 `Model/`、`Service/`），不预建空目录。业务对象放在 `Model/`，REST 入参和出参放在 `Dto/`，数据库映射实体放在 `Entity/`，MQTT 载荷放在 `Message/`。对象转换放在所属模块的 `Mapper/`，普通字段优先复用映射组件。Service 调用本模块 `Validator/` 下的校验器检查请求参数。两端各设 `Communication/Mqtt/`，Edge 的 TCP 驱动放在 `Communication/Tcp/`，Backend 的实时推送放在 `Communication/SignalR/`。应用级配置类放在项目根目录的 `Config/`，通信和业务配置类放在所属模块的 `Config/`。Service 按实际业务职责拆分。多个 Service 需要按顺序协作时，由一个协调 Service 安排步骤。模块内可直接调用。接口放在所属模块的 `Interface/`，服务实现放在 `Service/`，不建 `Impl/` 或添加 `Impl` 后缀。跨模块只调用公开接口，多个独立消费者需要响应同一事实时再用事件。独立业务类各用一个同名文件。测试按业务链路组织，从输入验证到可观察的结果，无需逐个源文件配测试。Edge 机型测试放在 `tests/Edge.Tests/Machines/<机型>/`，测试类按机型和业务链路命名。让命名说明做什么，注释解释约束来源和误改后果。修改规则时同步更新相关注释。

**机械安全边界**：默认离线，不连接真实设备、生产库或消息代理，不下发、重发或复位。点位、身份、绑定、权限、模式、反馈新鲜度或占用不明时阻止新启动，保留授权停止、监测与故障处置路径。不得绕过联锁；普通软件停止不能替代独立安全系统或急停。断线、超时、取消等待不证明机械已停，保留未决状态和占用，先对账。

**失联处理**：人员与机械安全优先。Backend 与 Edge 失联时，仅允许 PLC 在现场批准的安全条件下独立完成已开始的当前动作，不派下一步。恢复通信不续作中断任务，剩余工作由中控人员核实安全后手动新建。涉及重连、队列或任务回执时先读[分类补传与任务核对](references/persistence/transactions.md#分类补传与任务核对)。

**虚构验收例**：站点 A 的 S1 与 D1 同仓，D2 异仓。T37/C42 后台已入队，D1 本机已写入，期望动作号 17，只见回显 16。阶段停在 `WrittenLocally`，PLC 是否接受仍未确认；不能断言 PLC 已执行或没收到。验证不重复启动、不向 D2 写入、不提前释放同仓占用；即使匹配回显也须另验机械完成条件。

## 按需读取，不要一次加载全部

- REST 入口与路由、认证和接口文档、健康检查、对象职责与继承、小工具与脚本、配置拆分：[工程组织](references/engineering/implementation.md)
- [C# 写法](references/languages/csharp/conventions.md) 集中维护编码风格与 Clean Code 规则，涵盖 Java 转 C#、命名（含 `Base` 前缀与不加 `Async` 后缀）、注释、异步、DI 注册与 Worker 作用域。需要自动检查时参考[可合并的 .editorconfig 示例](assets/editorconfig/.editorconfig.example)
- TCP 驱动与各机型的 PLC 协议（`Machines/<机型>/Protocol/`）：[设备接入](references/device-integration/drivers.md)
- 刮板机离线采集链路的完整 xUnit 示例，运行步骤见「设备接入」。整包复制 `assets/scraper-collection/`，包含 [Edge.csproj](assets/scraper-collection/src/Edge/Edge.csproj)、[ScraperMachine.cs](assets/scraper-collection/src/Edge/Machines/Scraper/ScraperMachine.cs)、[ScraperV1.cs](assets/scraper-collection/src/Edge/Machines/Scraper/Protocol/ScraperV1.cs)、[ScraperState.cs](assets/scraper-collection/src/Edge/Machines/Scraper/Model/ScraperState.cs)、[Edge.Tests.csproj](assets/scraper-collection/tests/Edge.Tests/Edge.Tests.csproj) 和 [ScraperCollectionTests.cs](assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperCollectionTests.cs)。
- TCP 断线重连沿用上述采集示例。见 [TcpConfig.cs](assets/scraper-collection/src/Edge/Config/TcpConfig.cs)、[TcpConnectionService.cs](assets/scraper-collection/src/Edge/Communication/Tcp/Service/TcpConnectionService.cs)、[测试配置](assets/scraper-collection/tests/Edge.Tests/appsettings.json) 和 [ScraperReconnectTests.cs](assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperReconnectTests.cs)。
- 使用 .NET Host 管理启停，独立初始化服务协调就绪检查。见 [EdgeInitializer.cs](assets/edge-factory/Startup/EdgeInitializer.cs) 和 [SimulatedLinks.cs](assets/edge-factory/Startup/SimulatedLinks.cs)。
- 多机型优先使用 Factory 校验选择、DI 创建实例。离线示例见上方「设备接入」，完整文件包括[EdgeConfig.cs](assets/edge-factory/Config/EdgeConfig.cs)、[EdgeFactory.csproj](assets/edge-factory/EdgeFactory.csproj)、[MachineFactory.cs](assets/edge-factory/Factory/MachineFactory.cs)、[DischargerMachine.cs](assets/edge-factory/Machines/Discharger/DischargerMachine.cs)、[IMachine.cs](assets/edge-factory/Machines/Interface/IMachine.cs)、[ScraperMachine.cs](assets/edge-factory/Machines/Scraper/ScraperMachine.cs)、[ShipLoaderMachine.cs](assets/edge-factory/Machines/ShipLoader/ShipLoaderMachine.cs)、[Program.cs](assets/edge-factory/Program.cs)、[appsettings.json](assets/edge-factory/appsettings.json)。
- 前端与 Unity 实时更新、订阅授权、快照衔接：[SignalR 推送](references/messaging/signalr.md)
- MQTT 消息映射、订阅、去重与回显匹配：[消息处理](references/messaging/receipts.md)
- 新项目 Backend 的 Service 通过所属模块的 `Repository/` 读写数据库，暂优先使用 SqlSugar，已有项目沿用现有 ORM。表结构 Code First、公共字段、AOP 时间维护、枚举存储、事务与恢复见[持久化](references/persistence/transactions.md)
- 断线按配置的固定间隔重连与等待日志、异常捕获与传递、命令关联、结构化日志与文本前三列对齐、日志分目录、按大小滚动与手动清理、抓帧：[可观测性](references/observability/events.md)
- 交付前按风险核对：[实现自检表](assets/checklists/delivery.md)

**交付格式**：按以下顺序简短回答，不额外创建报告。

- **结果**：用户能观察到的变化、改动范围、关键依据及版本；有控制行为时说明最后确认阶段和禁止动作。
- **验证**：先说明隔离与观察准备，再给可复制的命令（.NET 项目给出针对实际测试项目的 `dotnet test`）、观察位置与通过/停止标准。写明实际结果；未运行说明原因。模拟不等于实机。
- **后续**：仅在有未验证项或明确的加固需求时说明触发条件。
