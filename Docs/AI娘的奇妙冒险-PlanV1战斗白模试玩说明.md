# AI 娘的奇妙冒险 · Plan V1 战斗白模

Plan V1 有独立场景 `Assets/Scenes/PlanV1Duel.unity`。该场景使用新逐帧规则，同时复用旧版角色模型、街景背景、HUD、打击反馈和键盘布局。旧版 `Assets/Scenes/CloudeDuel.unity` 仍保留原控制器与规则。

## 打开与构建

1. 在 Unity 打开 `Assets/Scenes/PlanV1Duel.unity`。
2. 选择 `Tools > AI娘计划案 > Build Windows Combat Preview`，构建 Windows 演示版。
3. 也可以从 `Tools > AI娘计划案 > Create Plan V1 Scene` 重新从旧场景资源生成新场景。

新场景已加入 Build Settings 并排在第一项。运行时默认是同键盘双人；按 Tab 在双人和简单 CPU 陪练间切换。勾选 PlanV1Duel 控制器的 `Use Legacy Network`，或使用 `-duelOnline` 启动时，新规则控制器会让位给场景中保留的旧版 `CloudeDuel` 驱动，并复用旧 Fusion Runner、房间启动与网络战斗 prefab。该联机路径使用旧版战斗规则；Plan V1 新规则目前只在本地运行，尚未通过 Fusion 同步。

## 操作

| 动作 | P1 | P2 |
|---|---|---|
| 移动 | A / D | ← / → |
| 跳跃 / 下蹲 | W / S | ↑ / ↓ |
| 格挡 | H | 0（主键盘或小键盘） |
| 突破蓄力 | E | Enter |
| 主动聚能 | Q | 右 Shift（扩展键） |
| 普通拳 / 腿 | J / K | 1 / 2 |
| 重拳 / 下段重拳 | U / S+U | 4 / ↓+4 |
| 回旋踢 / 下段回旋踢 | I / S+I | 5 / ↓+5 |
| 脉冲 / 空中脉冲 | Space | 3（主键盘或小键盘） |
| 暂停 / 操作说明 | Esc / F1 | 共用 |
| 下一小局 / 重开整场 | N / R | 共用 |

J/K 与 1/2 会按下蹲、空中、前进或后退方向映射到对应 P/K 招式。所有输入在 60 Hz 固定逻辑步中采样；命中、格挡、伤害、资源和回合由新模拟器裁定，Unity 旧角色动画和 HUD 只负责显示。

P1 默认使用 Cloude prefab，P2 使用 BigFish prefab；双方共用相同的战斗状态、判定和输入处理，显示层分别实例化各自模型。P2 复用 Cloude 动画控制器，两个 prefab 需包含同名 Spine/Hips 骨骼。R01/R02 脉冲启动时消耗 50 Token；余额不足不能施放。普通非脉冲招式命中或被格挡时，攻击方获得 13 Token（上限 100）；挥空、脉冲命中和仅仅被打中不回能。按住 E 且站定会推进突破进度并显示突破条；E 用于突破，不回复 Token。Q（P1）/右 Shift（P2）是主动聚能键。当前脉冲已能按远程判定造成伤害，但飞行物仍是即时远程判定，没有独立飞行实体。

## 文件入口

- `Assets/Scripts/Combat/PlanV1/GamePlanV1.cs`：版本常量、招式数据和判定区域。
- `Assets/Scripts/Combat/PlanV1/ResourceRules.cs`：伤害、温度、破防窗口与防御恢复函数。
- `Assets/Scripts/Combat/PlanV1/FighterResources.cs`：Token、模型突破、保留衰减和单席资源状态。
- `Assets/Scripts/Combat/PlanV1/DuelV1Simulator.cs`：纯 C# 逐帧双席模拟、接触、格挡、回合计时和事件。
- `Assets/Scripts/Unity/PlanV1DuelController.cs`：旧资源呈现适配与键盘输入。
- `Assets/Scripts/Unity/CloudeView.cs`、`DuelHud.cs`：复用的角色动画和 HUD。
- `Assets/Tests/EditMode/PlanV1RulesTests.cs`：规则回归测试。

## 当前边界

该场景是本地双人/简单 CPU 的战斗白模，不是完整策划案交付。独立飞行物与投射物位移、完整角色招式表现、剧情、教学、菜单、房间/排位服务及 Fusion 联机仍需要后续制作。旧 HUD 的数值条和旧角色动作是演示呈现；新战斗结果以 PlanV1 模拟器数据为准。






