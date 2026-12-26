# 让维护者知道去哪里改

先从一个成功用例倒推职责。例如“当前趟完成后只结算一次”：适配器读取回执，规则判断是否属于当前趟，用例协调事务，存储层保证只有一次提交。小功能用一个具名方法即可，跨调用需要保持一致的状态再封装成对象。

新项目默认在仓库根目录提供一个主解决方案文件，纳入 Backend、Edge 和各自的测试项目；`tool/` 不加入主解决方案。解决方案只是统一的开发与构建入口，各项目仍可单独构建，Backend 和 Edge 仍独立部署。

## 先找可复用组件，再决定写多少代码

1. 从这次要通过的输入输出样本出发，查项目已有实现、.NET 标准库、`.csproj` 和 `Directory.Packages.props`。已有合适能力时沿用，避免为同一用途再装一套库。
2. 查看 `NuGet.Config` 配置的可用源和团队组件目录。优先用组织维护的二方件，再评估第三方包。无权查看内部源时标注未核实，不能据此断定没有内部包。不要输出包源凭据。
3. 核对包来源、许可、维护和安全公告、目标框架及传递依赖。沿用项目版本管理方式，在实际使用的项目引用兼容版本。按部署条件验证还原、构建和最小行为测试，离线环境另核对包缓存或镜像。
4. 能通过已有扩展点解决的问题只补适配。确需自研时说明查过哪些组件、何处不满足要求、如何验证替代实现。例如复用 MQTT 客户端处理协议收发，自己维护项目的 Topic 与载荷约定。

**NuGet 包版本默认由各项目在自己的 `.csproj` 中声明**，不预先启用 `Directory.Packages.props` 集中管理。等项目出现多个共享依赖或实际版本不一致、升级协调成本明显时，再启用集中版本管理。`tool/` 仍独立于主项目，不加入这套构建配置。

## 小工具与脚本放在根目录 tool/

新项目把辅助小工具和脚本统一放在仓库根目录 `tool/`。它们用于数据分析、模拟 HTTP 接口、模拟 PLC 另一端连接等辅助工作，不是系统业务模块。工具可独立选择一个适合自身任务的轻量语言或运行方式，不要求引入到 C# 项目。

工具以 `.ps1`、`.py` 等简单脚本为主，按功能在 `tool/` 下建子目录分类，例如 `tool/analyze-export/`、`tool/mock-plc/`。每个功能目录里放完成该功能所需的脚本、辅助文件、配置和样本；一个功能可以包含多个文件，不要求压成单文件。不要求共享工具自带自动化测试或验证脚本，使用时手工运行并查看输出即可；作者愿意时也可以附带简单测试文件。不强制单独的说明文件、依赖清单或复杂结构，也不要为了方便给工具新建 C# 项目或解决方案。

需要第三方库或模块时，在对应功能目录内自带依赖清单，例如 Python 的 `requirements.txt` 或 PowerShell 的模块清单；只在该工具自己的独立环境中安装，不写入主项目的 `.csproj`，不要求全局预装。没有第三方依赖时不创建依赖清单。

工具连接的后端地址、PLC 地址等参数直接放在脚本顶部的配置区，修改时直接编辑脚本，不引入额外配置文件。脚本需要提交时，不把真实密码或 Token 写进仓库；包含这类敏感值的脚本作为本地临时脚本放在 `tool/local/`，不提交。

只把可复用、需要团队共享的工具提交到 Git。针对一次分析、一次性数据处理的临时脚本留在本地，不提交，统一放在 `tool/local/`；仓库根目录的 `.gitignore` 必须忽略 `tool/local/`。工具产生的分析结果、导出文件、日志、缓存和临时数据统一写入仓库根目录的 `tool/output/<功能名>/`，不再放回工具源码目录；仓库根目录的 `.gitignore` 必须忽略 `tool/output/`。两个目录按需创建，不预先提交。每次运行是覆盖固定文件还是按时间戳建子目录，由具体脚本自行决定，不统一规定。

