# 大肥鱼 BigFish07 动作排练

## 在 Unity 中看动作

打开 [BigFishPreview.unity](../Assets/BigFishMotion/BigFishPreview.unity)，选中场景根对象 **BigFish07 • Motion Preview**，点击 Play。默认播放 36 秒的排练，包含 26 种动作。场景只放置大肥鱼和秋谷布景，未加入主菜单或构建列表。

在 Inspector 取消“整套预览”即可单独选择动作。“初始面朝左侧”决定播放起点。单独选择“换边转步”时，角色会在站稳后反向转回，整个循环为 4 秒。调整“观察角度”可查看模型的背面及侧面。暂停后拖动“时间进度”或逐帧检查，“定位至动作强调帧”可跳到该动作最清楚的姿势。预览的单步是 1/60 秒，运行时可以任意时刻取样。

## 排练定位

| 起始时间 | 观察重点 |
| --- | --- |
| 2.38 秒 | 试探直拳，前肩带动肘腕，后手护颊 |
| 3.05 秒 | 直拳接摆拳，再双掌推开 |
| 9.00 秒 | 先失衡，髋部先触地，肩背和头发随后落下，手指松开 |
| 9.95 秒 | 视线和胸肩领先，手掌承重，两脚依次回收到身下 |
| 12.18 秒 | 转步换边，前后脚交替承重 |
| 14.63 秒 | 蹬踢，重心留在支撑腿 |
| 20.58 秒 | 蹬地腾跳，再演示空中拳、双脚蹬踢 |
| 24.42 秒 | 直拳、摆拳、合拳下砸 |
| 26.05 秒 | 转身甩尾，随后演示鲸跃上勾 |
| 29.98 秒 | 第二次倒地，30.93 秒开始起身 |

[倒地与起身路径](../Assets/MotionKinematics/GroundPath.cs) 使用同一条时间线。需要延长倒地时长时可保持 `Down` 末帧，然后从 `Recover` 首帧继续。手腕和鞋跟按照场地坐标求解，服装随腿部姿势及地面高度变形。基准地面为角色脚下的水平面。鲸尾、围裙、裙身与后发分别跟随身体运动。

## 接入其他战斗系统

[BigFish.Motion](../Assets/BigFishMotion/BigFish.Motion.asmdef) 不引用对战程序集或输入系统。调用方提供动作、归一化进度、连续的表演时钟（秒）和朝向。时钟控制待机呼吸、眨眼及装饰摆动，停顿时可以冻结时钟和动作进度。无需绑定 Animator、控制器或旧动作资源。

每个 [BigFish07](../Assets/EFStudio/BigFish07.prefab) 实例从原始 A 姿创建一次独立的 [BigFishRig](../Assets/BigFishMotion/BigFishRig.cs)。由宿主处理角色位置和朝向。以下示例假定宿主根物体没有旋转和缩放，双方沿本地 X 轴交战，摄像机在负 Z 侧。

```csharp
using BigFish.Motion;
using UnityEngine;

// 生成角色时初始化一次。visual 是预制体实例的根节点。
var rig = new BigFishRig(visual);
visual.localPosition = Vector3.up * rig.SoleOffset;

// 每帧由宿主提供 sign、progress 和 clockSeconds。
int sign = faceRight ? 1 : -1;
visual.localRotation = Quaternion.Euler(0, -90 * sign, 0);
rig.Sample(MotionId.Paw, progress, clockSeconds, sign);

// 需要恢复原始骨架和表情时调用 rig.Restore()。
```

