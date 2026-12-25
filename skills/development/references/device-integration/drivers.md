# 按配置组合机型、PLC 协议与驱动

先确认台账与实际能力的交集，再按机型和协议版本装配模块。`Edge/Communication/Tcp/` 封装连接、通信库和原始读写，`Edge/Machines/<机型>/Protocol/` 封装 PLC 点表、字段换算和握手映射，`Machines` 封装机型行为。点表很小时，一个解码类即可，无需为每层新建项目。若新机型只能证明接收而旧机型能证明完成，先重新确认业务契约。未知型号仅开放诊断，不回退到默认写驱动。

默认一个 Backend 对接多个 Edge，每个实例绑定一台机器。分别配置边缘身份、设备、仓、连接、客户端凭据与本地目录。每实例独占读写循环、队列、等待表、计数器和缓存。切换写入者先隔离旧实例，不能靠不同客户端 ID 保证单写。

## 同一份 Edge 如何运行不同机型

部署同一个 Edge 发布包，每个实例使用自己的 `appsettings.json` 和对应机型的业务配置。启动时核验基础配置中的机型，再按映射读取专属文件，例如 `Scraper` 对应 `Config/ScraperConfig.json`。两份文件的修改都在重启并通过校验后生效。下面是虚构的基础配置片段，键值由项目约定。

```json
{
  "Edge": {
    "EdgeId": "E01",
    "DeviceId": "D01",
    "MachineType": "Scraper",
    "Protocol": "ScraperV1",
    "Driver": "SimulatorV1"
  }
}
```

| EdgeId / DeviceId | MachineType | Protocol / Driver | 负责解释观测的对象 | 离线验收样本 |
|---|---|---|---|---|
| E01 / D01 | Scraper | ScraperV1 / SimulatorV1 | ScraperMachine（刮板机） | 链速 0.8 m/s |
| E02 / D02 | Discharger | DischargerV1 / SimulatorV1 | DischargerMachine（抛料机） | 抛轮转速 600 rpm |
| E03 / D03 | ShipLoader | ShipLoaderV1 / SimulatorV1 | ShipLoaderMachine（装船机） | 臂架伸出长度 12.3 m |

1. 在 `Program.cs` 读取 `Edge` 配置节，绑定到强类型对象。校验必填项，对照独立台账核实实例、设备、机型、点表版本与驱动的允许组合。实例身份只用于绑定，禁止按设备编号猜机型。上述身份、绑定、机型、协议与驱动变动须重启并重新校验装配后生效，运行中不热切换目标。
2. 按 `Protocol` 选择点表及解码规则，按 `Driver` 选择底层通信实现，按 `MachineType` 选择业务对象。点表版本和 MQTT 消息版本独立演进。更换 PLC 字段布局但物理含义不变时，复用机型类与 MQTT 映射。
3. Worker 只协调采集和上报。不同机型通过共同的观测行为协作，机型独有能力留在各自模块。禁止在 Worker、MQTT 回调和 Backend 各写一份机型分支。未知机型、点表、驱动或绑定冲突要指出字段并拒绝装配相关业务，不默认选第一台机器。保留独立诊断、已有监测和授权停止路径。

### 用 Factory 选机型，用 DI 创建对象

新建多机型 Edge 时，`Program.cs` 登记机型名称和实现类，`Factory/MachineFactory.cs` 检查实例绑定并选择机型。.NET 依赖注入容器（DI）负责创建对象、传入构造参数和释放资源。只有单一固定实现且无需按配置选择时，启动处直接注册即可。

以 E01 为例，启动时在 [Program.cs](../../assets/edge-factory/Program.cs) 注册以下对应关系。注册时还没有创建三台机器。

```csharp
services.AddSingleton(config);
services.AddKeyedSingleton<IMachine, ScraperMachine>("Scraper");
services.AddKeyedSingleton<IMachine, DischargerMachine>("Discharger");
services.AddKeyedSingleton<IMachine, ShipLoaderMachine>("ShipLoader");
services.AddSingleton<MachineFactory>();
```

