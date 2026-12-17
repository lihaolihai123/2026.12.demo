# 战斗逻辑与测试

`codex/combat-rules` · [分支总览](../../README.md)

实现双人移动、出招、命中、格挡、突破与单局结算。基于 `codex/combat-contracts`。完整试玩请使用 `codex/cloude-duel`。

[Fighter](../../Assets/Scripts/Combat/Fighter.cs) 处理动作和数值。[MatchController](../../Assets/Scripts/Combat/MatchController.cs) 每秒推进 60 步，先收集双方接触结果，再结算伤害，支持同帧互击。

## 验收

在 Unity Test Runner 的 EditMode 页运行 [Cd.Combat.EditMode.Tests](../../Assets/Tests/EditMode/)。本次交付共 20 个用例，覆盖场地边界、暂停、超时、换边、破防、挥空和同帧击倒等场景。

当前按单局运行。`BeginRound()` 会重建双方角色。BO3 比分和跨小局突破继承仍待实现。
