# 2026.12.demo 代码机制与动画切换索引

基线为 `main` 的 `bb1b627`，Unity 6000.3.30f1。按当前磁盘上的源码、场景引用、配置和测试用例整理。未运行 Unity 或双端实测。换分支或更新项目后，先核对场景绑定和下表入口。

**最重要的分工**　战斗逻辑决定能否出招、角色位置、命中和伤害。角色动画读取战斗快照，按动作帧采样骨骼。联机时房主确认战果，客机可提前显示动作。画面上的拳头、光束和镜头震动都不会自行扣血。

## 1. 想改什么，先看哪里

| 需求 | 先看这里 | 还要核对 |
|---|---|---|
| 改键、长按或单次触发 | [DuelControls.cs](../Assets/Scripts/Unity/DuelControls.cs) 的 `Sample` 和 [DuelPadInput.cs](../Assets/Scripts/Unity/DuelPadInput.cs) 的 `Sample` | [LocalDuelInput.cs](../Assets/Scripts/Combat/LocalDuelInput.cs) 的按键队列、联机编码和菜单键位说明 |
| 改出招速度、连段速度、挥空收招 | [LocalAttackTiming.cs](../Assets/Scripts/Combat/LocalAttackTiming.cs) 的 `For`、`Sample` | 本地与联机都用这张表。命中后实际收招还受 `Fighter.Contact` 调整 |
| 改伤害、距离、有效帧、打击停顿 | [Strike.cs](../Assets/Scripts/Contracts/Strike.cs) 的 `Get`、`DamageFor`、`HitStopTicks` | [Fighter.cs](../Assets/Scripts/Combat/Fighter.cs) 的 `Contact / Receive / Confirm` 及连击倍率 |
| 改方向技、冲刺、跳追、精准格挡 | [Fighter.Local.cs](../Assets/Scripts/Combat/Fighter.Local.cs) | 文件名带 Local，联机也执行。连段路线看 [ComboChain.cs](../Assets/Scripts/Combat/ComboChain.cs) |
| 改血量、能量、突破、回合 | [MatchRules.cs](../Assets/Scripts/Contracts/MatchRules.cs)、`Fighter.Advance / AttackWith / Confirm` | [MatchController.cs](../Assets/Scripts/Combat/MatchController.cs) 负责开局、换局和胜负 |
| 动作选错、衔接生硬、受击没切换 | [FighterMotion.cs](../Assets/Scripts/FighterMotion/FighterMotion.cs) 的 `Select / Phase / Apply` | 先看快照里的 `State / Move / ActionFrame`。选对动作但姿势不对，再看第 4 节 |
| 改联机、回滚和卡顿 | [DuelMovement.cs](../Assets/code/Networking/DuelMovement.cs)、[DuelMovementSession.cs](../Assets/code/Networking/DuelMovementSession.cs) | 区分房主模拟、客机预测和对手画面平滑，见第 5 节 |
| 改菜单、地图、镜头、血条、特效、终结技 | [DuelMenu.cs](../Assets/Scripts/Menu/DuelMenu.cs)、[CloudeDuel.cs](../Assets/Scripts/Unity/CloudeDuel.cs)、[DuelHud.cs](../Assets/Scripts/Unity/DuelHud.cs) | 见第 2、6 节。改完按第 7 节选回归测试 |

## 2. 从场景找到实际在跑的代码

- **正式入口**　[MainMenu.unity](../Assets/Scenes/MainMenu.unity) 上的 `DuelMenu` 保存模式、选角和场地。`StartLoad → LoadStage` 以 Additive 叠加加载对战场景，保留菜单、音乐和联机会话，退出时卸载场地。菜单选角编号 0 为克劳德，1 为大肥鱼。
- **直接调试**　打开 [SunsetShrine.unity](../Assets/Scenes/SunsetShrine.unity)，在主相机上找 `CloudeDuel`。`Awake → SpawnFighter → CloudeView` 运行时生成两人。直接打开对战场地时默认 P1 大肥鱼、P2 克劳德。无主菜单的本地模式可用 F2 / F3 换人重开、Tab 切陪练、R 重开、N 进下一小局、F1 / Esc 查看操作。菜单进入时以 `Picks` 为准。旧命令行 `-duelOnline` 直连路径使用克劳德镜像。
- **场地范围**　菜单和 `BuildAdventure` 包含 SunsetShrine、CyberSakura、RomanColosseum、AutumnGorge 四张图。AutumnCableway 灰模仅用于编辑器。房间沿用地图编号 1 至 4，菜单下标为 0 至 3。编号 0 已停用，好友房由房主选择，排位随机。默认 [EditorBuildSettings.asset](../ProjectSettings/EditorBuildSettings.asset) 还启用了 NetworkRunner，SampleScene 已禁用。
- **独立测试**　[NetworkRunner.unity](../Assets/Scenes/NetworkRunner.unity) 的 NetworkManager 挂有 `FusionSessionAutoStart`、`FusionFightingInputBridge` 和 `NetworkCubeSpawner`，用于 ArenaDemoRoom 方块测试。正式对战从主菜单的 `DuelRoom` 进入。当前项目中未找到早期对话里的 `PlanV1Duel` 场景或控制器。

