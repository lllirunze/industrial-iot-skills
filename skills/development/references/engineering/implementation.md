# 让维护者知道去哪里改

先从一个成功用例倒推职责。例如“当前趟完成后只结算一次”：适配器读取回执，规则判断是否属于当前趟，用例协调事务，存储层保证只有一次提交。小功能用一个具名方法即可，跨调用需要保持一致的状态再封装成对象。

## 什么放在哪里

| 变化原因 | 首选归属 | 判断例子 |
|---|---|---|
| 只依赖输入 | 使用点旁的纯函数 | 字节序转换可共用；各机型“到位”的容差不同则各自维护 |
| 不变量或状态变化 | 业务规则、批次对象或每设备组件 | 一组步骤先验连续性；有版本的脉冲随连接创建和释放 |
| 访问外部资源 | 由用例注入的适配器 | 存储、时钟、发布器便于替换；纯类无需逐个配接口 |
| 多端必须一起遵守 | 轻量契约 | 主题、DTO、线码；不引用 ORM、驱动或宿主 |

新代码按业务聚合，独立业务类一类一文件，测试对应拆分，如 `StepRules.cs` 与 `StepRulesTests.cs`。在真实变化点留替换入口，例如新增机型注册处理器，而不是在每个调用点增加设备号分支。常量从局部 `const` 开始，再按需提升到模块或版本化契约。比较两组输入输出、异常处理和变化原因后再共享；两个数值恰好相等不是建立全局 `Constants` 或万能 `Helper` 的理由。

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

问清单位、范围、修改权和生效点。连接目标与绑定来自部署配置，启动强类型校验，切换前隔离旧写入者。工艺容差等若需审批和追溯，用版本化参数，任务开始时保存快照；测试改参只影响下一单。协议偏移留在相应驱动，互锁写成规则，运行事实存库，秘密取自受控密钥源。缺关键值时给出字段名和原因，限制受影响能力；配置文件可编辑不代表支持热更新。