**不得影响主项目构建。** `tool/` 不加入主解决方案，`src/` 和 `tests/` 不引用它，主项目也不通过 glob、`Directory.Build.props` 或构建脚本自动编译它。工具不引用正式项目代码，不复制业务规则到系统运行路径；需要读取或调用系统时，只使用导出文件、网络协议或公开接口。工具可以删除或损坏而主项目仍然能正常还原、构建、测试和发布。确有必须编译的独立工具需求时再单独评估，不把简单脚本包装成 C# 工程。

工具不随 Backend、Edge 一起部署，不进入依赖注入、启动流程或业务调用链。模拟工具默认在隔离环境、离线数据或虚构地址上工作，不连接真实设备或生产库，不绕过机械安全边界。

## 按业务链路组织测试

日常新增功能默认只为正常流程写测试，从业务入口验证到可观察的结果。已有回归用例继续运行，明确约定的异常行为、数据正确性和机械安全要求随功能一起验证。

遇到实际问题时，用最小离线样本复现，补一条修复前失败、修复后通过的回归用例，再复跑正常流程。例如发现中控台重连后漏显示报警，就在原报警链路中增加“离线期间发生报警，重连后仍能查到”的用例，无需给所有模块补一套断线测试。

例如用 `AlarmLifecycleTests.cs` 验证中控台能查到的报警记录。离线输入模拟 PLC 报文，经过 Edge 解码，用内存替身转交上报消息，经过 Backend 处理后调用报警查询接口。验证以下业务结果。

| 场景 | 预期结果 |
| --- | --- |
| 同一设备连续上报同一过热故障 | 只有一条未恢复记录，开始时间保持不变 |
| 通信中断后重连，尚未收到有效故障状态 | 原记录的恢复时间仍为空 |
| PLC 明确解除，随后同一故障再次发生 | 第一条记录补上恢复时间，第二条记录处于未恢复状态 |

无需为沿途的 Service、Mapper、Repository 分别建测试文件。若只拆分内部类，输入和业务结果不变，原测试应能继续通过。使用内存替身时，测试范围不包含真实 MQTT 传输。

### 测试数据库按项目需要选择

先确定这条链路要验证什么，再选用项目已有或容易维护的测试环境。

- 只验证报警从发生到恢复的业务逻辑时，可用内存中的存储替身或内存数据库。
- 验证实际 SQL、事务或并发去重时，使用与项目匹配的隔离测试库。例如两条相同报警并发写入 PostgreSQL，提交后查询应只有一条未恢复记录。内存替身通过不能证明数据库约束生效。
- 如需每次创建独立数据库且环境支持容器，可用 Testcontainers。已有测试库能满足隔离需求时，无需另加容器依赖。

运行前核对连接目标，禁止连接生产库。共享测试库时，每次使用独立的测试设备编号，清理仅限本次写入的数据。重复运行同一用例，结果应一致。

### 测试框架

团队约定新建 C# 项目默认使用 xUnit。已有项目沿用现有框架，包括在同一解决方案中新增机型测试的情况。例如已有 NUnit 测试时，直接用 NUnit 补用例，无需迁移或并装 xUnit。测试依赖只加到测试项目。

以新建的 `tests/Edge.Tests/` 为例，单个场景可用 `[Fact]`，同一规则覆盖多组输入时可用 `[Theory]` 配合 `[InlineData]`。从解决方案根目录运行 `dotnet test ./tests/Edge.Tests/Edge.Tests.csproj`，核对新增用例已被发现、执行且通过。其他项目按实际路径和已有测试命令验证。

## Backend 的 REST 入口

是否启用 HTTPS 不设统一默认，按现场部署要求决定；接口地址、端口和证书相关配置外置，不写死在代码里。

**Controller 放在所属业务模块的 `Controller/` 目录。** 新项目例如 `Backend/Device/Controller/DeviceController.cs`、`Backend/Task/Controller/TaskController.cs`。不在 Backend 根目录集中存放控制器。模块没有 HTTP 入口时不建空目录，已有项目沿用原有结构。