### 一次出拳如何进入画面

```text
本地    DuelControls → LocalDuelInput → CloudeDuel.Update 按 1/60 秒补步
联机    DuelMovementSession → FusionFightingInputBridge → 房主 FixedUpdateNetwork
                                      ↓
        MatchController.Tick → 双方 Fighter.Advance → FollowThrough
        → ResolveBodies → Orient → 双方 Contact → Resolve → Publish → Notify
                                      ↓
持续状态 MatchSnapshot → CloudeDuel.Present → CloudeView.Apply → FighterMotion.Apply
一次事件 CombatEvent → CloudeDuel.OnCombat → 命中提示、震屏、音效和停顿
```

[Contracts](../Assets/Scripts/Contracts) 中的 `IMatchController` 定义基本入口，`InputFrame` 表达按键意图，`MatchSnapshot` 和 `FighterSnapshot` 记录当前状态，`CombatEvent` 记录一次性结果。双人入口是具体类的 `Tick(a,b)`。Contracts 和 [Combat](../Assets/Scripts/Combat) 两个程序集都关闭了引擎引用，便于在测试、房主和客机重算中复用同一套逻辑。

**改键提示**　键盘由 `DuelControls` 采样。手柄按键、震动和死区见 [PadLayout.cs](../Assets/Scripts/Unity/PadLayout.cs)，设备分配见 [LocalPads.cs](../Assets/Scripts/Unity/LocalPads.cs)。联机每台电脑只用本机输入槽 0，角色席位由房间确定。只改 `InputSystem_Actions.inputactions` 不会改动这套键位。

| 模式 | 左 / 右 / 跳 / 蹲 | 防御 | 刺拳 / 正踢 / 升龙 / 回旋踢 | 脉冲 / 突破 | 爆气 / 终结技 |
|---|---|---|---|---|---|
| 本地 P1 | A / D / W / S | H | J / K / U / I | 空格 / 按住 E | L / 指令 + O |
| 本地 P2（共用键盘） | ← / → / ↑ / ↓ | 0 | 1 / 2 / 4 / 5 | 3 / 按住 Enter | 6 / 指令 + 9 |
| 联机双方 | A / D / W / S | H | J / K / U / I | 空格 / 按住 E | L / 指令 + O |
| 默认手柄（Xbox） | 左摇杆 / 十字键 | LB | X / A / Y / B | RB / 按住 LT | LT + RT / 指令 + RT |

## 3. 战斗机制与设计理由

| 环节 | 当前行为 | 这样做的作用 |
|---|---|---|
| 采样 | 移动、蹲、防御、突破取持续值。跳跃和攻击记录按下瞬间。`LocalDuelInput` 在停顿中最多排四次按键，保留 J/K 按下时的方向。按前进后 4 帧内按 J 出突进，走稳后按 J 出普通拳 | 渲染帧与战斗帧不同步时，短按、连续按键和停顿中的方向技仍按顺序处理 |
| 状态切换 | `Fighter.Enter` 将状态帧设为 1。`Advance` 检查硬直、特殊动作、招式过程、防御、起跳、攻击、突破、蹲和移动。受击仍采集输入，能否行动由状态判断 | 避免把客户端按键直接当成合法出招。保持按住的方向或防御时，恢复行动后可继续处理 |
| 站位 | `FollowThrough` 处理追击贴近，`ResolveBodies` 限墙、间距与交叉，双方高度差超过 1.24 米可换边。`Orient` 按实际位移决定移动状态，出招首帧后锁朝向 | 顶墙时可回待机，普通行走不会推着对手走，空中能越过对手 |
| 判定 | `Contact` 检查攻击有效帧、前方距离、高度、对方站蹲和离地高度，`spent` 仅允许一次接触。先取双方判定再结算 | 支持同帧互击和双 KO，模型尺寸、骨骼和渲染帧率不会直接改变判定 |
| 受击与防御 | `Receive` 以 0.01 HP 为单位扣血，处理击退、挑空、受击、倒地。普通格挡扣 25 防御，挡脉冲扣 60。破防硬直 72 帧。新按防御前 4 帧可精准格挡，尝试间隔 22 帧，成功令攻击者失衡 23 帧 | 普通格挡、破防、精准格挡有独立结果，影响反击、音效、特效和停顿 |
| 进阶动作 | 双击同方向间隔最多 12 帧，前冲 17 帧、后撤 19 帧，第 8 帧起可打断。跳跃 52 帧，升龙命中可跳追，空中拳命中可接空中踢 | `ReadEdges / AdvanceTechnique / AdvanceFlight / AdvanceSpacing` 分开处理输入、动作和真实位移 |
| 连招 | `DuelAttackBuffer` 管理预输入，`ComboChain.Allows / Terminal` 控制可接招式。可提前 8 帧输入，命中后 12 帧允许追击，收招末 6 帧可预按独立招式。最多四击，伤害为 100%、85%、70%、55% | 挥空、被挡、受击时断连，打击停顿不消耗追击窗口。升龙跳追保留连击衰减 |
| 回合 | 每局 100 秒，先赢两局获胜。KO 或超时比较剩余生命，平局双方不加分。换小局保留双方胜场和突破等级，重开整场清空 | 区分 `StartRound` 与 `StartLocalMatch / StartOnlineMatch`，防止重开残留状态 |

