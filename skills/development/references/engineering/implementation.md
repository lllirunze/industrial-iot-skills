# 让维护者知道去哪里改

先从一个成功用例倒推职责。例如“当前趟完成后只结算一次”：适配器读取回执，规则判断是否属于当前趟，用例协调事务，存储层保证只有一次提交。小功能用一个具名方法即可，跨调用需要保持一致的状态再封装成对象。

## Backend 的 REST 入口

在 `Backend/Api` 或已有业务模块的端点中处理身份上下文、路由、参数校验和响应映射。REST 与 MQTT 入口都调用业务用例，避免 Controller 直接发送 TCP 帧、订阅 MQTT 或拼接 SQL。默认不生成前端或 Unity 工程。

| 示例请求 | 后端行为 |
|---|---|
| `GET /api/devices/D03/state` | 读取授权范围内的当前快照，返回属性、单位、质量与采样时间。没有数据时明确缺测 |
| `GET /api/devices/D03/history?property=BoomExtension&from=...&to=...` | 校验设备权限和时间范围，调用[时序查询](../persistence/transactions.md)，不改变当前状态 |
| `POST /api/devices/D1/commands` | 转交命令用例校验授权、绑定、占用和业务条件。受理记录提交后可返回 202、命令号和查询地址，后续由[消息处理](../messaging/receipts.md)推进 |
| `GET /api/commands/C42` | 核对访问权限，返回后端最后确认的阶段。进度变化通过 SignalR 推送 |

只做查询时不创建命令入口。离线测试用假发布器断言所有 GET 均不发布命令，提交失败时不返回已受理。

## 让对象维护自己的状态

例如 Backend 的 `CommandProgress` 持有设备、命令、期望动作号和只读的当前阶段。调用者提交 `RecordLocalWrite()` 和 `ObserveAcceptance(...)` 等事实，由对象决定是否推进。若 Controller 和消息回调各自给 `Stage` 赋值，规则很容易分叉。测试直接给对象输入动作 17 的本机写入和回显 16，断言阶段仍为 `WrittenLocally`。

Edge 通过组合复用驱动，通过多态替换机型行为。避免把所有机型能力塞进共同基类，迫使不支持的机型留空实现。只有数据传输用途的 DTO 可以只放数据，简单无状态判断仍可用纯函数。

## 什么放在哪里

| 变化原因 | 首选归属 | 判断例子 |
|---|---|---|
| 只依赖输入 | 使用点旁的纯函数 | 字节序转换可共用；各机型“到位”的容差不同则各自维护 |
| 不变量或状态变化 | 业务规则、批次对象或每设备组件 | 一组步骤先验连续性；有版本的脉冲随连接创建和释放 |
| 访问外部资源 | 由用例注入的适配器 | 存储、时钟、发布器便于替换；纯类无需逐个配接口 |
| 多端必须一起遵守 | 轻量契约 | 主题、DTO、线码；不引用 ORM、驱动或宿主 |

新代码按业务聚合，独立业务类一类一文件，测试对应拆分，如 `StepRules.cs` 与 `StepRulesTests.cs`。在真实变化点留替换入口，例如新增机型注册处理器，而不是在每个调用点增加设备号分支。常量从局部 `const` 开始，再按需提升到模块或版本化契约。比较两组输入输出、异常处理和变化原因后再共享；两个数值恰好相等不是建立全局 `Constants` 或万能 `Helper` 的理由。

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

问清单位、范围、修改权和生效点。连接目标与绑定来自部署配置，启动强类型校验，切换前隔离旧写入者。工艺容差等若需审批和追溯，用版本化参数，任务开始时保存快照；测试改参只影响下一单。点位偏移留在 Edge/Protocols 的对应版本，互锁写成规则，运行事实存库，秘密取自受控密钥源。缺关键值时给出字段名和原因，限制受影响能力；配置文件可编辑不代表支持热更新。
