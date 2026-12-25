# 工业 IoT Skills 设计待办

这里持续记录值得写进技能包的设计问题。每项只跟踪一个可核验的结果。新想法可以先追加到文末，讨论清楚后移到对应主题。

- `[ ]` 表示待讨论、进行中或只完成了一部分。
- `[x]` 表示已有可查的设计结论。勾选时在该行或所在小节附上文档、示例或测试链接。
- 完成项保留原位。涉及现场行为时，另行记录现场验证范围。

## 1. Service 与业务对象

以“收到位置观测后，重新评估待调度任务”为例，沿调用顺序回答下面的问题。

- [x] 统一新项目目录大小写。仓库级目录用小写，C# 项目目录及内部源码目录用 PascalCase。见[C# 命名规范](skills/development/references/languages/csharp/conventions.md)。
- [x] 确定 Backend 业务模块和 Edge 机型模块的目录规则。职责目录用单数（如 `Model/`、`Service/`），即使只有一个文件也建目录，不预建空目录。见[模块目录](skills/architecture/references/system-design/boundaries.md)。
- [x] 画出 MQTT 回调、Service、设备对象和存储的调用顺序。见[位置更新流程](skills/development/references/engineering/implementation.md)。
- [x] 按业务职责拆分 Service。只上报状态时用一个 Service，独立处理报警时再增加报警 Service。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 业务 Model 负责自身判断和状态更新，Service 协调流程与外部读写。见[位置更新与调度判断](skills/development/references/engineering/implementation.md)。
- [x] 多个 Service 按顺序协作时由一个 Service 统一协调，跨模块查询直接调用公开契约。见[位置调度的循环依赖对照](skills/architecture/references/system-design/principles.md)和[刮板机示例](skills/development/references/engineering/implementation.md)。
- [x] 按需创建接口。调用方需要切换实现或离线测试需要替身时，给实际被替换的对象定义接口。见[工程组织](skills/development/references/engineering/implementation.md)。

## 2. 代码组织与公共能力

以下已完成项见[工程组织](skills/development/references/engineering/implementation.md)和[模块目录](skills/architecture/references/system-design/boundaries.md)。

- [x] 约定通用工具归本端根目录 `Utils/`，一个工具一个文件，业务规则留在所属模块。
- [x] 明确 `LogUtils.cs`、业务模块和宿主分别负责日志辅助、事件记录和输出。
- [x] 服务接口和实现分别放在 `Interface/` 与 `Service/`，如 `IMqttService.cs` 和 `MqttService.cs`，不使用 `Impl` 目录或后缀。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 模块接口统一放在 `Interface/`。进程内调用的结果放在 `Model/`，枚举放在 `Enum/`，事件放在 `Event/`。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 每个枚举单独使用同名文件，保留业务前缀。内部枚举放在 `Enum/`，跨模块公开的枚举放在提供方的 `Enum/`。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 业务常量按职责拆分到模块的 `Constant/`，类名保留模块前缀。可调参数、协议线码和枚举随各自归属维护。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 优先复用已有能力。围绕单个类型的通用扩展放在 `Extension/`，多个对等输入的通用计算放在 `Utils/`。见[报文示例](skills/development/references/engineering/implementation.md)。
- [x] 将业务对象、REST 入参出参和数据库映射实体分别放在 `Model/`、`Dto/` 和 `Entity/`。见[位置示例](skills/development/references/engineering/implementation.md)。
- [x] MQTT 载荷独立放在所属业务模块的 `Message/`。见[MQTT 消息映射](skills/development/references/messaging/receipts.md)。
- [x] 通用能力先复用已有实现和标准库，优先选内部二方件，再评估第三方 NuGet 包。自研仅补缺口。见[组件选型](skills/architecture/references/system-design/principles.md)。
- [x] 保留模块的 `Mapper/`，普通字段优先复用现有映射组件，无合适方案时评估 Mapperly。见[位置转换示例](skills/development/references/engineering/implementation.md)。
- [x] 请求参数校验独立放在模块的 `Validator/`，Service 按操作调用。见[校验示例](skills/development/references/engineering/implementation.md)。
- [x] 按场景选择 Service 返回方式。成功查询直接返回数据，缺测用可空值和质量，业务拒绝用 Result，系统故障用异常。见[返回方式与验证](skills/development/references/engineering/implementation.md)。
- [x] 局部处理恢复与回滚，未处理异常交给对应入口，完整错误只记录一次。见[异常处理与验证](skills/development/references/observability/events.md)。
- [x] 日志结构化记录、文本输出。时间带方括号，模块后显示来源类名，日常日志省略方法名和行号，仅时间、等级、模块对齐，类名和业务字段按原长输出。见[日志格式示例](skills/development/references/observability/events.md)。
- [x] 日志写入各实例的 `logs/<模块>/`，文件名以创建年月日时分秒结尾，按大小滚动并防止同秒覆盖。见[日志落盘规范](skills/development/references/observability/events.md)。
- [x] 普通日志由现场人员手动清理，关闭按时间、数量和总大小自动删除或覆盖的策略。见[日志落盘规范](skills/development/references/observability/events.md)。
- [x] 只记录事件相关编号，普通任务行只带 TaskId。按 CommandId 串联两端日志，见[C42 查询、脱敏和保留示例](skills/development/references/observability/events.md)。
- [x] 新项目 Backend 暂以 SqlSugar 为首选 ORM，已有项目沿用原方案。见[数据库访问与验证](skills/development/references/persistence/transactions.md)。
- [x] 数据库读写统一走业务模块的 `Repository/`，包括简单查询。Service 划定多步事务范围。见[查询与回滚示例](skills/development/references/persistence/transactions.md)。