### 本地与联机规则

两种模式每小局均从 500 生命、0 蓝开始。J/K/U/I 有效命中回复 5/7/10/10 蓝，方向技和空中技另算。脉冲消耗 20 蓝。普通格挡承伤 3%，挡终结技承伤 20%。爆气消耗 50 蓝，持续 8 秒、冷却 15 秒，伤害 ×1.25、移动 ×1.2、起手和收招加速、回能 ×1.5。满蓝后大肥鱼下前、克劳德下后，搓一次再按终结技确认键。

| 项目 | 本地 LocalDuel | 联机 OnlineDuel |
|---|---|---|
| 场地半宽 | 默认 3.25 米，另按视口收窄。秋日峡谷可横向移动 | 默认 2.5 米。秋日峡谷由房主 `ConfigureNetworkArena` 设置半宽与最大间距，通过检查点同步给客机 |
| 打击停顿 | `CloudeDuel.Update` 扣除停顿时间后再累积模拟步，普通停顿时回合计时也停，HUD 可继续更新 | `TickHitStop` 继续扣回合时间，冻结角色和招式，继续接收输入 |
| 暂停 | 暂停本地模拟并清理输入 | 菜单阻断本机操作，房主继续推进比赛 |

两边受击本身均不回能。满 100 能量按住 E 累计 180 帧完成突破，扣 50，伤害提高 20%，每场一次。松开保留进度，蓄力中受击保留九成。普通格挡停顿 2 帧，精准格挡和破防 5 帧，普通命中按招式取 2 至 6 帧，四连击末段停顿 6 帧。终结技演出按战斗帧播放，伤害帧不再额外停顿。实际对战两套规则都启用了 `LocalAttackTiming`，只用默认 `new MatchRules()` 写测试会走不同的时序。

## 4. 动画到底怎么切

各对战场景的 `fighter` 指向 [Cloude07.prefab](../Assets/EFStudio/Cloude07.prefab)，`bigFish` 指向 [BigFish07.prefab](../Assets/EFStudio/BigFish07.prefab)。两者从绑定姿势开始，由 C# 逐帧计算姿势。[CloudeView.cs](../Assets/Scripts/Unity/CloudeView.cs) 为每个玩家建独立根物体，按快照设置 `(X,Y,0)`。[FighterMotion.cs](../Assets/Scripts/FighterMotion/FighterMotion.cs) 处理脚底偏移、朝向、动作选择和混合。双方同角色也各自保存上一次姿势。

### 状态与动作对照

下表按 `FighterMotion.Select` 和 `Apply` 整理。列内是可直接搜索的 `MotionId`。按键以 P1 为例，前后方向相对角色朝向。

| 战斗状态或条件 | 大肥鱼 | 克劳德 | 切换依据 |
|---|---|---|---|
| 待机 Idle | Breathe | Breathe | 呼吸等细节读取时钟 |
| 行走 Move | StepIn / StepOut | StepIn / StepOut | `Direction == Facing` 前进，否则后退，按各自步态长度循环 |
| 换边 | Pivot | Pivot | 仅未结束且待机或行走时，朝向改变触发 10 Tick 转身。进入其他状态立即退出 |
| Dash / Backstep | Rush / Retreat | Rush / Retreat | 双击前 / 后 |
| Jump / Crouch | Hop / Duck | Hop / Duck | 跳跃同步飞行进度，蹲下后保持姿势 |
| Guard / Breakthrough | Cover / LowCover | Cover / LowCover | 普通防御与突破蓄力分别取不同姿势 |
| 挡住攻击 / 精准格挡 Parry | GuardImpact / GuardImpact | GuardImpact / Parry | 普通格挡的 `GuardImpactFrame` 为 1–14 时表现冲击。大肥鱼精准格挡复用冲击动作，采样进度不同 |
| HitStun | Stagger | Stagger | 普通受击按硬直时长缩放 |
| 长硬直，例如破防 | Down → Recover | Down → Recover | `StunTicks` 大于脉冲的硬直值时，前约 43% 倒地，随后起身。调整脉冲硬直也会影响这个分支 |
| Dead / 小局胜者 | Down / Proud | Down / Salute | 死亡优先，胜者在结算 0.18 秒后切换。超时落败但仍有血的角色不强制进入 Dead |

