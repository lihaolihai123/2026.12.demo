# 大肥鱼与克劳德 · 本地对战

在 Unity 6000.3.30f1 打开 [CloudeDuel.unity](../Assets/Scenes/CloudeDuel.unity)，点击 Play，再点一下 Game 窗口。主相机上的 Cloude Duel 在运行时生成两名角色。场景使用 Input System，默认本地双人。

## 切换角色

直接打开下列六张地图时，默认由 P1 操控大肥鱼，P2 操控克劳德。按 **F2** 切换 P1，按 **F3** 切换 P2 或电脑陪练。换人会重开整场并清空比分，允许双方选同一角色。按 **R** 或 **Tab** 时保留当前角色。要修改场景的默认阵容，在主相机的 Cloude Duel 组件中勾选或取消对应的 P1 Big Fish、P2 Big Fish。

两名角色共用普通攻击、连招、爆气与突破。当前只有大肥鱼可用终结技。新版联机请从 [MainMenu](Adventure.md) 进入，双方可以各自选角。旧版命令行联机入口保留克劳德镜像对战。

## 切换对战场景

在 Unity 的 Project 窗口进入 `Assets/Scenes`，双击下表中的场景，点击 Play 后再点一下 Game 窗口。换场地前先停止播放。角色在开始播放时生成。

| 场地 | 场景文件 |
|---|---|
| 街景（默认） | [CloudeDuel.unity](../Assets/Scenes/CloudeDuel.unity) |
| 神社庭院 | [SunsetShrine.unity](../Assets/Scenes/SunsetShrine.unity) |
| 赛博竞技场 | [CyberSakura.unity](../Assets/Scenes/CyberSakura.unity) |
| 罗马斗兽场 | [RomanColosseum.unity](../Assets/Scenes/RomanColosseum.unity) |
| 秋日索道（灰模，仅编辑器） | [AutumnCableway.unity](../Assets/Scenes/AutumnCableway.unity) |
| 秋日峡谷 | [AutumnGorge.unity](../Assets/Scenes/AutumnGorge.unity) |

五个 3D 场地沿用原有横向格斗规则和操作，使用透视相机。模型、贴图、材质和场地预制体放在 [Assets/Art/Arenas](../Assets/Art/Arenas) 的同名文件夹内。神社的飘落花瓣由 `FallingSakura.anim` 控制。赛博场地的 `Rear Deck` 和斗兽场的 `Stand Base` 用于遮住模型空隙，可以在对应场地预制体下单独关闭。主菜单选人页按 M 选图。本地可选原四张地图及已渲染的秋日峡谷，联机沿用原四张地图，由房主选图。

## 原版街景

本地对战时，街景主相机的 Orthographic Size 固定为 1.81，镜头保持在场地中央，命中和格挡时保留短暂震动。单人走动时，未操作的对手和脚下光圈保持原位。场地左右边界按窗口宽度调整，每侧预留 0.70 米，最远距中心 3.25 米。角色退到边界时停步，对手仍可自由靠近。

在 Game 窗口可直接预览 `Main Camera → Neon Street` 的[街景背景](../Assets/Art/Stages/NeonStreet.png)。要换图，在 [NeonStreet.mat](../Assets/Art/Stages/NeonStreet.mat) 的 Stage Image 槽中选择新贴图。背景按原比例铺满窗口，宽屏会裁掉部分上下画面，窄屏会裁掉左右两侧。建议让路面占图片底部约三分之一，以便角色站在路面上。

## 对战操作

按 **Tab** 切换 P2 与电脑陪练，切换时重开。小局结算后按 **N** 进入下一局。按 **R** 重开整场，清空比分和突破等级。**F1** 或 **Esc** 打开按键表并暂停，再按一次继续。

| 操作 | P1 | P2 |
|---|---|---|
| 左右移动 | A / D | ← / → |
| 跳跃 / 下蹲 | W / S | ↑ / ↓ |
| 按住格挡 | H | 0 |
| 刺拳 / 正踢 | J / K | 1 / 2 |
| 升龙 / 回旋踢 | U / I | 4 / 5 |
| 脉冲 | 空格 | 3 |
| 突破 | 按住 E | 按住 Enter |
| 爆气（本地） | L | 6 |
| 无量白饭（本地大肥鱼） | O | 9 |

双方选择相同角色时都使用该角色原色。通过血条和脚下光圈区分玩家，金色为 P1，蓝色为 P2。

**本地移动与攻击**　按向对手的方向前进，按反方向后退，松开即停。前进速度比后退快 20%。换向时两键短暂重叠，以后按下的方向为准。后退只移动，防御用 H（2P 用 0）。

