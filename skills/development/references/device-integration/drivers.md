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

下面是启动装配和一次只读采集的 C# 片段。类型由项目提供，`options` 已通过上述校验，`sample` 来自绑定设备。启动代码只执行一次。

```csharp
ITcpService tcpService = drivers.Create(options.Driver, options.DeviceId);
var protocol = protocols.Create(options.Protocol);
IMachine machine = options.MachineType switch
{
    "Scraper" => new ScraperMachine(options.DeviceId),
    "Discharger" => new DischargerMachine(options.DeviceId),
    "ShipLoader" => new ShipLoaderMachine(options.DeviceId),
    _ => throw new InvalidOperationException("未知 Edge:MachineType")
};

// 将已装配的 tcpService、protocol 和 machine 注入 Worker。以下是每轮采集的主体。
// 轮询示例中，ReadAsync 通过连接的统一接收入口取得匹配帧。
var frame = await tcpService.ReadAsync(protocol.ReadPlan, cancellationToken);
var sample = protocol.Decode(frame);
var snapshot = machine.Observe(sample);
await publisher.PublishAsync(snapshot, cancellationToken);
```

同一观测入口允许不同业务规则。例如装船机对象维护臂架伸出长度的最后有效值，抛料机对象维护抛轮转速。对象只接受匹配本机与属性的观测，避免用一个含所有机型可空字段的大类。纯字节换算仍可用函数。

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

其他模块只通过 `Edge/Communication/Tcp/Interface/ITcpService.cs` 调用 TCP 能力。启动时为实例绑定 `Service/TcpService.cs` 或实现同一契约的离线模拟器。业务调用方不直接依赖内部服务或底层连接。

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