| 输入 | 大肥鱼 MoveId → MotionId | 克劳德 MoveId → MotionId | 未爆气首发 / 连段起手帧 |
|---|---|---|---|
| J | Normal → Paw | Normal → Jab | 5 / 4 |
| 连招中的 J | Normal → Answer | Normal → Cross | 按 `AttackIndex > 0` 选动作 |
| K | Kick → FinKick | Kick → SideKick | 8 / 5 |
| 连招中的 K | Kick → ShinTap | Kick → LowKick | 同样看 `AttackIndex`，判定仍为 Kick |
| U | Heavy → Breach | Heavy → Rise | 10 / 6 |
| I | Roundhouse → TailSweep | Roundhouse → Spin | 14 / 7 |
| 空格 | Ultimate → DoublePalm | Ultimate → Palm | 10 / 6 |
| 前 + J | BodyRush → HeadRush | Lunge → Lunge | 大肥鱼 11 / 8，克劳德 10 / 7 |
| 蹲 + J | Hammer → Hammer | Elbow → Elbow | 大肥鱼 13 / 9，克劳德 7 / 5 |
| 蹲 + K | ShinTap → ShinTap | Sweep → Sweep | 大肥鱼 7 / 5，克劳德 12 / 8 |
| 空中 J | AirPunch → AirPaw | AirPunch → AirPalm | 6 / 5 |
| 空中 K | AirKick → AirKick | AirKick → AirKick | 8 / 6 |

起手列来自 `LocalAttackTiming.For`，表示各招式的时序参数。能否作为追击还取决于 `ComboChain.Allows` 和当前状态。两人普攻共用判定，方向技可以有不同的距离、时序和伤害。大肥鱼连段 K 和蹲 K 共用同一个动作，修改 `ShinTap` 姿势会同时影响两处。

### 用 J 刺拳区分三种帧

1. **战斗帧**　按 J 进入 `AttackWith(Normal)`。在两种对战模式下，未爆气首发第 5 个逻辑步进入有效期，第 5–8 步有机会接触对手。连招起手可缩到第 4 步。
2. **招式采样帧**　`Strike.Get(Normal)` 的基准总长 29，判定区间 11–14。`Fighter.AttackFrame → LocalAttackTiming.Sample` 将首发第 5–8 步映射为 `ActionFrame` 11–14，命中判定和显示都读这套映射。回滚保存原始逻辑帧，才能重建缩短的起手与收招。
3. **骨骼姿势进度**　`AttackPhase` 把首次有效帧对齐 `Choreography.Info` 的发力点，在有效区间保持肢体伸展，随后收招。大肥鱼 Paw 为 6/22，克劳德 Jab 为 6/20。只改编舞可以改变拳的弧线，想提前命中应调起手表。

`Apply` 在动作改变、朝向改变、结算切换或攻击帧明显回退时更新过渡起点。常规切换用约 3 Tick 的 `SmoothStep` 在旧姿势和新姿势之间混合，攻击靠近有效帧时加速完成。首次显示、翻面、转身和起身等分支可直接切入。普通动作帧没有变化时跳过重复采样，打击停顿不会让手脚继续播放。换局会 `ResetMotion`，避免从上一局倒地姿势开始。

### 想改姿势时的文件位置

| 内容 | [BigFishMotion](../Assets/BigFishMotion) | [CloudeMotion](../Assets/CloudeMotion) |
|---|---|---|
| 动作 ID、总长、发力点、姿势混合、分发 | [Choreography.cs](../Assets/BigFishMotion/Choreography.cs) 的 `FishPose / Info / Read` | [Choreography.cs](../Assets/CloudeMotion/Choreography.cs) 的 `CloudePose / Info / Read` |
| 转身、进退、冲刺、前冲攻击 | Turning.cs | Footwork.cs |
| 防御、手部动作、脉冲 | Gesture.cs | GuardAndHands.cs |
| 腿法、起跳、升龙、空中攻击 | Jumping.cs | KicksAndJumps.cs |
| 受击、格挡冲击、倒地、起身、胜利 | Reaction.cs | Reaction.cs |
| 将姿势落实到关节、脚底、表情、发丝、服装 | [BigFishRig.cs](../Assets/BigFishMotion/BigFishRig.cs)，另有尾鳍与围裙 | [CloudeRig.cs](../Assets/CloudeMotion/CloudeRig.cs)，另有飘带和接地处理 |
| 脱离对局排练 | [BigFishPreview.unity](../Assets/BigFishMotion/BigFishPreview.unity)、BigFishPreview、BigFishPreviewInspector | [CloudePreview.unity](../Assets/CloudeMotion/CloudePreview.unity)、CloudePreview、CloudePreviewInspector |

