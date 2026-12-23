# 大肥鱼 BigFish07 动作排练

## 在 Unity 中看动作

打开 [BigFishPreview.unity](../Assets/BigFishMotion/BigFishPreview.unity)，选中场景根对象 **BigFish07 • Motion Preview**，点击 Play。默认播放 36 秒的排练，包含 26 种动作。场景只放置大肥鱼和秋谷布景，未加入主菜单或构建列表。

在 Inspector 取消“整套预览”即可单独选择动作。“初始面朝左侧”决定播放起点。单独选择“换向转身”时，角色会在站稳后反向转回，整个循环为 4 秒。调整“观察角度”可查看模型的背面及侧面。暂停后拖动“时间进度”或逐帧检查，“定位至动作强调帧”可跳到该动作最清楚的姿势。预览的单步是 1/60 秒，运行时可以任意时刻取样。

## 值得逐帧检查的位置

| 起始时间 | 动作 | 观察重点 |
|---|---|---|
| 0.00 秒 | 战斗待机 | 双手握拳，后拳稍高，拇指压在弯曲的手指外侧。只有双掌推开时松拳 |
| 2.20 秒 | 换向转身 | 视线和肩线先转，前脚换位后再由后脚跟进，发尾与鲸尾延迟摆回 |
| 3.27 秒、11.52 秒 | 左右跳跃 | 蹬地、两腿错开收起、伸腿找地、前脚先着地、屈膝缓冲 |
| 13.07 秒 | 试探小拳 | 前臂带拳内旋，拳面顺着前臂，出拳后收回护架 |
| 13.60 秒、14.88 秒 | 连续攻击 | 两拳交替，随后分成双掌和双手下砸两种收尾 |
| 20.58 秒、24.43 秒 | 鲸跃升龙 | 肩、肘、拳的出力顺序，收拳经过面部时的手部轨迹 |
| 22.20 秒 | 鲸尾横扫 | 转满一周，在原朝向站稳 |
| 27.85 秒 | 双脚飞踹 | 蹬伸时膝盖始终沿腿的弯曲平面运动 |
| 30.03 秒、30.87 秒 | 受击倒地、倒地起身 | 肩背着地，尾鳍侧摆，收腿后双脚重新接住重心。Down 末帧可以保持，随后从 Recover 首帧继续 |

[手部与姿态](../Assets/BigFishMotion/Gesture.cs)、[转身](../Assets/BigFishMotion/Turning.cs)、[跳跃](../Assets/BigFishMotion/Jumping.cs) 分别保存动作曲线。手指、拇指、鞋底、裙摆、头发和鲸尾的骨骼求解位于 [BigFishRig](../Assets/BigFishMotion/BigFishRig.cs)。所有距离都按当前 BigFish07 模型标定，换模型后需要重新检查。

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
- Choreography.FlightHeight 返回示例根节点高度，单位为米。宿主已提供跳跃高度时，只需调用 rig.Sample。轻拳的姿态强调点在 0.078 秒，动作采样不等待第二次输入。
- 现有对战场景、克劳德、按键、受击判定、连招、网络同步均沿用原配置。替换宿主时需要独立验证实际判定、受击中断和双方近身遮挡。

## 动作目录

| 用途 | MotionId |
|---|---|
| 待机、前行、后退、换向转身 | Breathe、StepIn、StepOut、Pivot |
| 下蹲、护头、蹲防 | Duck、Cover、LowCover |
| 跳跃落地、前冲、后撤 | Hop、Rush、Retreat |
| 交替轻拳、双掌推开、双手下砸 | Paw、Answer、DoublePalm、Hammer |
| 踢脚踝、蹬腿 | ShinTap、FinKick |
| 鲸跃升龙、鲸尾横扫、头槌 | Breach、TailSweep、HeadRush |
| 空中轻踢、双脚飞踹 | AirPaw、AirKick |
| 受击、格挡受力、受击倒地、倒地起身、得意 | Stagger、GuardImpact、Down、Recover、Proud |

## 检查范围

在 Unity Test Runner 的 EditMode 中运行 BigFishMotionTests，检查取样、恢复 A 姿、双向换脚、转身接续、跳跃分段、膝盖连续性、握拳与开掌、倒地与起身衔接和独立场景。针对 BigFish07 的裙摆检查覆盖左右两侧各 1,285 个独立动作样本，按 60 Hz 采样且包含端点。检查了裙身下部与腿袜、鞋和围裙的三角面交叉，排除原模型腰头缝合区域。另外，逐帧检查了 2,160 帧排练中裙身下部与腿袜、鞋、围裙的关系，以及两只手之间、手与裙身、围裙、头部、上衣、头发和饰件之间的网格交叉。需要对新加入的动作组合、角色间接触和不同骨架另作检查。