## 3. 配置与启动

- [x] 基础配置集中在实例的 `appsettings.json`，机型业务配置独立存放，需追溯的任务参数归数据库。见[配置来源](skills/architecture/references/cloud-edge/ownership.md)。
- [x] 应用级配置类放在项目根目录的 `Config/`，通信和业务配置类放在所属模块的 `Config/`。类名统一使用 `Config` 后缀。见[配置类与配置来源](skills/development/references/engineering/implementation.md)。
- [x] 按启用能力区分启动必填项与可选项，明确默认值及校验失败后的处理。见[配置校验](skills/development/references/engineering/implementation.md)。
- [x] 明确 Edge 启动时按台账核对设备、机型、协议和驱动，运行中不热切换目标。见[机型装配](skills/development/references/device-integration/drivers.md)。
- [x] 现场配置外置，升级保留实例文件。见[配置发布与升级](skills/development/references/engineering/implementation.md)。
- [x] 所有配置文件修改都在重启受影响实例并通过校验后生效。见[生效条件](skills/architecture/references/cloud-edge/ownership.md)和[离线验证](skills/development/references/engineering/implementation.md)。
- [x] 多机型由 Factory 校验并选择，DI 创建对象。见[装配步骤](skills/development/references/device-integration/drivers.md)和[离线示例](skills/development/assets/edge-factory/Program.cs)。
- [x] 按职责选择 Singleton、Scoped 和 Transient，明确会话与数据库上下文的释放责任。见[注册和 Worker 作用域示例](skills/development/references/languages/csharp/conventions.md)。
- [x] .NET Host 管理启停，独立初始化服务协调装配与就绪检查。见[启动、部分失败与恢复顺序](skills/development/references/device-integration/drivers.md)和[离线示例](skills/development/assets/edge-factory/Startup/EdgeInitializer.cs)。

## 4. Worker 与模块协作

- [x] 通信模块统一归入各端的 `Communication/`。两端使用 Mqtt，Edge 增设 Tcp，Backend 增设 SignalR。机型协议仍由各机型维护。见[系统设计](skills/architecture/references/system-design/boundaries.md)。