Host 启动时调用初始化服务的 `StartAsync`，由它执行 `factory.Create()`。[MachineFactory.cs](../../assets/edge-factory/Factory/MachineFactory.cs) 先核对独立台账，全部字段匹配后才执行下面这行代码。

```csharp
return services.GetRequiredKeyedService<IMachine>(config.MachineType);
```

配置值为 `Scraper` 时，容器找到 `ScraperMachine`，将已注册的 `EdgeConfig` 传入其构造函数。示例的单例范围是一个进程内的一台设备。只有工厂按名称解析机型。正式宿主复用现有容器，把选中的对象传给 Worker，不在服务注册或采集循环中另建容器。

**离线运行** 将 [示例项目](../../assets/edge-factory/EdgeFactory.csproj) 所在的 `assets/edge-factory/` 整个目录复制到技能包外的临时目录，进入副本后执行 `dotnet run`。使用完整 .NET 8 或 10 SDK，示例通过共享框架使用 DI，无需启动 Web 服务。输出应为 `E01 → D01 刮板机 (ScraperV1)`。

- 只将 [appsettings.json](../../assets/edge-factory/appsettings.json) 中的 `MachineType` 改成 `Discharger`，重新运行应提示 `Edge:MachineType 与台账不符`，退出码为 1。
- 再按表中 E02 行同时改对五项配置，重新运行应输出 `E02 → D02 抛料机 (DischargerV1)`。新增机型时补实现类、注册、台账和测试，工厂的通用核对逻辑保持不变。
### Host 如何管理启动和关闭

`Program.cs` 读取配置并注册 `services.AddHostedService<EdgeInitializer>();`。Host 调用 [EdgeInitializer.cs](../../assets/edge-factory/Startup/EdgeInitializer.cs) 的 `StartAsync` 和 `StopAsync`。示例只核对协议和驱动键，用 [SimulatedLinks.cs](../../assets/edge-factory/Startup/SimulatedLinks.cs) 模拟通信就绪状态。输出用于展示分支，不创建真实连接。

| 在示例副本中运行 | 预期行为 |
|---|---|
| `dotnet run` | 模拟采集和上报各一次，随后停止 |
| `dotnet run -- --mqtt-offline` | 保留本地模拟采集，跳过上报，随后停止 |
| `dotnet run -- --tcp-offline` | 保留诊断，跳过模拟采集与上报，随后停止 |

示例运行一轮后退出仅用于离线验收。正式项目遇到暂时断线时保持运行，按[持续等待和恢复日志](../observability/events.md)处理。按以下顺序组织，独立周期任务交给 Worker，通信收发由通信模块管理。用明确的就绪状态协调服务，不依赖注册先后或固定等待时长。

```text
启动 → 读取配置 → 注册依赖 → 核对台账并装配 → 初始化通信 → 按依赖开放任务
关闭 → 停止接收新任务 → 取消循环并等待在途工作退出 → 关闭连接 → 释放容器
重启 → 重新校验配置和身份 → 建立新会话 → 核对未决记录和新反馈 → 重新判断就绪
```

- 启动检查应有超时和取消路径。若启动中途抛错，初始化方负责清理已取得的资源，不能只依赖正常关闭回调。运行中失联要撤销相关就绪状态。连接恢复不代表业务数据已经刷新。
- 真实宿主使用 `await host.RunAsync();` 替换示例中连续的启动和停止调用。停止期间保留必要的监测和授权停止路径。未决命令保留最后证据和占用，重启不自动重发。

下面的离线片段演示采集和上报同周期时，每轮发送完整快照，需项目提供采集接口及协议实现。如果上报有独立周期，采集端只更新快照，由 ReportWorker 定期读取并发布，见[后台任务分工](../engineering/implementation.md)。

```csharp
// 轮询示例中，ReadAsync 通过连接的统一接收入口取得匹配帧。
var frame = await tcpService.ReadAsync(protocol.ReadPlan, cancellationToken);
var sample = protocol.Decode(frame);
var snapshot = machine.Observe(sample);
await publisher.PublishAsync(snapshot, cancellationToken);
```

同一观测入口允许不同业务规则。例如装船机对象维护臂架伸出长度的最后有效值，抛料机对象维护抛轮转速。对象只接受匹配本机与属性的观测，避免用一个含所有机型可空字段的大类。纯字节换算仍可用函数。

