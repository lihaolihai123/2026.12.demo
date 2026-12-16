# 战斗公共接口

`codex/combat-contracts` · [分支总览](../../README.md)

定义输入、快照、事件、招式与对局参数。基于主分支的工程资源。完整试玩请使用 `codex/cloude-duel`。

[公共程序集](../../Assets/Scripts/Contracts/) 只依赖 C#。输入、表现和规则模块通过这些类型交换数据。

- 输入端用 `InputFrame` 保存本次操作。一次渲染更新需要推进多个逻辑帧时，第一步后调用 `HeldOnly()` 清除单次按键。
- 表现端读取 `MatchSnapshot` 和 `FighterSnapshot`。命中和格挡反馈由 `CombatEvent` 驱动。
- 维护招式帧数和距离时查阅 [Strike.cs](../../Assets/Scripts/Contracts/Strike.cs)。场景会单独传入站距和移动速度。

## 验收

确认 `Cd.Combat.Contracts` 能独立编译，保持 `noEngineReferences`。修改字段后，在联调分支同步检查规则、键盘映射和 HUD。