- [x] Backend 和 Edge 的 MQTT 模块统一通过 `IMqttService` 对外，`MqttService` 协调连接、发布和订阅。见[MQTT 模块分工](skills/development/references/messaging/receipts.md)。
- [x] TCP 对外统一使用 `Interface/ITcpService.cs`，由 `Service/TcpService.cs` 协调内部服务。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] TCP 按连接、接收、发送和可选心跳拆分 Service，共用一个会话和唯一读循环。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] 按任务性质划分 Worker。周期采集、上报和归档按需独立运行，接收与心跳归通信模块，状态变化按需通知。见[后台任务分工](skills/development/references/engineering/implementation.md)。
- [x] 暂定按业务选择跳过、合并、排队或延后执行。见[Worker 调度策略](skills/development/references/engineering/implementation.md)。
- [ ] 结合具体项目的执行耗时、数据时效和积压情况，复核暂定调度策略。
- [x] MQTT 和主动 TCP 在 `appsettings.json` 中分别配置固定重连间隔，等待日志独立计时，修改后重启生效。见[配置示例](skills/development/references/observability/events.md)。
- [x] 暂时断线时保持运行，依赖任务持续等待并周期记录进度，恢复后继续，宿主关闭时取消。见[异常隔离与等待日志](skills/development/references/observability/events.md)。
- [x] 确定跨模块调用规范。通过公开接口提供能力，Service 协调步骤，按需用 Event 通知独立消费者。内部常量和枚举留在所属模块。见[架构示例](skills/architecture/references/system-design/principles.md)和[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 默认直接调用接口或由 Service 协调，事件和 Channel 按需引入，跨端沿用 MQTT。见[位置更新示例](skills/development/references/engineering/implementation.md)。
- [x] 同一队列内所有消息按入队顺序逐条处理，积压时不跳过、不合并，保留时效与去重校验。见[异步消费示例](skills/development/references/engineering/implementation.md)。
- [x] 在外置 `appsettings.json` 中用 `Queue.Capacity` 统一设置每条消费队列的容量，修改后重启生效。见[容量配置示例](skills/development/references/engineering/implementation.md)。
- [x] 实时观测和命令回执的消费队列满时，写入方异步等待空位，保持心跳和关键通信可用。见[队满处理示例](skills/development/references/engineering/implementation.md)。
- [ ] 验证多个消费者同时读取状态时能拿到同一版本的完整快照。

## 5. 设备建模与实时状态

- [x] 各机型在 `Edge/Machines/<机型>/Protocol/` 内维护 PLC 点表和编解码，TCP 驱动独立管理连接与收发。见[机型协议](skills/development/references/device-integration/drivers.md)。

- [x] 每个 Edge 实例由 Machine 私有持有本机实时状态，消费者只读取快照。见[刮板机状态与生命周期](skills/development/references/device-integration/drivers.md)。
- [x] 机型入口、实时状态和配置分开维护，复杂判断按需独立成 Rule。见[刮板机职责划分](skills/development/references/device-integration/drivers.md)。
- [x] 多机型默认采用接口与组合。公共能力由 IMachine 声明，通用逻辑通过组件复用，专属行为留在各机型。见[三种机型示例](skills/development/references/device-integration/drivers.md)。
- [x] 区分连接状态、最后可信位置和调度可用性，明确各自的维护者。见[状态归属](skills/architecture/references/system-design/boundaries.md)。
- [x] Edge 和 Backend 用内存快照，PostgreSQL 保存最后可信状态，TimescaleDB 保存历史。重启后等待有效新观测。见[存储与恢复验证](skills/development/references/persistence/transactions.md)。
- [x] 优先复用现有组件和二方件，避免重复封装。默认不加 Redis，新增中间件前评估需求和运维成本。见[组件选型](skills/architecture/references/system-design/principles.md)。
- [x] 断线默认保留最后可信值和原采样时间并标明失效，允许按现场与属性调整展示。见[断线、重连、乱序和缺测验收样本](skills/architecture/references/digital-twin/synchronization.md)。
- [x] 普通设备状态按配置周期全量上报，数值不变也发送，不做差量比对。重复采样标识不重复触发业务，质量随快照传递。见[三周期样例](skills/development/references/messaging/receipts.md)。

## 6. 任务、调度与报警

- [x] 新项目默认采集、查询和展示，远程控制与自动调度按项目需求分别启用。见[系统设计](skills/architecture/references/system-design/boundaries.md)。
- [ ] 用一个模拟装船任务说明谁创建任务、如何拆分步骤、每步由什么证据确认完成。
- [ ] 绘制任务状态转换表，覆盖暂停、取消、失败和待核对，标出允许修改状态的入口。
- [ ] 并列展示业务任务、命令阶段与机械实际状态，说明三者何时可以独立变化。
- [ ] 设计多机协同时共享资源的占用与释放条件，覆盖同仓任务冲突。
- [x] 补充 [T37/C42 重启恢复用例](skills/development/references/persistence/transactions.md)。D1 等待动作 17 只见回显 16 时保留 `WrittenLocally` 和占用，不自动重发或改派 D2。
- [x] 设备报警由 PLC 产生和解除，Edge 解析上报，Backend 记录展示。断线不解除报警。见[系统设计](skills/architecture/references/system-design/boundaries.md)和[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 同一设备的同一故障持续上报只记一条，PLC 解除后补填恢复时间，再次发生时新增。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 报警无需人工确认。Backend 落库并通过 SignalR 推送变化，中控台通过 REST 查询，中控同事直接通知现场技术人员处理。见[系统设计](skills/architecture/references/system-design/boundaries.md)。
- [x] 报警字段按需精简。用六个字段演示报警发生、恢复和再次发生，查询历史与未恢复记录。见[工程组织](skills/development/references/engineering/implementation.md)。

## 7. 离线模拟与调试

- [x] 按业务链路组织测试，从输入验证到可观察的结果，不要求每个源文件配一个测试文件。见[报警链路示例](skills/development/references/engineering/implementation.md)。
- [x] 日常新增功能默认测正常流程，发现问题后补对应的回归用例。已有回归和契约、数据正确性、机械安全要求的检查继续执行。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 新建 C# 项目默认使用 xUnit，已有项目沿用现有测试框架，避免并装或迁移。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 业务链路测试按验证目标和项目环境选择存储方案，内存替身、内存数据库、隔离测试库或临时容器均按需使用。见[工程组织](skills/development/references/engineering/implementation.md)。
- [x] 日常开发用模拟数据，协议联调优先用现成 PLC 模拟器，设备就绪并获授权后再做现场验证。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] Edge 测试先按机型分目录，再按业务链路划分测试类，如 `Machines/Scraper/ScraperCollectionTests.cs`。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] 模拟数据和测试替身放在独立的 `tests/Edge.Tests/` 项目，机型样本按 `Machines/<机型>/` 组织，正式 Edge 不引用测试项目。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] 模拟数据的写法按项目需要决定，可直接用 C# 构造或从文件读取，无需重复维护同一样本。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] 整理刮板机只读回放示例，从模拟帧到当前快照，检查链速换算和错设备输入。见[设备接入](skills/development/references/device-integration/drivers.md)。
- [x] 只为刮板机提供一套完整的[采集链路 xUnit 示例](skills/development/assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperCollectionTests.cs)，其他机型参考其结构和[验收样本](skills/development/references/device-integration/drivers.md)。
- [ ] 为三种机型分别准备有效、缺测和错设备样本，验证实例之间状态隔离。
- [x] 用刮板机 TCP 断线重连演示固定间隔重试、等待日志、丢弃残帧、新鲜数据恢复和取消等待。见[离线示例](skills/development/assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperReconnectTests.cs)。
- [x] 重启后按数据类型恢复。实时状态等 PLC 新观测，历史按需查库，未完成任务与未确认命令分别核对。见[系统设计](skills/architecture/references/system-design/boundaries.md)。
- [x] 整理迟到回执、重复投递与再次重启的[离线回放步骤和验收条件](skills/development/references/persistence/transactions.md)，标明验证局限。