- [Choreography](../Assets/BigFishMotion/Choreography.cs) 定义动作目标和自然演出时长。Info 的 accent 是强调姿势出现的参考秒数，不包含伤害或攻击框。新系统可以把起手和收招分段缩放，让强调姿势对齐实际命中时刻。
- 可用 Choreography.Read 读取两组姿势，再用 FishPose.Blend 和 rig.Apply 进行短过渡。连拳的例子在 [Rehearsal](../Assets/BigFishMotion/Rehearsal.cs)。演示中的顺序、步幅、跳跃高度只在排练时使用。
- 角色的腿、前臂和手指通过骨骼求解。衣摆与围裙根据腿部方向分区展开，头发、鲸尾和饰带由姿势及时间函数驱动。运行时可以从任意时间点重采样。没有接入物理布料或场地碰撞。
- 播放 Pivot 时固定起始 sign 和 visual 的 Y 轴朝向。动作结束后，在下一帧同时翻转两者，即可从对侧待机继续。排练也提供一种保持父级不动的写法，通过 Rehearsal.Cue.reversed 表示反方向。两种方法选其一，避免重复旋转。原模型的 EFHeadFrame 继续负责面部受光。
- Choreography.FlightHeight 返回示例根节点高度，单位为米。宿主已提供跳跃高度时，只需调用 rig.Sample。轻拳的姿态强调点在 0.100 秒，动作采样不等待第二次输入。
- 现有对战场景、按键、受击判定、连招、网络同步均沿用原配置。替换宿主时需要独立验证实际判定、受击中断和双方近身遮挡。

## 动作索引

时长以每秒 60 帧为基准。强调帧从动作起点算起。前手直拳在第 6 帧达到击点，单次播放时保留整段回收。排练里的连招在强调帧后第 6 帧开始接续，接下来的两段动作重叠约 94 毫秒。正式对战的命中帧和取消窗口由宿主决定。

| 动作 | 枚举值 | 总帧数 | 强调帧 | 首次演示起始帧 |
| --- | --- | ---: | ---: | ---: |
| 呼吸与重心 | `Breathe` | 240 | 61 | 1 |
| 垫步进身 | `StepIn` | 32 | 12 | 101 |
| 撤步 | `StepOut` | 36 | 14 | 277 |
| 沉身闪躲 | `Duck` | 39 | 15 | 388 |
| 高位抱架 | `Cover` | 35 | 8 | 332 |
| 沉肩护肋 | `LowCover` | 43 | 12 | 427 |
| 腾跳 | `Hop` | 48 | 21 | 1236 |
| 前冲 | `Rush` | 25 | 10 | 996 |
| 跳撤 | `Retreat` | 28 | 11 | 1031 |
| 试探直拳 | `Paw` | 22 | 6 | 144 |
| 后手摆拳 | `Answer` | 27 | 8 | 196 |
| 双掌推山 | `DoublePalm` | 38 | 13 | 210 |
| 合拳下砸 | `Hammer` | 46 | 18 | 1492 |
| 截腿 | `ShinTap` | 28 | 9 | 831 |
| 蹬踢 | `FinKick` | 42 | 15 | 879 |
| 鲸跃上勾 | `Breach` | 58 | 21 | 1653 |
| 回旋甩尾 | `TailSweep` | 54 | 25 | 1564 |
| 冲撞 | `HeadRush` | 35 | 14 | 1082 |
| 空中俯冲拳 | `AirPaw` | 48 | 20 | 1309 |
| 空中双蹬 | `AirKick` | 53 | 23 | 1381 |
| 失衡退让 | `Stagger` | 37 | 8 | 489 |
| 格挡卸力 | `GuardImpact` | 29 | 6 | 346 |
| 失足倒地 | `Down` | 57 | 52 | 541 |
| 侧撑起身 | `Recover` | 76 | 36 | 598 |
| 甩尾得意 | `Proud` | 112 | 56 | 1966 |
| 换边转步 | `Pivot` | 33 | 14 | 732 |

## 验证范围

[编辑模式测试](../Assets/BigFishMotion/Tests/BigFishMotionTests.cs) 检查独立采样、恢复绑定姿态、两侧转身衔接、跳跃和屈膝、握拳与松手、肩背落地、撑地手腕位置和独立预览场景。测试只覆盖指定动作与采样点。更换模型、改变地面、接入受击中断或两人接触时，需要复查脚底、裙摆、手部遮挡和碰撞。