**Controller、Service 和 Repository 按职责拆分，不要求一一对应。** 例如 `DeviceController` 的管理、状态查询和历史查询接口可以分别调用 `DeviceService`、`DeviceStateService` 和 `DeviceHistoryService`。多个 Service 可以复用同一 Repository，一个 Service 也可以按需调用多个 Repository。只有同一请求需要按顺序协调多个 Service 时，才由协调 Service 组织流程，不在 Controller 中编排。新增历史查询时，检查现有入口和仓储能否复用，不为凑齐三层而新建类。

**自定义方法不加 `Async` 后缀，省略类名已说明的业务对象。** 例如 `DeviceController` 用 `Create`、`Update`、`Delete`、`GetDetail`、`GetList`、`BatchCreate`。Service 表达业务意图，如 `await deviceService.Create(request)`；Repository 表达存储操作，如 `await deviceRepository.Insert(entity)`。有歧义时保留对象名，如 `GetAlarmHistory`。核对实际路由，例如 `GetDetail` 仍映射到 `/api/v1/device/detail`。

**Controller 保持轻量。** 只负责路由、绑定请求、读取已认证的身份上下文、调用 Service 和返回 HTTP 响应。身份认证与未处理异常由中间件统一处理。Controller 不直接访问 Repository 或数据库，不编写业务判断、复杂对象转换或通信逻辑。默认不生成前端或 Unity 工程。

**不预建通用业务基类。** 不创建通用的 `BaseController`、`BaseService`、`BaseRepository` 封装增删改查或公共流程。框架和合适的二方件已经提供的能力直接复用；只有多个业务对象确实存在稳定的共同约束时，才建立具体的 `Base` 类，例如 `BaseEntity`。

**认证按启用的能力决定。** 只做采集、查询和展示的隔离内网项目可以先不引入登录认证；一旦开放控制、配置修改、数据写入或敏感数据查询，就必须能确认调用方身份并校验权限。新项目需要认证时采用 ASP.NET Core 自带的 JWT Bearer，REST 和 SignalR 使用同一身份体系；身份不明时不得放行控制类写操作。认证不能替代机械安全校验，权限通过只说明可以提交意图，不证明动作获准执行。

**接口文档所有环境默认生成并启用。** 新项目默认启用 OpenAPI 接口文档及 Swagger UI，并在所有环境可访问，不按开发、生产环境维护两套开关配置。现场有明确安全或合规要求时，再按要求关闭、加访问限制或脱敏。文档只描述和调用接口，不绕过认证、权限或控制校验；控制类接口仍须通过原有全部业务检查。

**默认提供一个简单的存活健康检查接口。** 新项目提供只读的 `GET /api/v1/system/health`，只返回 Backend 进程是否存活，例如 `{"status":"Healthy"}`。该接口不查数据库、MQTT、PLC 或现场设备，不执行控制动作；数据库或依赖就绪检查只有在项目明确需要时才增加。

例如创建设备时，Controller 将请求交给 `DeviceService`。Service 调用 `DeviceCreateValidator` 校验参数，核对业务权限，协调 Model 和 Repository；Model 判断自身状态，Repository 执行数据库操作。REST 与 MQTT 入口复用业务用例，不能只在 Controller 检查设备权限。离线验证时，用 Service 替身核对请求绑定和响应映射，再单独验证校验失败时 Service 不写库。

新接口依次写 `/api`、版本（`v1`、`v2`）、功能单数名（`device`、`task`）、小驼峰操作名。操作示例：`create`、`delete`、`update`、`detail`、`list`；批量用 `batchCreate`、`batchDelete`、`batchUpdate`。默认不加路径参数，确有必要时才追加到操作名之后。保留已有客户端契约。

### HTTP 方法与参数绑定