## 8. 新 Skill 规划 · C# 编码风格与 Clean Code

暂名 `csharp-style`。目标是让熟悉 Java 的开发者能读懂、写出并检查风格一致的 C# 代码。按下面的顺序逐项讨论，规则配上适用场景、推荐写法、反例、例外和检查方法。

### 8.1 确定范围和参考依据

- [x] 盘点现有基础。开发技能已有 [C# 写法](skills/development/references/languages/csharp/conventions.md) 和 [.editorconfig 示例](skills/development/assets/editorconfig/.editorconfig.example)，覆盖基础命名、注释、缩进和部分命名检查。
- [ ] 划清职责。用“统一命名并简化条件”“新增采集业务”“只读评审能否放行”三个请求区分新 Skill、development 和 quality，明确现有规范的维护位置。
- [ ] 以 [Microsoft 常用 C# 约定](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions) 为起点，区分语言要求、社区惯例和团队偏好。说明接手旧项目时如何沿用现有规则。

### 8.2 Coding Style · 同一段代码怎么写

- [ ] 制作 Java 与 C# 命名对照表，覆盖类、接口、方法、属性、私有字段、常量、布尔值、异步方法和 MQTT、PLC 等缩写。
- [ ] 确定文件排版规则，覆盖 `using` 顺序、命名空间、成员排列、缩进、大括号、空行和长参数换行。
- [ ] 用设备状态示例比较 Java 的 getter/setter 与 C# 属性，说明何时选用 `get`、`private set`、`init` 和 `record`。
- [ ] 用同一段采集代码对照 `var` 与显式类型、LINQ 与循环、表达式体与普通方法，标出影响可读性的取舍。

### 8.3 Clean Code · 让维护者读懂业务

- [ ] 用刮板机采集流程演示如何给方法划分职责、简化参数和嵌套判断，说明何时保留简单代码，避免过度拆分。
- [ ] 用链速示例区分缺测、真实零值和过期值，统一单位、可空类型、返回值与异常的表达。
- [ ] 用 TCP 重连示例检查异步命名、取消传递、资源释放和重复日志，给出保留原行为的重构前后对照。
- [ ] 约定 XML 文档与行内注释的用途，用点表倍率解释哪些约束值得记录，哪些注释只是在重复代码。
- [ ] 为重构示例补业务链路回归测试，验证原有 JSON 字段、数据库映射、协议值和可观察结果保持兼容。

### 8.4 自动检查与交付

- [ ] 整理规则清单，分别注明哪些由格式化工具处理、哪些由 [.NET 分析器](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/) 检查、哪些需要人工判断。
- [ ] 基于现有模板提供可合并的 `.editorconfig`，先用 SDK 自带能力。用正反样例验证提示、警告和构建错误的实际效果。
- [ ] 在示例副本验证 [dotnet format](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-format) 的本地修复与 CI 检查。用 `--verify-no-changes` 检查格式，另跑构建和测试，避免旧项目首次接入就产生全库改动。
- [ ] 打包独立技能，更新入口索引、README、安装脚本、包测试与路由验收。验证单独安装后仍能使用示例和检查清单。

## 新想法收集区

<!-- 在下方追加，示例格式为「- [ ] 在什么场景下，需要决定或验证什么」。 -->
