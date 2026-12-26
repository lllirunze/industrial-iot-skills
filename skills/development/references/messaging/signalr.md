# Backend 向前端和 Unity 推送实时变化

默认只实现 Backend 端，客户端行为作为对接约定。REST 提交业务请求、读取快照和历史。在线期间通过 SignalR 接收实际变化，无需定时 GET，也不要求客户端订阅 MQTT。

## 只接入需要展示的事件

在 `Backend/Communication/SignalR/` 中组织 Hub 和推送器。以下命名为示例，已有项目沿用原契约。

| 事件 | 触发条件 | 载荷与接收范围 |
|---|---|---|
| `DeviceStateChanged` | 内存快照的当前属性或质量变化 | 站点、设备、属性、值、单位、质量、采样时间与版本，发给有读取权限的设备订阅者 |
| `CommandProgressChanged` | Backend 采纳证据并提交新的命令阶段 | 站点、设备、命令号、阶段与版本，仅发给有权查看该命令的用户 |

1. Hub 核验用户身份及资源权限，由服务端生成分组标识。不要直接接受任意组名或向所有连接广播。权限撤销时移出相应连接。参见 [SignalR 用户与组](https://learn.microsoft.com/aspnet/core/signalr/groups)。
2. 普通设备状态在内存快照更新后推送，不等待历史入库。报警和命令进度仍在业务事务提交后推送。推送器通过 [IHubContext](https://learn.microsoft.com/aspnet/core/signalr/hubcontext) 发给目标组或用户。业务对象不持有 Hub，MQTT 回调不直接转发原始帧。补录历史不触发实时推送，业务事务回滚不推送该笔业务变化。
3. 首次连接或重建连接时先注册事件处理并完成授权订阅，再读取一次 REST 快照。暂存快照请求期间的推送，按同一对象的版本合并。设备属性按站点、设备和属性比较，命令按站点和命令号比较。使用与快照一致的后端版本，避免直接使用跨会话会重置的 PLC 序号。

## 离线验收

复用[装船机观测](receipts.md)。假推送器只向获准的 D03 订阅者发出以下事件，客户端已有展示所需字段，无需再请求详情。

```json
{
  "site": "A", "device": "D03", "property": "BoomExtension",
  "value": 12.3, "unit": "m", "quality": "Good",
  "observedAt": "2026-01-01T08:00:00Z", "revision": 42
}
```

模拟快照版本 41 晚于事件 42 返回，最终仍显示 12.3 m。推送失败不回滚已提交状态，不重发设备命令。若 C42 只确认本机写入，推送阶段保留 `WrittenLocally`，不根据发送成功推断动作完成。