| 操作 | 示例请求 | 参数来源 |
|---|---|---|
| 详情、普通列表 | `GET /api/v1/device/detail?deviceId=D03`、`GET /api/v1/device/list` | Query，列表不要求设备编号 |
| 复杂条件查询 | `POST /api/v1/device/search` | JSON Body，传组合筛选条件，只读 |
| 创建、批量创建 | `POST /api/v1/device/create`、`POST /api/v1/device/batchCreate` | JSON Body，单项或批量创建参数 |
| 完整更新、批量完整更新 | `PUT /api/v1/device/update`、`PUT /api/v1/device/batchUpdate` | JSON Body，每项含目标编号及完整可写字段 |
| 单项删除 | `DELETE /api/v1/device/delete?deviceId=D03` | Query，不依赖 DELETE 请求体 |
| 批量删除 | `POST /api/v1/device/batchDelete` | JSON Body，例如 `{"deviceIds":["D03","D04"]}` |
| 机械控制 | `POST /api/v1/device/submitCommand` | JSON Body，明确目标、动作和契约要求的关联标识 |

PUT 不用于追加或触发动作。离线验证重复提交同一完整更新不会新增记录或触发控制。单项删除、批量删除分别验证 Query 和 Body 绑定，删除策略及引用检查仍由业务契约决定。单机命令缺少 `deviceId` 时拒绝，不得发布命令。

### 列表与分页共用 list

- `GET /api/v1/device/list`：不传分页参数，按普通列表查询。
- `GET /api/v1/device/list?pageindex=1&pagesize=20`：同一入口按页查询，不另建 `page` 路由。Query 名全小写，C# 属性为 `PageIndex`、`PageSize`。在请求边界用可空参数区分未传和显式传值，不靠默认整数值判断是否分页。

`pageindex` 从 1 开始。页码小于 1 或两项只传一项时返回 HTTP 400，不执行查询，也不退回普通列表。

分页与不分页共用同一响应类型。`data.total` 统计授权和筛选后、分页前的记录总数，`data.items` 始终为数组。未分页时可直接用返回列表的条数作为总数，不额外查库。

离线用按编号稳定排序的 21 台设备验证：不分页和 `pagesize=20` 的前两页均返回 `total: 21`，`items` 分别有 21、20、1 条。第 0 页被拒绝。筛选无匹配时两种模式都返回 `{"total":0,"items":[]}` 作为 `data`。

### 观测与命令示例

| 示例请求 | 后端行为 |
|---|---|
| `GET /api/v1/device/getState?deviceId=D03` | 读取授权范围内的当前快照，返回属性、单位、质量与采样时间。没有数据时明确缺测 |
| `GET /api/v1/device/getHistory?deviceId=D03&property=BoomExtension&from=...&to=...` | 校验设备权限和时间范围，调用[时序查询](../persistence/transactions.md)，不改变当前状态 |
| `POST /api/v1/device/submitCommand` | 转交命令用例校验授权、绑定、占用和业务条件。受理记录提交后可返回 202、命令号和查询地址，后续由[消息处理](../messaging/receipts.md)推进 |
| `GET /api/v1/command/detail?commandId=C42` | 核对访问权限，返回后端最后确认的阶段。进度变化通过 SignalR 推送 |

只做查询时不创建命令入口。离线测试用假发布器断言 GET 和 POST 查询均不发布命令，命令提交失败时不返回已受理。

## REST 响应统一封装一次

新项目在 HTTP 边界复用现有框架或二方件，统一将成功和失败的 JSON 响应映射成 `Result<T>`。例如查询成功返回 HTTP 200 和 `{"code":200,"message":"查询成功","data":{"deviceId":"D01"}}`；设备不存在返回 HTTP 404 和 `{"code":404,"message":"设备不存在","data":null}`。示例用 HTTP 数值作 `code`，已有业务码按契约保留。Service 已返回业务结果时直接映射，不嵌套 `Result<Result<T>>`。

