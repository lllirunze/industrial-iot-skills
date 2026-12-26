# Backend 与 Edge 的 MQTT 消息映射

已有项目先找同版本的 Topic 构造与解析、消息类型、授权策略、客户端返回值及有效期定义。沿用已有字段和语义，按本次需求选择观测或命令链路。

## MQTT 模块如何分工

Backend 和 Edge 各自在 `Communication/Mqtt/` 下按以下职责组织代码。

| 文件 | 职责 |
|---|---|
| `Config/MqttConfig.cs` | 绑定本实例的 MQTT 配置 |
| `Interface/IMqttService.cs` | 定义其他模块可调用的发布和订阅方法 |
| `Model/MqttPublishResult.cs` | 表达进程内的发布结果，隔离客户端库类型 |
| `Service/MqttService.cs` | 实现公开接口，协调以下三个服务 |
| `Service/MqttConnectionService.cs` | 管理本实例的连接和重连，通知订阅服务会话是否恢复 |
| `Service/MqttPublishService.cs` | 处理发送、序列化和客户端返回结果 |
| `Service/MqttSubscribeService.cs` | 管理主题订阅、回调注册、消息接收和分发 |

三个内部服务共用本实例的 MQTT 客户端。MQTT 业务载荷由各业务模块在 `Message/` 中定义，例如 `Edge/Machines/Scraper/Message/ScraperTelemetryMessage.cs`。通信层的发布结果仅供进程内使用，不随载荷上报。调用方只使用接口声明的公开类型，内部消息和客户端库类型留在模块内。业务模块通过 `IMqttService` 使用通信能力，业务规则保留在所属模块。

**离线验证** 用模拟客户端连续重连两次，分别覆盖会话恢复和新建。向同一主题注入一条匹配消息，检查每个预期处理器只被调用一次。此检查只验证回调注册，不保证网络消息只投递一次。

**JSON 字段与枚举**：新项目 REST API、SignalR、MQTT 的 JSON 字段统一用 `camelCase`，C# 属性保留 `PascalCase`。复用序列化组件自动转换属性名，例如 System.Text.Json 设置 `PropertyNamingPolicy = JsonNamingPolicy.CamelCase`。枚举值保留英文拼写，中文交给展示端。既有契约不静默改名或改码。

分别序列化三个通道的样本并核对原始 JSON：`DeviceId` 和 `TaskStatus` 应输出为 `{"deviceId":"D01","taskStatus":"Running"}`，而不是 `TaskStatus` 或 `"running"`。不能只靠反序列化成功判断大小写正确，也不要假定 REST 配置自动作用于其他通道。

PLC 发送由 Edge 机型协议单独编码。新协议的枚举显式从 `0` 编号，不依赖声明顺序。例如虚构的单字节模式字段约定 `Manual = 0, Auto = 1`，离线断言 `Auto` 编码为 `0x01`，而不是文本 `"1"` 或 `"Auto"`。实际码值、位宽和端序遵循已确认点表；未知值不得回退为 `0` 下发。

## 先打通一条只读观测

Backend 和 Edge 各自把连接、Topic、序列化和订阅放在 `Communication/Mqtt/`。首版直接使用 MQTT 客户端适配器，无需另建消息队列、通用总线或共享类库。用项目中的主题表和 JSON 样本固定消息契约。若已有 Contracts，沿用其中的稳定消息类型。

新项目示例采用 `{direction}/{version}/{function}[/{deviceId}]`：`e2b` 为 Edge → Backend，`b2e` 为 Backend → Edge，功能用一个小写英文单词。按功能固定层级，仅非单机功能可省略设备段，如公共通知 `b2e/v1/notice`。设备 ID 在同一主题空间内唯一；保留大小写，拒绝空段、`/`、`+`、`#`。多站点设备重名时先确认隔离方案。

普通状态定时全量上报。每个上报周期从同一版快照读取消息契约约定的全部属性，保留各自的采样时间和质量。无需比较上次发送值。重复发送同一次采样不能刷新采样时间，也不能重复触发业务。数值相同但实际重新采样时，保留新的采样标识。命令回执独立发送。