**单独看动作**　打开对应 Preview 场景进入播放，选中带 Preview 组件的物体，取消「整套预览」，在「单独动作」中选上表的动作。勾选暂停，拖动「时间进度」或点「上一帧 / 下一帧」，再切换「初始面朝左侧」检查镜像。若排练正常、实战不对，优先查 `Select` 的状态条件和 `Phase` 的时间映射。

两个目录下的 `Rehearsal.cs` 编排预览顺序和示意位移。改预览连播不会改变实际连招。共享的 [MotionKinematics](../Assets/MotionKinematics) 中，`Timing.cs` 提供节奏和曲线，`Footwork.cs` 提供步进和转脚，`GroundPath.cs` 提供倒地与起身的接地轨迹。注意 `FighterMotion.Phase` 按动作对里的大肥鱼 ID 选择计时分支，两人共用这个入口，各自读取自己的时长与发力点。

**换模型前**　先核对 `rootBone`、骨骼名称、裙链、表情形态键和 `SoleOffset`。Rig 会按名称查关节，直接替换成任意 FBX 可能找不到骨骼。`EFStudio/EFHeadFrame.cs` 在 LateUpdate 把头部方向传给 `SoftPortrait.shader`。旧的 `Assets/Prefabs/Characters`、`Assets/Animations/Characters` 和 `Assets/code/Characters/CharacterClothSway.cs` 另有使用场景，详见 [CharacterRigs](CharacterRigs.md)。旧 Cloude.controller 用 Move 和动作触发器，BigFish.controller 留有动作状态但没有参数和自动过渡。给当前 07 模型额外挂 Animator 可能与 Rig 争写骨骼。

## 5. 联机从建房到回滚

主要代码在 [Assets/code/Networking](../Assets/code/Networking) 和 [Assets/Scripts/Combat](../Assets/Scripts/Combat)。Fusion 负责连接、输入传递和状态复制，项目自己的 `DuelRollback` 负责恢复战斗状态并重算。这里是房主权威加输入预测，双方无需等齐每一帧输入才显示动作。

[Photon SDK](../Assets/Photon) 中，Fusion/Runtime 提供网络对象、场景管理、可见性和统计组件，Fusion/CodeGen 与 Editor 负责网络代码生成及编辑器集成，PhotonRealtime 处理连接、房间和回调，PhotonLibs/WebSocket 提供传输适配。[NetworkProjectConfig.fusion](../Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion) 的 TickRateSelection 为 60 Hz，与 `MatchRules.FramesPerSecond` 对齐。改频率时需一并核对动画、回合、技能、终结技和联机逻辑里直接使用的 60。