参数错误、未认证、无权限、资源冲突和服务器内部错误分别保留 HTTP 400、401、403、409、500，不把错误改成 200，不向客户端暴露异常堆栈。204 不写响应体。离线测试同时检查实际状态码与响应体，命令受理返回 202 不代表机械完成。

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
     └─ PositionService 通过 MachineManager 更新内存并返回只读快照，历史按需保存
  2. 更新生效后，协调服务将快照映射为评估输入 → Dispatch.Interface.IDispatchEvaluation → DispatchService
      ├─ DispatchTask 判断自身是否处于可调度阶段
      ├─ DispatchService 结合任务要求和位置快照评估位置是否可用
     └─ DispatchService 协调保存评估结果
```

**Model 判断自身状态，Service 负责向外的业务。** 同一位置可以满足一个任务的时效要求，却不满足另一个任务。任务维护自身要求，`DispatchService` 读取位置快照并结合任务要求判断，不让任务主动查位置，也不让 `DevicePosition` 写死所有任务共用的阈值。若已提取纯计算规则 `PositionEligibility`，由 Service 调用，不另设业务入口。

离线验证：固定同一任务的状态，只改变位置快照的采样时间。任务自身的阶段判断应保持不变，Service 的评估结果应随快照是否过期而变化。未采纳的观测不触发调度评估。

### Backend 统一管理设备实例

在启动处用 `services.AddSingleton<MachineManager>();` 注册设备模块的管理器。设备编号在进程内唯一时，可用私有的 `ConcurrentDictionary<string, BaseMachine>` 管理不同机型；跨站重号时键必须包含站点。管理器不持有作用域内的 Repository，不向调用方暴露字典或可写设备对象。

Backend 初始化服务在启动阶段创建 DI 作用域，通过 `DeviceService` 和 Repository 读取全部设备台账，按登记机型创建实例并交给 `MachineManager`。初始化完成后再开放依赖设备集合的查询与消息处理，不等待所有设备上线。首次查询和首条上报只查找已有实例，不触发建机。

离线用含 20 台设备的台账替身启动 Backend，不输入遥测。列表应有 20 台，机型与台账一致，实时状态均为未知。只给 D1 输入一条来源匹配的新鲜有效观测，确认仅 D1 更新，实例总数仍为 20。

运行期间，`DeviceService.Create` 只通过 Repository 保存新增台账，不改 `MachineManager`。提示“台账已保存，重启 Backend 后生效”。沿用启动加载流程，不增加刷新接口或后台轮询。离线新增第 21 台设备，验证台账可查、运行实例仍为 20 个；模拟重启后实例为 21 个，新设备等待有效上报。

字典只保障集合操作，不保障对象内多个字段同时更新。采纳观测后，管理器按设备和版本替换完整的不可变快照，无需先写数据库。REST 和 SignalR 通过设备模块的公开查询接口读取同一来源。离线只更新 D1，检查两端读到相同版本、旧快照保持不变、D2 不受影响。

### 命令阶段示例

例如 Backend 的 `CommandProgress` 持有设备、命令、期望动作号和只读的当前阶段。调用者提交 `RecordLocalWrite()` 和 `ObserveAcceptance(...)` 等事实，由对象决定是否推进。若 Controller 和消息回调各自给 `Stage` 赋值，规则很容易分叉。测试直接给对象输入动作 17 的本机写入和回显 16，断言阶段仍为 `WrittenLocally`。

### 让不同业务对象遵守同一套规则

**默认用小型抽象基类。** 新建供继承的类型时默认声明为 `abstract`，不要求每个成员都抽象。只有所有子类必须提供、实现又不同的行为才声明为抽象成员。稳定的共同约束由基类统一执行，不为未来可能的差异预留 `virtual` 方法或 `protected` 字段。

例如，只有取料任务需要计算取料范围，就把 `CalculateReclaimRange()` 留在 `ReclaimTask`，不要在 `BaseMachineTask` 中声明它，再让堆料任务空实现。修改基类前列出受影响的子类和调用方；修改后逐类回归共同行为与各自的正向业务结果。

**自定义类默认只继承一层。** `ReclaimTask` 直接继承 `BaseMachineTask`。不要再从 `ReclaimTask` 派生不同取料策略的任务类；策略确需互换时，将计算交给独立组件。框架自身的继承层级不计入。

**基类与子类按职责放在一起。** Backend 和 Edge 新增同模块、同职责的类型时，基类用 `Base` 前缀，不另建 `Base/` 目录。例如 `Task/Model/BaseMachineTask.cs` 与 `Task/Model/ReclaimTask.cs` 并列，每个类独立成文件。已有项目沿用明确的目录约定。

这条原则不限于设备。以任务为例，`BaseMachineTask` 统一检查是否允许结束任务，子类只实现各自的业务判据。Service 通过基类的统一入口调用，不按任务类型重复分支。用相同入口测试两种子类：各自满足条件时能完成，共同前提不满足时都不能绕过检查。若只是共用计算方法，提取组件即可。

Edge 通过组合复用驱动，通过多态替换机型行为。避免把所有机型能力塞进共同基类，迫使不支持的机型留空实现。REST 的 DTO 和 MQTT 消息可以只放数据，简单无状态判断仍可用纯函数。

## 什么放在哪里

| 变化原因 | 首选归属 | 判断例子 |
|---|---|---|
| 只依赖输入 | 使用点旁的纯函数 | 字节序转换可共用；各机型“到位”的容差不同则各自维护 |
| 不变量或状态变化 | 业务规则、批次对象或每设备组件 | 一组步骤先验连续性；有版本的脉冲随连接创建和释放 |
| 访问外部资源 | 由用例注入的适配器 | 存储、时钟、发布器便于替换；纯类无需逐个配接口 |
| 多端必须一起遵守 | 轻量契约 | 主题、消息载荷、线码；不引用 ORM、驱动或宿主 |

新代码先归业务模块，再按职责分目录，目录名统一用单数。Backend 和 Edge 都从每类首个文件开始分类。例如新增刮板机状态与服务后，检查两个文件分别位于 `Edge/Machines/Scraper/Model/ScraperState.cs` 和 `Edge/Machines/Scraper/Service/ScraperStateService.cs`，避免直接放在机型根目录。应用级配置类放在项目根目录的 `Config/`，通信和业务配置类放在所属模块的 `Config/`。已有工程有明确目录约定时沿用该约定，不为套模板搬文件。

独立业务类一类一文件。测试文件按业务链路命名。在真实变化点留替换入口，例如新增机型注册处理器，而不是在每个调用点增加设备号分支。

### 同一条位置数据如何分目录

团队约定按用途区分类型。以 `Backend/Positions/` 收到设备 D1 的 12.3 米位置为例。

| 文件 | 职责与示例字段 |
|---|---|
| `Message/PositionTelemetryMessage.cs` | MQTT 载荷包含设备、位置、单位、质量、采样时间和序号 |
| `Model/DevicePosition.cs` | 判断是否接纳观测，维护最后可信位置及时间 |
| `Entity/PositionEntity.cs` | 映射数据库中的位置记录、主键和写入时间 |
| `Dto/QueryPositionRequest.cs` | 定义 REST 查询入参，例如设备编号 |
| `Dto/PositionResponse.cs` | 定义 REST 响应，例如最后可信位置、采样时间和当前质量 |

新建 REST DTO 放在所属模块的 `Dto/`。请求按「操作 + 对象 + `Request`」命名，如 `CreateDeviceRequest`、`UpdateDeviceRequest`、`QueryDeviceRequest`；响应以 `Response` 结尾，如 `DeviceResponse`。检查 Controller 签名时，应能从类型名分辨请求与响应，不用 `DeviceDto` 同时表示两者。已有公开类型不为统一命名单独改名。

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

普通字段优先复用项目已有映射能力或内部二方件，不按字段数量决定是否手写。二方件能直接完成转换时就调用现成方法，不逐字段抄写，也不为满足目录约定新建只转发调用的 Mapper。仅为组件无法表达的业务差异补代码。

新项目没有合适方案时，优先评估第三方 NuGet 包 [Riok.Mapperly](https://mapperly.riok.app/docs/getting-started/installation/)。在使用它的项目中声明映射方法，由源生成器在构建时生成实现。无需自行编写通用属性复制器。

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
| `ScraperStateService.cs` | 把解码后的观测交给机型对象，供周期上报读取完整快照 |
| `ScraperAlarmService.cs` | 转发机型协议解析出的 PLC 报警和解除信息，保留原始故障码 |
| `ScraperCommandService.cs` | 将已校验的请求交给机型用例，按已有契约上报命令进度 |

避免把三个流程都塞进 `ScraperService`，也无需为位置和速度各建一个 Service。离线验证时，固定同一组观测，只改报警通知的去重规则，检查状态快照和命令进度保持不变。

### 多个 Service 如何协作

只有周期上报需求时，ReportWorker 定时读取机型快照并调用现有发布器。无需再建一层只转发快照的 Service。

若已有独立报警需求，`ScraperService` 协调采集后的两个步骤。先由 `ScraperStateService` 将观测交给机型对象，再由 `ScraperAlarmService` 处理 PLC 上报的故障信号。机型的 `Protocol/` 遇到未识别的有效故障码时，保留原码并标注含义未知。缺失或无效的故障字段不能填成无故障。普通状态仍只在上报时刻发送。离线输入一帧含有效故障和缺测位置的数据，检查故障未被遗漏，也没有额外触发一次普通状态上报。

Backend 写报警历史时，用数据库唯一约束或事务保证同一设备的同一故障最多有一条未恢复记录。若协议区分独立部件，匹配条件也包含部件编号。重复上报无需更新次数或最后上报时间。重复解除时没有未恢复记录就跳过。

**报警历史查询示例。** 刮板机只需展示报警和查询起止时间，六个字段就够用。其他项目按实际需求增减。下表简写同一天的时间，落库时保留完整日期和时间。

| Id | MachineCode | AlarmCode | AlarmName | StartTime | EndTime |
| --- | --- | --- | --- | --- | --- |
| 1 | SC01 | E01 | 电机过热 | 10:00 | 10:10 |
| 2 | SC01 | E01 | 电机过热 | 10:15 | NULL |

在 Repository 中按设备查询历史，按开始时间倒序返回。查询未恢复记录时，在排序前加上 `AND EndTime IS NULL`，上例只返回第 2 条。断线时仍需结合通信质量标明当前状态未知。

```sql
SELECT Id, MachineCode, AlarmCode, AlarmName, StartTime, EndTime
FROM AlarmRecord
WHERE MachineCode = @machineCode
ORDER BY StartTime DESC, Id DESC
```

离线回放刮板机 01 从 10:00 起每秒一次的过热报警，共 600 次，中途重启 Backend。检查只有一条记录，开始时间仍为 10:00。10:10 收到 PLC 解除信号后，原记录的恢复时间为 10:10。10:15 再次报警时应有第二条记录，恢复时间为空。

中控台通过 REST 查询当前报警和历史记录，在线时接收 Backend 在数据库提交后发出的 SignalR 变化通知。无需确认接口、确认人或确认时间字段。离线模拟中控台在 10:05 断开、10:12 重连，期间 Backend 正常接收 PLC 数据。重连后查询当前报警应看不到这次过热，查询历史仍能看到 10:00 至 10:10 的记录，整个过程无需人工操作。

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

即使只有报警服务使用某个固定的内部报警分类标识，也放进 `ScraperAlarmConstant`。不要把三类常量集中到 `ScraperConstant.cs`，也不预建空类。检查新增报警分类时，状态和命令常量文件应保持不变。设备报警由 PLC 判定，Edge 和 Backend 不另配阈值来生成或解除报警。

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
| 先更新内存位置快照，再评估任务 | 由协调 Service 顺序调用两个接口，观测未生效时不触发评估 |
| 同一对象的状态改变，需要简单通知 | 有订阅需求时可用 C# `event`，明确何时取消订阅 |
| 位置更新后，统计和看板需要各自独立响应 | 按需评估进程内事件分发组件，验证重复订阅不会重复处理 |
| 实测发现消费速度跟不上，且允许异步处理 | 按需使用有界 `Channel<T>`，逐条顺序消费，队满时异步等待空位。同一队列的多个读取者会分摊消息，不能保证每个模块都收到每条更新 |
| Edge 把观测传到 Backend | 沿用 MQTT，Backend 内部按上述场景选择调用方式 |

离线输入一条有效位置和一条重复观测，确认任务只评估一次。已有协调 Service 负责评估时，不额外订阅同一变化重复触发。

### 消息积压时如何保持顺序

每条有序队列只启动一个消费循环。使用 `Channel<T>` 时，可用 `await foreach` 读取 `reader.ReadAllAsync(stoppingToken)`，在循环内 `await` 当前消息处理完成再取下一条。禁止把每条消息交给独立后台任务并发处理。监测积压数量和最旧消息的等待时长。周期轮询跳过的是尚未发起的采集，已经入队的消息仍逐条处理。进程内队列无法保证重启后找回尚未处理的消息。

**离线验证** 每 100 ms 依次放入观测 101、102、103，让 101 处理耗时 250 ms。检查 101 完成前没有启动 102，最终三条均按序处理。再放入迟到的 102，确认它经过校验且当前快照仍为 103。对回执队列重复投递同一条回执，确认两次均检查关联，业务只推进一次。

### 接收队列满时等待空位

实时观测和命令回执各自按序写入有界队列。使用队列的实例从外置 `appsettings.json` 读取统一容量，单位为每条队列可容纳的消息条数。10000 仅为示例，按项目的消息大小、积压量和可用内存选值。

```json
{
  "Queue": {
    "Capacity": 10000
  }
}
```

启动时将 `Queue` 节绑定到 `QueueConfig`，校验 `Capacity` 为正整数。各队列使用同一个配置值，分别创建一次。修改配置后重启实例。下例的 `queueConfig` 为已校验的配置，`message` 为当前消息，`stoppingToken` 来自宿主。

```csharp
var queue = Channel.CreateBounded<T>(new BoundedChannelOptions(queueConfig.Capacity)
{
    FullMode = BoundedChannelFullMode.Wait,
    SingleReader = true
});