- 向前走稳后按 J 出普通拳。前方向按下后的第 1 至 4 个战斗帧内按 J 出突进技，约 67 毫秒。2P 同理，使用方向键与 1。联网仍沿用按住前加拳的原操作。
- 走动出普通拳或正踢会向前踏一小步。前冲或后撤时提前按攻击或跳跃，第 8 帧执行。此时反向或下蹲也可以刹停。
- 地面收招最后 5 帧可预按跳跃。起跳时决定水平移动方向，空中松开方向键仍沿原方向落地。

P2 既可用键盘上排数字，也可用小键盘。跳过对手可换边，方向键始终对应屏幕方向。攻击每次松开再按。下蹲可避开高拳，正踢能命中蹲姿。

### 本地与联机进阶招式

好友房、在线大厅约战和排位均支持下表操作。联网双方都使用 1P 按键。前指朝对手的方向，换边后相反。

| 1P 输入 | 大肥鱼 | 克劳德 |
| --- | --- | --- |
| 快速双击前 / 后 | 前冲 / 跳撤 | 弓步前冲 / 撤身 |
| 前 + J | 冲撞 | 踏步冲拳 |
| S + J | 合拳下砸 | 进身肘 |
| S + K | 截腿 | 低位扫腿 |
| 跳起后 J / K | 空中俯冲拳 / 空中双蹬 | 空中压掌 / 空中侧踹 |
| 受击前按 H | 格挡卸力 | 拨挡 |

- 同方向两次按下相隔不超过 12 个战斗帧，中间要松开。前冲和后撤没有无敌时间，第 8 帧开始可用攻击、跳跃或格挡中断。
- 近身按 U 挑空，命中后 12 帧内按 W 跳追，起跳后马上按 J，命中再按 K。2P 对应 4 → ↑ → 1 → 2。也可直接 W + J 或 W + K。空中拳命中才能接空中踢，升龙与空中攻击共用四击上限和伤害衰减。对地攻击宜在起跳或下落时出手，跳得过高会挥空。
- 格挡起手前 4 帧接住攻击可免伤、免消耗防御并让对手短暂失衡。成功后可继续按住格挡，在反击窗口内按拳或踢反击。两次精准格挡尝试至少相隔 22 帧。提前长按仍为普通格挡，无法防住终结技。

### 混合连招

靠近对手，用 J 刺拳或 K 正踢起手。命中后，能量条旁会短暂出现「可追击」。看到提示就按下一招，也可在命中前最多 8 帧按下。衔接窗口为命中后 12 个战斗帧，打击停顿不消耗窗口。连续两个 J 要松开再按。

本地和联机模式都会依次保留最多两次追击输入，每次按键单独计时。挥空、被挡和终结招都会清除提前输入的追击。收招最后 6 帧（约 100 毫秒）可以预按下一次独立攻击，恢复后才会出招。按住格挡、暂停或窗口失去焦点会清空预存输入。

| 推荐路线 | 本地 P2 对应按键 | 本地未强化伤害 | 联机未强化伤害 |
|---|---|---:|---:|
| J → J → J → J | 1 → 1 → 1 → 1 | 31 | 仅本地 |
| J → J → U | 1 → 1 → 4 | 30.4 | 52.45 |
| J → K → I | 1 → 2 → 5 | 37.3 | 64.7 |
| K → J → U | 2 → 1 → 4 | 34.4 | 59.45 |
| J → U → I | 1 → 4 → 5 | 39.85 | 69.8 |
| J → J → K → I | 1 → 1 → 2 → 5 | 40.4 | 69.7 |
| J → J → K → 空格 | 1 → 1 → 2 → 3 | 41.5 | 73.55 |
| J → K → U → 空格 | 1 → 2 → 4 → 3 | 47 | 83.7 |

本地可用 **U → J → K** 直接追空，或用 **前 + J → U → J → K** 打四连击。升龙命中后按 J 或 K 会追跳出招，保留 W 手动追跳。升龙打空或被挡时不会自动追击。第三击升龙也能再接一击，最多四击。按 J 须逐次松开再按。

本地第四击、连招中的回旋踢或脉冲收尾，以及扫腿和空中踢会触发倒地。被挑空后未继续受击也会落地倒下。倒地 12 帧、起身 18 帧，期间不能行动，攻击不会排队，也不能被补刀或锁定为终结技目标。站稳后重新按键即可。击落前的冲击时间另外计算。

本地与联机都可用前 + J → U → W → J → K。跳跃不计入命中数，整套为四击。本地未强化伤害 46.65 点，联机未强化伤害 57.7 点。突破和爆气同时生效时每套 69.98 点，七套后还剩 10.14 HP。

本地满血 500 HP，连续吃七套 J → K → U → 空格，攻击者未强化时还剩 171 HP。即使每一击都叠加突破和爆气，每套最多造成 70.5 点伤害，七套后仍剩 6.5 HP。这个计算不含额外攻击和大肥鱼的终结技。