### 三种机型怎样复用代码

离线装配示例的 `IMachine` 只声明演示需要的 `Describe()`。实际采集流程需要统一处理观测时，再把语义一致的 `Observe` 能力加入接口。Worker 调用已装配的机型，具体属性由各机型解释。

| 实现 | 本机型维护的观测示例 | 单位 |
|---|---|---|
| `ScraperMachine` | 链速 | m/s |
| `DischargerMachine` | 抛轮转速 | rpm |
| `ShipLoaderMachine` | 臂架伸出长度 | m |

例如三种机型都按相同规则核对观测来源时，复用已有的绑定校验组件，通过构造函数传给需要它的机型。组件校验设备归属，各机型自行更新对应属性。若组件持有绑定信息，每个实例独立持有。避免在公共接口塞入臂架专属方法，迫使其他机型提供空实现。

离线分别输入上表三种样本，验证各自的数值和单位。再替换设备编号，检查三种机型均拒绝错目标观测且原快照不变。

### 离线调试如何选数据源

- **日常开发**用内存样本。验证业务规则时直接传入观测，验证解码时从模拟帧开始。两种方式都复用项目中的机型对象，无需启动 PLC、消息代理或数据库。
- **协议联调**优先选支持目标协议和点表的现成 PLC 模拟器，在隔离测试环境中让 Edge 通过正常 TCP 驱动只读采集。若模拟器不支持现场自定义报文，先回放固定帧并注明未覆盖的通信行为，无需自建整套模拟平台。
- **现场验证**留到设备就绪且获得授权后，由现场团队核对真实点位、倍率和采样时序。模拟通过只能说明已覆盖的样本符合预期。

**Edge 测试先按机型分目录，再按业务链路分测试类。** 在独立测试项目中沿用正式模块的机型名称。测试类和文件采用 `<机型><业务链路>Tests` 命名，机型专用样本和测试替身放在同一目录。只为项目实际涉及的机型和链路建文件。

```text
tests/Edge.Tests/
├── Edge.Tests.csproj
└── Machines/
    ├── Scraper/
    │   ├── ScraperCollectionTests.cs
    │   └── ScraperMock.cs             多个测试复用构造逻辑时再建
    ├── Discharger/
    │   └── DischargerCollectionTests.cs
    └── ShipLoader/
        └── ShipLoaderCollectionTests.cs
```

例如 `ScraperCollectionTests` 从模拟报文验证到链速快照。新增刮板机报警链路时，在同一目录增加 `ScraperAlarmTests.cs`。采集链路内部拆分解析类或服务时，无需跟着拆分测试文件。

`Edge.Tests` 引用 `Edge`，复用正式的协议解析和机型代码。不要在 `Edge` 下建 `Mock/` 或反向引用测试项目。上文的 `SimulatorV1` 仅用于独立教学示例。外部 PLC 模拟器联调仍使用正常 TCP 驱动。验收时单独发布 Edge，检查项目引用、编译输入和发布目录，确认没有引入测试程序集、模拟源码或样本文件。

**模拟数据的写法由项目决定。** 以方便维护和重复验证为准，不统一限定格式。例如下面的刮板机载荷可以在测试中直接写成 `byte[] payload = { 0x00, 0x50 };`，也可以从测试项目的 JSON 样本 `{"DeviceId":"D01","PayloadHex":"0050"}` 读取并用 `Convert.FromHexString` 还原。按需选用一种即可，避免将同一份数据在代码和文件里各维护一遍。无论样本来自哪里，都用下表的快照断言验证。

**只读回放示例。** 下表使用虚构的教学帧，供项目编写测试时参考。设备编号来自测试输入，载荷仅含一个大端无符号 16 位整数，每单位代表 0.01 m/s。沿用上表 E01 绑定 D01 的设置，依次执行以下步骤。

| 输入 | 处理 | 验收断言 |
| --- | --- | --- |
| D01，载荷 `00 50` | `ScraperV1` 解码得到 80，换算后交给 `ScraperMachine.Observe` | `GetSnapshot()` 返回 D01，链速 0.8 m/s，质量有效。记下版本号 |
| D02，载荷 `00 64` | 拒绝不属于本机的观测 | D01 链速仍为 0.8 m/s，版本号不变 |