用模拟时钟连续触发三个上报周期。前两周期使用同一份快照，第三周期只改变质量。假发布器应收到三次完整上报，前两次的采样标识相同，第三次能看到质量变化。周期之间没有额外的变化上报。

下面的虚构装船机 E03 / D03 示例只约定一个观测属性。Driver 读到 `00 7B`，ShipLoaderV1 按[位置解码样本](../device-integration/drivers.md)得到 12.3 m，机型对象更新臂架伸出长度。Edge 发布器从快照构造以下消息，发往 `e2b/v1/telemetry/D03`。Backend 可订阅 `e2b/v1/telemetry/+` 汇集获授权的设备观测。

```json
{
  "site": "A", "device": "D03", "session": "sim-1", "sequence": 105,
  "property": "BoomExtension", "value": 12.3, "unit": "m", "quality": "Good",
  "observedAt": "2026-01-01T08:00:00Z"
}
```

主题中的 v1 表示消息主版本。Backend 订阅器核对来源、设备绑定和字段后，转交对应的孪生对象，再按[持久化规则](../persistence/transactions.md)维护当前状态和历史。已提交的当前状态变化由 Backend 通过 [SignalR](signalr.md) 推送给获准订阅的客户端。点位地址、原始帧和 MQTT 客户端类型留在各自适配器中。

离线测试用假发布器捕获 Topic 和载荷，与固定样本逐字段比较。再独立把样本交给 Backend 入口，断言 D03 显示 12.3 m，D01 不变。将主题设备改为 D01 而载荷仍为 D03，应拒绝更新。缺测用 `value: null` 和约定的无效质量码，不能把有效零值当作缺测。

## 涉及指令时再检查命令和回执

沿用本例，D03 精确订阅 `b2e/v1/command/D03`，回执发布到 `e2b/v1/receipt/D03`，命令号放在载荷中。离线将缺少目标的 `b2e/v1/command`、方向颠倒的 `e2b/v1/command/D03` 和目标为 D01 的命令交给 D03 入口，断言均不调用驱动。缺少设备段不是广播。

1. **发布**：用具名方法接收已授权、已登记的命令。检查目标、版本、单位和期限，进入有界队列，满载明确拒绝。发送前复核期限；一次性动作不保留。分别报告入队、发布、代理确认与对端接收。QoS 不能保证机械只动一次，非保留消息仍可能在持久会话积压。
2. **订阅**：宿主管理长连接和回调生命周期。客户端身份与权限按实例隔离，精确订阅本机命令；重连检查会话、订阅与获准 QoS，不重复挂回调。校验来源、主题、保留标志、长度和格式，再核对载荷站点、设备与本机绑定、能力、模式、版本、范围和时效。坏消息记录原因，继续处理下一条。
3. **去重**：按站点、设备、命令号原子登记内容摘要与状态。相同意图重复到达返回已有状态，同号异参报冲突；新消息号不代表新意图。登记后排队失败要记录结局。执行前复查现场授权、占用和期限；重启后若可能已写，先对账。
4. **采纳**：核对任务、步骤、命令与当前版本，按允许迁移条件更新。迟到的受理不能覆盖终态。短动作号须在设备和会话内唯一关联，回绕或映射丢失时保留未确认。

## 例：只判断回显，不判断机械完成

供等待窗口结束时调用。假设上游已核实目标、任务、命令映射，`isUsable` 代表同会话、唯一、新鲜且质量合格；`expected` 来自本次写入记录。等待期间不匹配帧只作观察，不能提前结束等待。

```csharp
public enum EchoResult { Unconfirmed, EchoMatched }

public static class EchoRules
{
    public static EchoResult Evaluate(int expected, int? observed, bool isUsable)
    {
        if (!isUsable || observed != expected)
        {
            return EchoResult.Unconfirmed;
        }

        // 回显只证明动作号匹配，不能替代机构到位或停止反馈。
        return EchoResult.EchoMatched;
    }
}
```

离线断言：`Evaluate(17, 17, true)` 只匹配；C42 的 `Evaluate(17, 16, true)`、缺失或旧会话均未确认。再从消费入口两次注入 C42 并模拟重连：D1 最多一次启动写入，D2 零写入，不释放同仓占用。对比已登记记录、回执结果和模拟写入次数，不能只看订阅调用成功。
