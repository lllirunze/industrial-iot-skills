# Backend 与 Edge 的双向通信和存储

默认只交付两个应用。前端和 Unity 是外部调用方，PLC、MQTT Broker 和数据库是对接对象。图中箭头表示数据流，TCP 建连方和报文时序以现场协议为准。

```mermaid
flowchart LR
    C[前端 / Unity] -->|REST 提交与查询| B[Backend]
    B -->|REST 受理结果 / 快照 / 历史| C
    B -->|SignalR 状态变化 / 命令进度| C
    B -->|commands| Q[MQTT Broker]
    Q -->|commands| E[Edge · 每机一实例]
    E -->|TCP 请求帧| P[PLC]
    P -->|TCP 应答或主动上报| E
    E -->|telemetry / receipts| Q
    Q -->|telemetry / receipts| B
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

这是新项目的默认组织方式。一个后端集中维护台账、孪生状态和跨机调度。每个 Edge 实例只对接一台机器，所有实例使用同一个发布包。以下三台机器仅作示范，目录按实际需求创建。

```text
src/
  Backend/
    Api/                     REST 请求映射与响应
    Messaging/SignalR/       Hub 管理订阅，推送器发送状态和进度
    Persistence/             PostgreSQL 业务表和 TimescaleDB 时序读写
    Messaging/Mqtt/          订阅观测和回执，按需发布命令
    Positions/               位置状态、更新规则和只读查询
    Dispatch/                有调度需求才加任务和占用规则
  Edge/
    Program.cs               读取本实例配置，装配机型、协议和驱动
    appsettings.json         部署时提供各实例的配置
    Machines/
      Scraper/               刮板机业务
      Discharger/            抛料机业务
      ShipLoader/            装船机业务
    Protocols/               PLC 点表版本、字段编解码、单位换算与握手映射
    Drivers/Tcp/             连接、字节流收发与会话生命周期
    Messaging/Mqtt/          发布观测和回执，按需订阅本机命令
tests/
  Backend.Tests/Positions/
  Edge.Tests/Machines/
```

Backend 和 Edge 可以各自构建部署。机型目录随 Edge 一起发布，无需为每台机器复制项目。两端各自接入 MQTT Broker，按[消息契约](../data-and-contracts/evidence.md)协作，避免互相引用业务实现。首版可将主题表与 JSON 样本放在仓库的 `docs/mqtt/`，两端测试读取同一份样本。仅验证一个离线属性时，可以先在测试进程内组合样本适配器和业务对象。

## 先画对象如何协作

以显示设备位置为例，先确定谁能改变哪项事实，再决定文件名。

1. Edge 的 Driver 读取原始数据，Protocol 按点表版本解码成带单位的观测。机型对象解释该观测在本机的业务含义，采集循环只调用已装配的对象。
2. Backend 按设备标识找到对应的 `DevicePosition`。对象通过 `Observe` 更新自身的质量、有效值与采样时间，只向外提供只读快照。让 API、定时器和消息回调直接改公开属性会绕过同一套规则。
3. REST 提供当前快照，SignalR 推送后续变化。两者共用只读视图与版本规则。若需要调度，由调度对象判断这份快照是否满足本次任务要求。驱动与数据库实现在启动处装配。简单的无状态换算可以保留为函数。

不要让 Dispatch 直接改位置表或自己解码设备帧。同一进程内直接调用查询方法即可，已有跨进程边界时再定义消息或 API。用两次变化验证分工：改报文字节序时调度测试不变，改调度允许的数据年龄时驱动测试不变。

Backend 内部先按模块组织，出现独立发布或隔离需求时再拆分后端服务。默认由 Backend 统一维护 PostgreSQL 普通表和 TimescaleDB 超表，Edge 不直连业务库。普通表保存台账、任务、命令与当前快照，超表保存按时间查询的观测历史；以设备数 × 每秒样本数 × 单条字节 × 保留秒数估算，再实测峰值和索引。历史写入拖慢实时更新时再分离写入与存储；有多站分析需求再增加中心汇聚。

## 用需求变化检查目录边界

| 需求 | 预计改动 | 应保持不变 |
|---|---|---|
| 加一台同型号刮板机 | 新实例的台账、绑定与配置 | Edge 发布包和原实例的状态 |
| 新增装船机，沿用现有协议和观测契约 | Edge/Machines/ShipLoader、启动映射和对应测试 | 公共采集循环、已有机型、Backend 查询 |
| 更换报文字节序，物理含义不变 | Edge/Protocols 中对应的解码器和样本测试 | 机型业务、调度判断 |
| 更换底层 PLC 通信库 | Edge/Drivers 和启动注册 | 点表、机型规则与 MQTT 消息 |
| 更换 MQTT 客户端库 | 对应端的 Messaging/Mqtt 和启动注册 | 机型、PLC 点表、消息语义 |
| 增加只读看板 | 复用已有快照与推送契约 | 位置质量规则和写入入口 |

若改动超出预期，先定位新增的依赖或契约变化，再用[十条核心架构原则](principles.md)判断是否需要调整职责。