1. **建房**　[DuelRoom.cs](../Assets/code/Networking/DuelRoom.cs) 创建 Runner，启用输入，固定中国区。好友房指定 Host / Client，广场与排位用 AutoHostOrClient。好友和排位限制 2 人，广场最多 4 人、两人上场。房主生成 [DuelMovement.prefab](../Assets/Resources/DuelMovement.prefab)，这个对象承载双方对局数据，两台机器各自在场景内生成角色外观。
2. **开战**　`DuelMovement.Lobby.cs` 用 RPC 接收入座、选角、换图、准备、加载完成和广场操作。房主检查座位、阶段和版本号 Revision，维护 `Selecting → Loading → Fighting`。双方锁定后房主可开始，换图清锁，双方加载完成后倒计时 1 秒，加载超时 75 秒退回选择。看到 Player 2 加入，只能证明连房，仍需核对座位、阶段与双方 Loaded 标记。
3. **发送**　两端各自用 P1 键盘或手柄。`DuelMovementSession.Update` 选择本机设备，`DuelControls.Sample` 或 `DuelPadInput.Sample` 采样后交给 `FusionFightingInputBridge.SampleDuel → OnInput` 生成 `FightingInputFrame`。`DuelRound` 隔离换局，`InputSequence` 用于客机确认，`AttackHistory` 保存按键序号及最近两次操作。实际拳脚走 [DuelAttackStream.cs](../Assets/Scripts/Combat/DuelAttackStream.cs) 的 `Mask / Write / Decode`，J/K 附带按下时的方向。低 3 位动作编号 6 为爆气，7 为终结技确认。搓招的关键方向也可独立传送。仅添加 `FightButton` 枚举不会让新招式自动联网。
4. **接收与裁定**　每次按下最多再随 3 次发送携带，`DuelInputReceiver` 按序号去重。缺包最多延用 3 Tick 持续输入，再缺则清空。停顿期间仍收按键。`DuelMovement.FixedUpdateNetwork` 仅在有状态权限且向前模拟时推进。房主发布 `Current: CombatFrame`，包含确认序号、比分、双方最近接触、回滚状态等。小局间隔 3 秒，非排位整场结束后由房主发起再战。
5. **客机预测**　[DuelRollback.cs](../Assets/Scripts/Combat/DuelRollback.cs) 用 64 项环形历史记录本机输入与状态。`Reconcile` 从房主快照恢复双方、输入队列和停顿，重算未确认输入，对未知的远端操作只延续持续键。超出历史长度时放弃旧预测。菜单、失焦、换局也有清理路径，防止恢复后多打一拳。
6. **显示与去重**　`DuelMovement.Render → DuelMovementSession.Present / Draw → CloudeDuel.ShowNetworkFrame`。客机用 `DuelPoseFilter` 平滑小幅位置修正，[RemotePlayback.cs](../Assets/Scripts/Combat/RemotePlayback.cs) 只平滑远端 P1，保留本机 P2 的即时操作。远端保留 16 个样本，按抖动预留 1.9–6 Tick，新接触到达会重设插值。血量、比分和命中音效依据房主确认，各方按接触帧去重，防止重算时重复播报。

**修改网络字段时**　[DuelCheckpoint.cs](../Assets/Scripts/Combat/DuelCheckpoint.cs) 保存原始状态，`Fighter.CaptureOnline / RestoreOnline` 成对写读，`FighterCheckpoint.View` 再生成显示快照。每份 `FighterCheckpoint` 占 52 个 32 位字。`DuelCheckpoint` 包含双方状态、场地边界、搓招记录、终结技和对拼进度，共 127 字。两份接收队列各 4 字，停顿 1 字，`RollbackFrame` 共 **136 字**。对应 `ReplayWords` 的 64 + 64 + 8，`Spawned` 检查大小。这个数字只指回滚部分，整个网络包还有其他字段。协议变动时核对两端版本、字段顺序、打包掩码和 [CheckpointTests.cs](../Assets/Tests/EditMode/CheckpointTests.cs)。

**排位与持久化**　`DuelMenu.Ranked.cs` 管排队、结算和榜单页面，`DuelMovement.Ranked.cs` 交换玩家资料、随机选图和处理认输。`RankLadder.cs` 定义胜 +25、负 −15、最低 0 和前 100 名合并，`SeasonRecord.pending` 防止重复结算。`RankDirectory.cs` 将战绩写入 PlayerPrefs 并通过独立 Photon 房间交换榜单，可离线显示缓存。当前架构依赖本机记录和房间同步，不能当作独立后台保存的可信战绩。好友和广场版本为 `Duel-Rollback-5`，排位为 `Duel-CN-Ranked-S1-v3`。

## 6. 其他模块和动画

