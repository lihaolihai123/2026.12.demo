# 角色动画表现

`codex/character-animation` · [分支总览](../../README.md)

按战斗帧采样克劳德动画并同步朝向、受击与倒地。基于 `codex/combat-contracts`。完整试玩请使用 `codex/cloude-duel`。

[CloudeView](../../Assets/Scripts/Unity/CloudeView.cs) 从 [克劳德预制体](../../Assets/Prefabs/Characters/Cloude.prefab) 的动画控制器读取片段。现有模型和动画沿用主分支资源。动作来源见 [署名记录](../../Assets/Models/Characters/Cloude/CloudeMotionCredits.txt)。

## 验收

在联调场景中检查前进与后退、跳跃换边、蹲防和攻击。开启主相机的 Show Boxes，对照有效帧查看拳脚接触位置。受击暂用脊柱后仰，倒地暂用蹲姿加旋转。更换骨架时核对 `Hips`、`Spine` 和动作名。