这组断言用于采集测试。上面的 `edge-factory` 装配示例没有实现帧解码和快照更新。

### 运行刮板机采集链路测试

将 [测试项目](../../assets/scraper-collection/tests/Edge.Tests/Edge.Tests.csproj) 所在的 `assets/scraper-collection/` 整个目录复制到技能包外，进入副本根目录。使用 .NET 8 或 10 SDK，首次还原需要 NuGet 包源或缓存。

```sh
dotnet test ./tests/Edge.Tests/Edge.Tests.csproj
```

完整项目应通过五个测试，其中 [ScraperCollectionTests](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperCollectionTests.cs) 包含三个基础采集测试。测试直接构造载荷，通过 `Observe` 调用机型协议解码，最后读取快照。除上表两项外，另验 `00 00` 是有效零值，空载荷则表示缺测。示例只演示单线程内存采集，未覆盖 TCP 拆包、设备身份认证、并发读写或真实点表。

其他机型沿用同样的断言思路，按各自协议准备输入，不能套用刮板机倍率。下表为离线验收样本，只有刮板机提供完整代码。各实例先读有效值，再送入其他设备的观测，最后送入本机缺测样本。

| 实例 | 有效快照 | 错设备输入 | 本机缺测 |
| --- | --- | --- | --- |
| D01 刮板机 | 链速 0.8 m/s | D02 输入后值和版本不变 | 当前链速未知 |
| D02 抛料机 | 抛轮转速 600 rpm | D03 输入后值和版本不变 | 当前转速未知 |
| D03 装船机 | 臂架伸出 12.3 m | D01 输入后值和版本不变 | 当前伸出长度未知 |

同时运行三个实例时，每次只向一个实例提交观测，另两个实例的快照和版本均应保持不变。

### 典型异常示例：主动 TCP 断线后恢复采集

同一副本中可单独运行 [两个重连测试](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperReconnectTests.cs)。

```sh
dotnet test ./tests/Edge.Tests/Edge.Tests.csproj --filter FullyQualifiedName~ScraperReconnectTests
```

[连接服务](../../assets/scraper-collection/src/Edge/Communication/Tcp/Service/TcpConnectionService.cs) 负责重试、超时和等待日志。测试通过内存流和模拟建连委托代替套接字，不打开网络连接。[测试配置](../../assets/scraper-collection/tests/Edge.Tests/appsettings.json) 使用 1 秒重试间隔、1 秒日志周期和 3 秒单次连接超时，仅用于快速回放。正式项目按[断线等待约定](../observability/events.md)配置，已有驱动自带恢复时只保留一个重连入口。

1. 旧会话读到链速 0.8 m/s，下一帧仅收到 `FF` 就断开。关闭旧流并丢弃残帧，保留上次链速但标记为失效。
2. 首次立即重连。前两次模拟连接被拒绝，每次失败后等待固定间隔，第三次成功。等待期间独立输出进度，恢复日志只出现一次。两次失败是测试输入，服务没有次数上限。
3. 新连接建立时旧值仍失效。新会话读完 `00 64` 后链速更新为 1.0 m/s，采样版本从 1 变为 2。
4. 另一个测试在首次失败的延时期间取消，确认没有第二次尝试和恢复日志。

实际接入时由单个接收循环结束旧会话、标记失效并调用 `ReconnectAsync`。传入的驱动委托负责响应取消、校验设备身份、清理失败连接，调用方负责释放返回的新会话。示例只验证离线恢复逻辑，未验证真实握手、驱动超时或现场设备。

### 刮板机如何按职责拆分

离线工厂示例只展示机型选择。实际接入实时观测时，按下表组织 `Edge/Machines/Scraper/`。

