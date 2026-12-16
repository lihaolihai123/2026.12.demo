# 双人输入与电脑陪练

`codex/duel-input` · [分支总览](../../README.md)

接入双人键盘映射和 P2 陪练策略。基于 `codex/combat-contracts`。完整试玩请使用 `codex/cloude-duel`。

[DuelControls](../../Assets/Scripts/Unity/DuelControls.cs) 负责采样键盘，并根据快照生成电脑输入。切换模式、暂停与重开的按键由联调场景处理。

| 操作 | P1 | P2 |
| --- | --- | --- |
| 移动、跳跃、下蹲 | A / D、W、S | ← / →、↑、↓ |
| 格挡、突破 | H、E | 0、Enter |
| 刺拳、正踢、重直拳、回旋踢 | J、K、U、I | 1、2、4、5 |
| 脉冲 | 空格 | 3 |

## 验收

在联调场景中让双方跳跃换边，确认方向仍按屏幕左右移动。测试上排数字和小键盘。按 Tab 切到电脑陪练，检查 P2 会接近、攻击和格挡。