联机满血 300 HP 时，连续吃三套 J → K → U → 空格，攻击者未突破时剩余 48.9 HP。攻击者已突破时，每套最多造成 100.44 点伤害，第三套的前三击打完还剩 29.04 HP，最后一击才会击倒。

U 可将地面对手短暂打起，试试 U → I 或 K → U → 空格。常规地面连招的脉冲收尾消耗本地 20 蓝、联机 50 蓝。I、脉冲和任何第四击都需要完整收招。联机 J J U 和 K J U 仍在第三击收尾。每段伤害倍率依次为 100%、85%、70%、55%。没有命中、被挡或自己被打中就会断连。

联机时两人都用 P1 按键，房主统一计算段数和累计伤害。详见[联网说明](../Assets/code/Networking/README.md)。

### 试玩规则

- 先赢两局获胜。每局 100 秒，本地 500 HP，联机 300 HP。血量归零或时间结束时按剩余生命比较，平血或同时倒下不计分，继续加赛。每局恢复生命、能量和防御，重置计时、位置和未完成的突破进度。两人同帧出招可相互命中。
- 血条下方的分段条是防御。挡住普通拳脚消耗 25 点防御，挡住脉冲消耗 60 点。格挡承受本地 3%、联机 6% 的伤害。破防后硬直 72 帧，防御值为零时无法格挡。停止成功格挡一段时间后自动回防。
- 本地每局开局 0 蓝，最多 100。J、K、U、I 有效命中分别回 5、7、10、10 蓝。格挡、破防、挥空、挨打不回蓝。脉冲消耗 20 蓝，无回蓝。
- 爆气消耗 50 蓝，持续 8 秒，发动时起冷却 15 秒。伤害提高 25%，移速提高 20%，按 1.15 倍速缩短起手、连招起手和收招，拳脚回蓝增加 50%。突破与爆气的伤害倍率相乘。
- 大肥鱼满蓝在地面可行动或可追击时按 O（2P 按 9）立即清空蓝条并播放《无量白饭》。演出长 12.6 秒，冻结回合与技能计时。第 11.1 秒无视距离、格挡及增伤结算一次最大生命值的三分之一，最多扣至零。演出结束后回到对战或结算。
- 联机开局 50 能量。普通拳腿命中或被格挡回复 13，挥空不回复。消耗 50 释放中距离脉冲。
- 能量满 100 后可原地蓄力 3 秒。松开保留进度，蓄力中受击保留 90%。完成后消耗 50 能量，伤害提高 20%，脚下光圈变亮。每人每场限一次，后续小局保留加成。
- 陪练采用本地定时策略，会靠近、出招和防御。它与玩家共用一套命中、能量和受击规则。

### 编辑战斗界面

双击 [BattleHUD.prefab](../Assets/Prefabs/UI/BattleHUD.prefab) 可编辑整套 UGUI。也可在场景的 Hierarchy 展开 `BattleHUD`，直接在 Game 视图预览。根节点使用 Screen Space Overlay 和 Canvas Scaler，设计分辨率为 1920 × 1080。

| 预制体节点 | 用途 |
|---|---|
| `P1`、`P2` → `Portrait` → `Crop` → `Cloude` | Image 的 Source Image 是克劳德头像，大肥鱼头像由 Duel Hud 的 Big Fish Portrait 指定。右边的父节点已镜像 |
| `P1`、`P2` → `Vitals` | 选手名、血条、扣血残影、六段防御槽 |
| `P1`、`P2` → `Super` | 本地十段蓝条、爆气倒计时、终结技与追击提示 |
| `P1`、`P2` → `Move feedback`、`Hit streak` | 最近招式、命中结果、连续命中数和伤害 |
| `Clock`、`Match mode` | 倒计时、对战模式和快捷键 |
| `Battle FX` | 命中、格挡、脉冲及突破进度 |
| `Round intro`、`Pause`、`Result` | 开场、暂停按键表和结算 |

条形和斜框使用 Image 加 [DuelShape](../Assets/Scripts/Unity/DuelShape.cs)。在 Image 调顶部颜色，在 Duel Shape 调底色、左右斜度、分段数、间距和填充量。预览隐藏面板时，临时启用对象或将 Canvas Group 的 Alpha 改为 1，查看后恢复。运行时 [DuelHud](../Assets/Scripts/Unity/DuelHud.cs) 根据战斗状态更新数值。根节点的 Left、Right 字段保存组件引用，替换整个节点后需重新绑定。默认文字在运行时优先使用系统 Impact 和微软雅黑，若在 Text 中另选字体则保留该选择。