| 范围 | 文件与职责 | 修改时留意 |
|---|---|---|
| [菜单](../Assets/Scripts/Menu) | `DuelMenu.cs` 管页面、加载和离场。`DuelMenu.Home.cs` 管首页、好友码、选项、按键表和剧情。`DuelMenu.Controls.cs` 管键盘与广场。`DuelMenu.Pads.cs` 和 `DuelMenu.OnlinePads.cs` 管手柄导航、线上输码与结算。`DuelMenu.PadOptions.cs` 管手柄设置。`DuelMenu.Versus.cs` 管选角、地图、暂停与结算。`MenuCanvas.cs` 构建运行时 UI | 新地图需同步 Scenes、MapNames、MainMenu 的 maps 图片、构建列表与场景引用。联网地图编号从 1 开始，0 已停用。增加第三角色还要改角色编号校验、布尔选角、HUD 和骨架分发 |
| 陪练与教学 | `DuelControls.Spar` 根据距离、节奏、资源和连段输出输入帧。`LessonDemo.cs` 和 `DuelLessons.Demo.cs` 提供 13 课角色示范，`DuelLessons.cs` 用状态与接触判断进度，`CloudeDuel.LessonInput` 管示范、重练、跳课和退出 | 演示与练习分开重置。示范时的伤害、能量和命中不计入练习成绩 |
| [战斗 UI](../Assets/Scripts/Unity) | `DuelHud.cs` 处理血条、防御、能量、连击、计时、开局、结算和冲击效果。`DuelHud.Local.cs` 管爆气、冷却、教学提示。`DuelShape.cs` 生成斜边分段条 | `Effects` 仅在 Ultimate 的 `12 ≤ ActionFrame < 35` 显示光束。实际有效帧为 18–24，伤害还要满足距离和高度。见光束不代表已命中 |
| 音效与音乐 | `DuelSoundBank.cs` 保存资源引用，`DuelEffects.Observe` 可提前发出挥击声，`DuelEffects.Contact` 按结果播命中与格挡声。`DuelMusic.cs` 用两个 AudioSource 交叉淡化并保存音量 | 网络回滚可能重复经过同一攻击帧。新增命中提示应接确认事件，挥击预示才跟随预测 |
| 场地与相机 | `CloudeDuel.Present` 处理震动、透视视角和脚下光圈。`CablewayFraming.cs` 为透视场地贴墙与跳跃留画面空间。`AutumnGorgeMotion.cs` 驱动缆车、门、无人机、落叶和冲击风。[ArenaAnimationPlayer.cs](../Assets/Scripts/Unity/ArenaAnimationPlayer.cs) 在神社、赛博竞技场和罗马斗兽场按各组循环长度采样 GLB 环境动画 | `ArenaFooting.shader` 读脚位与光圈强度，`Gorge.shader / GorgeSiding.hlsl` 画峡谷。两份 `FootShadow.shader` 用于排练。旧角色材质还有 BigFishDuel、Bloomers、CloudeMarigold |

### 本地与联机终结技

[FinisherCommand.cs](../Assets/Scripts/Combat/FinisherCommand.cs) 识别一次下前或下后及确认键。先输入下，再转到正确的斜方向或水平方向即可确认，支持原双次输入。[MatchController.Finisher.cs](../Assets/Scripts/Combat/MatchController.Finisher.cs) 根据朝向、能量和行动状态决定能否开始 12 帧前摇。有效发动时扣满蓝。前摇期仍处理普通攻击、移动和格挡，格挡承受 20% 终结技伤害。两人相隔不超过 9 帧发动时，按各自第一次刺拳距离目标帧的绝对误差判胜。仅对拼和演出冻结常规对局计时。完整演出的命中时点由 `MatchController` 驱动，伤害为最大生命值的三分之一。

**克劳德「恕不续写」**　[V2Take.cs](../Assets/BookProjectionProof/V2Take.cs) 按每秒 30 帧播放原始动作的第 1–47 帧和第 203–450 帧。剪辑后共 295 帧，合书时在战斗第 394 Tick 结算，至第 590 Tick 结束。换素材时需同时核对 `SourceAt` 的剪辑映射与 `BookImpactTick`。

**大肥鱼「无量白饭」**　[RicePlayback.cs](../Assets/Scripts/Unity/RicePlayback.cs) 暂时停用原场地相机、HUD 和场景灯光，按 `tick / 60` 秒采样 [InfiniteRice](../Assets/Finishers/InfiniteRice) 的 `Tide.playable`。第 834 Tick（13.9 秒）结算，第 924 Tick（15.4 秒）结束。对手是否出镜由 `RiceFinisher.TargetVisible` 判断，结束、重开或销毁时清理恢复。

| 演出文件 | 做什么 |
|---|---|
| RiceFinisher、RiceTrack、RiceClip、RiceCue | `Seek / RenderShow` 统一采样人物、镜头、器皿、布景、喷溅和灯光轨道。RicePreviewInput、RiceFinisherEditor 和 InfiniteRice.unity 可独立预览 |
| V7Performance、Hands、Whip | 曲线和骨骼表演、手部持碗、尾部运动与轨迹。与常规拳脚的 FighterMotion 分开编排 |
| ActionShot、Sky、Impact | 起势、空中、落地三个阶段的调度与镜头，包含切景、特写和震动 |
| Brine、SkyFx、ImpactFx | 喷溅、轨迹、空中与落地效果，配合 Cloudsea、Enamel、Spray 着色器及 RiceWave、TideCommon 共享代码 |
| Sculpt、Porcelain、Islands | 程序化生成道具、饭碗、米饭、鲸、场地、铺面和碎块 |

## 7. 后续开发与自检入口

### 新增一招时的检查顺序