| 文件 | 谁负责什么 |
|---|---|
| `ScraperMachine.cs` | 机型入口。核对观测归属，调用状态更新与规则判断，对外提供只读快照 |
| `Model/ScraperState.cs` | 保存位置、链速、质量和采样时间等实时值。只依赖自身字段的简单判断留在这里，例如是否有有效链速 |
| `Config/ScraperConfig.cs` | 定义机型专属参数，例如链速显示精度。启动时绑定校验，运行中不写入观测值 |
| `Rule/ScraperRunningRule.cs` | 运行状态判定涉及多项条件、需要独立测试时提取。接收状态快照和必要参数，返回判断结果，交由 Machine 统一更新状态 |

同一判断只维护一份。简单判断无需额外建 Rule 类。点表字段的偏移和倍率仍归 `Protocol/`。离线验证时只改显示精度，原始链速和运行判定应保持不变。单测复杂规则时直接传入快照，无需启动通信。

### 刮板机如何持有状态

- 启动时，`MachineFactory` 按已校验的绑定从 DI 容器取得本实例的单例 `ScraperMachine`。由它创建并私有持有 `Model/ScraperState.cs` 定义的状态。初始位置未知，不能默认成 0 米。
- 只通过 `Observe` 提交观测。更新时把同一版的位置、速度、质量、采样时间和版本号一起发布。读取时用 `GetSnapshot()` 取得一份不可变快照，再从这份快照读取所需字段。内部集合也要不可变或复制，避免调用方修改原状态。
- 后台采集、上报和报警共用已装配的机型对象。TCP 重连只更换通信会话。宿主关闭时由容器释放其创建的可释放服务，纯内存状态随对象结束，Worker 不自行销毁共享实例。

**离线验证** 两个消费者先读取 D01 的同一版本。提交新观测后，旧快照内容应保持不变，新快照应完整反映新版本。将 D02 的观测送到 D01 时，D01 的版本和值均不变。

**验证改动范围**

- 分别用表中三份配置和匹配样本运行同一发布包，断言每次只有对应对象收到观测，快照携带正确的设备、属性、单位和值。把 D02 样本送给 D01 时，D01 状态不变。
- 再加一台刮板机，只新增台账与独立实例配置。新增未支持的机型时，补机型类、启动处映射和样本测试。点表变化只改所属机型的 `Protocol/` 和样本测试，通信库变化改 `Communication/Tcp/`，上报语义变化再调整消息契约。
- 把 E01 的机型误填为已知的 `Discharger`，即使该类存在也必须因台账不匹配而拒绝。再测未知协议键及已知但不兼容的 `Scraper` + `ShipLoaderV1`，均不创建业务采集循环。

## 每个机型维护自己的 PLC 协议

例如配置键 `ScraperV1` 对应 `Edge/Machines/Scraper/Protocol/ScraperProtocolV1.cs`。同一机型新增不兼容的点表版本时，在该目录增加 `ScraperProtocolV2.cs`，同步更新启动映射。保留原有配置键，不让其他机型直接引用刮板机点表。

TCP 驱动负责连接和字节收发。协议实现将原始字段转换成带单位的观测，业务对象只接收观测。离线用两版不同字节序的样本表示同一位置，验证两版解码结果相同，TCP 驱动和业务判断无需增加版本分支。

## 先定义一个字段，再做换算

核对型号、版本、方向、偏移、位序、宽度、符号、端序、单位、倍率、舍入、量程、无效码、来源、时效和确认条件。控制位另核对电平或脉冲、复位方和重复语义。

虚构样本：上行位置字段为两字节大端无符号数，每计数 0.1 m，`FFFF` 无效。先验完整帧，再把这一字段切给解码器；调用者仍要验证现场量程与质量。

```csharp
public static class PositionCodec
{
    public static decimal? DecodeMeasuredPositionM(System.ReadOnlySpan<byte> field)
    {
        if (field.Length != 2)
        {
            return null;
        }

        ushort raw = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(field);
        // 零米是有效位置，只有协议保留码表示此字段不可用。
        return raw == ushort.MaxValue ? null : raw / 10m;
    }
}
```

对照独立字节样本：`00 7B` → 12.3 m，`00 00` → 0 m，`FF FF` 或少一字节 → 缺测，外围分别记录原因。仅做往返测试可能让两端一起写错。下行在对应机型的协议实现内只缩放一次，12.34 m 未约定舍入时拒绝，不能截断或夹值。