连续命中按相邻两次直接命中间隔不超过 1.1 秒统计，受到反击或攻击被挡会中断。HITS 和 DMG 只用于显示，不影响硬直和伤害。开场字样最多持续一秒，不锁定操作，打中时立即收起。

两侧共用一张[原创头像](../Assets/Art/UI/Battle/Cloude.png)，使用内置图像生成工具生成，仅用于界面。生成提示词如下。

> Create an original 1:1 square illustrated avatar asset for a polished anime fighting game HUD. Extreme closeup of the determined face of an adult female AI duel champion looking toward the right. Her vivid amber and honey-gold eyes with catchlights are the strong focal point, sharply angled lively brows, subtle confident smirk, sweeping burnt orange and copper bangs with creamy light reflections, tiny ivory starburst flower hair clip at the left edge. Three-quarter face turned slightly to the right in dynamic perspective. Both eyes visible. Eyes on horizontal midline, face occupies 95 percent of the image, crop top of head and chin, no torso. Clean cel-shaded Japanese arcade key art, sharp dark ink lines, rich warm saturated tones, peach skin, strong turquoise rim lighting at left, tiny sliver of dark teal background behind hair. Perfect legibility at thumbnail size. Edge-to-edge full bleed. Just the illustration. No text, no letters, no borders, no graphics, no UI, no logo, no watermark.


### 调试与扩展

[MatchController](../Assets/Scripts/Combat/MatchController.cs) 每次推进一个逻辑帧。两人先检查接触，再结算伤害。默认规则与对战场景的最小间距均为 0.76 米，场景单独配置初始站位、边界和速度。逻辑层不依赖 Unity。

本地和联机使用同一份 [LocalAttackTiming](../Assets/Scripts/Combat/LocalAttackTiming.cs) 调整前摇和收招。下表按每秒 60 个战斗帧计算，按键进入攻击的当帧为第 1 帧。首次判定指对手已在攻击范围内时最早能命中的一帧。格挡时打击停顿统一为 1 帧。

| 招式 | 起手首次判定 | 追击首次判定 | 挥空总帧 | 命中停顿 |
|---|---:|---:|---:|---:|
| J 刺拳 | 5 | 4 | 16 | 1 |
| K 正踢 | 8 | 5 | 23 | 2 |
| U 重直拳 | 10 | 6 | 26 | 2 |
| I 回旋踢 | 14 | 7 | 35 | 3 |
| 空格 脉冲 | 10 | 6 | 30 | 3 |

下表列出 [Strike](../Assets/Scripts/Contracts/Strike.cs) 里的基础战斗帧和判定区间。本地和联机对战按上表缩短起手和收招，保留命中区间。打开 Game 视图 Gizmos，勾选 Main Camera 上的 Show Boxes，绿色是受击区，红色是当前攻击区。

| 招式 | 总帧 | 命中帧 | 本地基础伤害 | 联机基础伤害 |
|---|---:|---:|---:|---:|
| 刺拳 | 29 | 11–14 | 10 | 17 |
| 正踢 | 43 | 19–24 | 14 | 24 |
| 重直拳 | 49 | 17–21 | 17 | 30 |
| 回旋踢 | 65 | 28–34 | 22 | 39 |
| 脉冲 | 49 | 18–24 | 24 | 46 |

[CloudeView](../Assets/Scripts/Unity/CloudeView.cs) 将位置和朝向交给[新版角色骨架](CharacterRigs.md#当前战斗模型)。前摇对齐首次有效判定，命中停顿冻结动作，收招按出招结果缩放。受击可以中断动作，破防后先倒地再起身。KO 后败者保持倒地姿态，胜者播放收势动作。

| 操作 | 大肥鱼 | 克劳德 V7 |
|---|---|---|
| J，连段中再按 J | 试探直拳、后手摆拳 | 前手直拳、后手直拳 |
| K，连段中按 K | 蹬踢、截腿 | 侧身蹬踢、低段截踢 |
| U | 鲸跃上勾 | 腾身上勾 |
| I | 回旋甩尾 | 旋身后踢 |
| 空格 | 双掌推山 | 贯掌 |

联机时房主按实际对战帧显示，客机自己的动作跟随回滚预测，对手按连续的播放帧采样。连段位置、受击时长和格挡反馈由原有战斗状态推导，不传输骨骼。没有独立战斗指令的预览动作和《无量白饭》单独演出仍可在各自场景查看。

在 Test Runner 的 EditMode 下运行 Cd.Combat.EditMode.Tests。在 Game 视图中观察判定框、命中特效和血条，检查换边后的攻击方向及伤害。用 F2、F3 检查同角色对战和换人重开。

旧版动作数据出处及改编记录见 [CloudeMotionCredits.txt](../Assets/Models/Characters/Cloude/CloudeMotionCredits.txt)。