1. **输入**　复用方向加拳脚时，先看 `Fighter.Local.cs` 中的 `AdvanceTechnique`。新增独立按钮时，核对 `InputFrame`、`DuelControls`、`LocalDuelInput`、菜单键位提示及两端输入包。联机攻击编号只占用掩码中的低 3 位，方向另占位，留意现有编号和解码范围。
2. **战斗**　在 `MatchSnapshot.cs` 中核对 `MoveId / FighterStateType`，补齐 `Strike.Get`、`LocalAttackTiming.For`、发动条件、费用、命中回能及连段规则。部分旧枚举如 `SkillA` 没有对应的 `Strike.Get` 分支，直接调用会抛异常。
3. **动作**　在 `FighterMotion.Select` 中配对两个角色的动作，检查 `Phase` 及各自的 `Choreography.Info / Read`。若没有配置映射，攻击分支可能回落到呼吸姿势。用排练场核对左右朝向、发力点和脚底，再在实战检查前后摇。
4. **联机与反馈**　新增会影响下一帧的计时器、标志或队列时，核对保存、恢复、显示快照和网络结构。命中反馈接 `CombatEvent`，单独处理挥空与格挡。改完检查本地、房主、客机、同角色镜像及换边。
5. **定位差异**　打开对战场景主相机上的 `Show Boxes` 和 Game 视图 Gizmos，绿色为受击区，红色为攻击区示意。空中与边界问题最终看 `Fighter.Contact` 的实际坐标计算。联机抖动查 `[Rollback]` 日志的 pending、rewinds、corrections、overflow 和 missingInputTicks，这些计数不能直接当成丢包率。

### 现有测试在哪

Unity Test Runner 的 EditMode 用例集中在 [Assets/Tests/EditMode](../Assets/Tests/EditMode)，另有两个角色排练程序集。下表是选择测试的索引，本次只核对源码与引用，未执行这些测试。

| 改动 | 优先查看的测试文件 |
|---|---|
| 回合、站位、受击、停顿、连招 | MatchControllerTests、CloudeTests、DuelRegressionTests、ComboTests |
| 本地手感、能力与进阶操作 | LocalResponseTests、LocalSkillsTests、LocalTechniqueTests |
| 联机输入、回滚、协议布局与远端显示 | OnlineResponseTests、OnlineTechniqueTests、CheckpointTests、DuelRollbackTests、RemotePlaybackTests |
| 战斗动画、预制体与骨骼 | BattleMotionTests、FighterAssetTests、[BigFishMotionTests](../Assets/BigFishMotion/Tests/BigFishMotionTests.cs)、[CloudeMotionTests](../Assets/CloudeMotion/Tests/CloudeMotionTests.cs) |
| 菜单、场景、音乐和排位 | MenuAssetTests、DuelMusicTests、RankLadderTests |

### 构建、联调与更新

- [NetworkTestBuild.cs](../Assets/code/Networking/Editor/NetworkTestBuild.cs) 在 Tools → Networking 菜单中分别构建正式 Adventure、方块测试、移动测试和战斗测试。正式构建显式列出场景，新增地图时也要改这里。
- [scripts](../scripts) 下的 `Start-NetworkTest.cmd`、`Start-DuelMovement.cmd`、`Start-DuelCombat.cmd` 通过 `Test-Network.ps1` 启动对应测试包。移动和战斗自动测试分别借助 `DuelMovementSession.cs` 内的 MovementProbe 和 `CombatProbe.cs` 模拟按键、检查日志。旧好友包由 `Package-DuelFriends.ps1` 和 `DuelLobby.cs` 负责。
- `Package-Adventure.ps1` 生成正式单文件包或累计补丁，`AdventureLauncher.cs` 准备运行文件并启动游戏，`AdventureUpdates.cs` 校验更新清单与文件、准备新版本，`Test-AdventureUpdates.ps1` 检查更新流程。改了源码后需用对应构建验证，现存 Builds 目录里的 exe 可能早于当前提交。

### 范围与版本差异

本次按模块索引了 Assets 中 109 个项目 C# 文件（含编辑器与测试）以及 scripts 中 3 个 C# 工具、4 个 PowerShell 脚本和 3 个 CMD 入口。场景、控制器、Timeline、着色器和程序集配置按与功能的关联核对。Photon SDK 按接入点梳理，Unity TutorialInfo 模板、包缓存、编译产物和第三方 SDK 内部未逐行审阅。

- [对战操作说明](CloudeDuel.md) 列出四张可选地图和仅用于编辑器的灰模场地。
- 房间版本或字段布局改变后应同步核对[联机说明](../Assets/code/Networking/README.md)、`ReplayWords` 和检查点尺寸。
- [主菜单与打包](Adventure.md)、[大肥鱼排练](BigFishMotion.md)、[克劳德排练](CloudeMotion.md) 可用于查看操作细节。[Assets/Docs](../Assets/Docs) 保存概要设计和网络规范，评估已实现功能时以对应版本的实际调用路径为准。