// 在该队列的业务写入循环内逐条等待。
await queue.Writer.WriteAsync(message, stoppingToken);
```

写入成功后才标记已入队。不要忽略 `TryWrite` 返回的失败，也不要给每条消息另起任务排队。宿主取消或队列关闭时，未完成的写入不能算成功。记录积压与等待时长，持续积压时检查消费耗时和输入速率。

等待放在能独立暂停的业务路径上。即使使用 `await`，共享收包循环也会等到写入完成才继续读下一帧。联调时确认慢观测不会拖住回执、心跳或授权停止。新控制命令的发送队列沿用[满载拒绝规则](../messaging/receipts.md)。

**离线验证** 将 `Queue.Capacity` 设为 1，启动后向观测队列写入 A，先不读取。此时空的回执队列仍应能接收一条消息。发起 B 的写入，确认它尚未完成且心跳仍能处理。读出 A 后，B 的写入应完成，下一条读到 B。再模拟宿主在队满时取消，确认等待结束且未报告写入成功。

## 哪些工作需要独立 Worker

先看谁触发工作、是否有独立周期，以及慢操作会阻塞谁。Worker 触发 Service 执行业务，复用 .NET Host 的启停与取消机制。

| 场景 | 推荐执行方式 |
|---|---|
| PLC 周期轮询 | Edge 的 `AcquisitionWorker` 定时触发读取，复用 TCP 唯一接收循环。仅主动上报的设备无需额外轮询 |
| MQTT 周期状态上报 | Edge 的 `ReportWorker` 按上报周期读取最新只读快照，保留原采样时间和质量。每次发送完整快照，值不变也发送 |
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
| 普通实时快照上报 | 每个上报周期直接读一次完整快照，上一轮未结束时不并发补发，不建待发快照队列 |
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
| 使用队列的项目根目录下的 `Config/QueueConfig.cs` | 当前实例的 `appsettings.json` 中的 `Queue` 配置节 |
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