## Edge 与 PLC 的双向 TCP

先从协议确认建连方、帧边界、请求应答和主动上报能力。机型决定业务行为，TCP 客户端或服务端角色由连接配置决定。每个连接只设一个读循环，避免命令处理器与采集任务争读同一字节流。

- **下行**。MQTT 适配器将已验证的消息交给机型用例。机型对象核对能力和状态，Protocol 按版本编码，Driver 负责 TCP 写入。只在本机写入完成后报告该阶段，不从发送成功推断 PLC 接受。
- **上行**。Driver 收到字节后按 Protocol 的帧规则提取完整帧。将独立观测交给机型对象，按[消息映射](../messaging/receipts.md)发布。应答须按本机、会话和协议关联字段匹配原请求，不把下一帧直接当作该命令的应答。仅支持轮询时由采集用例发起读请求，复用同一个接收入口。
- **离线验证**。把一条主动上报帧拆成两段，第二段后紧跟一条应答。首段不产生业务事件，后续应各解析一次。若协议没有可靠关联字段，先确认允许的在途请求数，不能猜测反馈归属。

### TCP 模块的统一入口

其他模块只通过 `Edge/Communication/Tcp/Interface/ITcpService.cs` 调用 TCP 能力。Edge 启动时绑定 `Service/TcpService.cs`，离线测试由 `Edge.Tests` 注入实现同一契约的测试替身。业务调用方不直接依赖内部服务或底层连接。

- `TcpService` 协调连接、收发和可选心跳。轮询用的 `ReadAsync` 等待统一接收循环分发匹配帧，不另开读循环。主动上报也从该循环分发。
- `SendAsync` 将已编码的报文交给发送服务。写入成功只证明本机写入。点表编解码仍归机型的 `Protocol/`。
- 离线替换 `ITcpService`，验证同一采集流程可使用样本帧，无需启动真实连接。检查调用方没有直接注入 `TcpSendService` 或 `TcpReceiveService`。

### 一个会话如何分工

在 `Edge/Communication/Tcp/Service/` 按职责拆分服务。每个连接只由连接服务管理，其他服务使用它提供的同一会话。拆分类不要求每个类都启动独立 Worker。

| 文件 | 职责 |
|---|---|
| `TcpConnectionService.cs` | 按协议角色建连或接受连接，分配会话标识，管理断开和重连。旧会话退出后再启用新会话。 |
| `TcpReceiveService.cs` | 独占读循环，按机型协议提供的帧边界组帧，将完整帧连同会话标识交给协议处理。 |
| `TcpSendService.cs` | 同一会话的发送请求统一排队或串行写入，防止并发报文字节交错。拒绝旧会话的待发送请求。 |
| `TcpHeartbeatService.cs` | 仅在协议定义应用层心跳时按约定检测，主动心跳复用发送入口，反馈由统一接收入口转交。心跳格式由机型协议定义。 |

断线时停止旧会话的收发和心跳，丢弃残帧，保留未决命令的最后证据供核对。重连不自动重发未确认命令。心跳超时仅说明未按时取得心跳反馈，不能推断机械已停。

**离线验证** 用模拟字节流并发提交轮询帧和协议允许的心跳帧，检查写出的帧没有交错且仅一个读循环处理反馈。断开后换新会话，确认旧队列没有写入新连接。换成无心跳协议，确认没有额外心跳流量。

## 连接生命周期

- TCP 按长度上限组帧，处理分包、粘包，断线丢弃残帧；检查版本、长度和规定校验。预期坏帧限频记日志并跳过，不抛异常中断循环；下一帧仍可处理。按来源时间、接收时间、会话、序号与质量过滤旧数据。心跳不刷新位置，局部坏测量不抹掉同帧独立有效故障。
- 只有协议明确允许时才管理脉冲。写入快照 v1 后若又登记 v2，本次成功只能清理 v1；过期转待核对，不能补发或视作停止成功。
- 离线并行跑 D1、D2：D1 重连不清 D2 等待表，错目标零写入；重放断线前半帧与新会话后半帧不能拼出有效反馈。
