# Cloude V7 战斗动作排练

## 在 Unity 中查看

打开 [CloudePreview.unity](../Assets/CloudeMotion/CloudePreview.unity)，选择根对象 **Cloude07 • Motion Preview**，点击 Play。完整排练为 36 秒，包含 28 种动作。场景单独使用秋谷索道站布景，不依赖战斗脚本。主菜单、构建列表、六张正式对战地图和已有的 Cloude06 预制体保持原样。

在 Inspector 中关闭「整套预览」即可单独选动作。使用「初始面朝左侧」检查换边，拖动「观察角度」检查侧面和背面。拖动进度可以暂停，再按「上一帧」「下一帧」以 1/60 秒为单位检查。单独预览转身时，角色会往返各转一次。单独播放受击倒地或起身时会循环到自身起点，完整衔接请看整套排练。

## 排练定位

| 起始时间 | 观察重点 |
| --- | --- |
| 2.32 秒 | 前手直拳，后手留在面颊旁 |
| 2.95 秒 | 前手接后手直拳，收势前跟进肘击 |
| 5.28 秒 | 拨挡和贯掌 |
| 9.72 秒 | 髋部先落地，肩背、头发和腰带随后下沉，手指松开 |
| 10.62 秒 | 屈髋侧转，撑掌提胸，脚跟移到身下，再抬起重心 |
| 12.68 秒 | 换边，前脚先换位，后脚跟进 |
| 15.15 秒 | 侧身蹬踢，脚跟领先 |
| 21.07 秒 | 提膝跃起，随后演示空中压掌和空中侧踹 |
| 26.37 秒 | 低位扫腿、回旋踢和腾身上勾 |
| 31.18 秒 | 第二次倒地，32.08 秒开始起身 |

[倒地与起身路径](../Assets/MotionKinematics/GroundPath.cs) 使用同一条时间线。需要延长倒地时长时可保持 `Down` 末帧，然后从 `Recover` 首帧继续。手腕和鞋跟按照场地坐标求解，服装随腿部姿势及地面高度变形。基准地面为角色脚下的水平面。长发下端仍有顶点直接受胸骨影响，触地时由 Soft Portrait 限制高度。

## 模型与导出

[Cloude07.prefab](../Assets/EFStudio/Cloude07.prefab) 来自迁移包的 `Cloude_EF_EEVEE_v7_MMD约束.blend`。保留 720 根骨骼、24 件蒙皮网格和 43 个表情形态。独立 [FBX](../Assets/EFStudio/Models/Cloude07.fbx) 使用原始 A 姿，不带动画剪辑。角色使用项目已有的 EFStudio 材质和头部受光组件。

重新导出时要从未播放动作的 V7 原稿开始，临时静音 MMD 约束。服饰的刺绣使用 Blender 中名为 `UVMap` 的那层，需放入 Unity 的 TEXCOORD0。其余裁片坐标保留。将头身的逐面角属性 `CL_NeckCoord` 拆成 `NeckRG` 和 `NeckBA`，依次写入 TEXCOORD2 与 TEXCOORD3。头发的绘制坐标保留在 TEXCOORD1。

## 接入方式

[动作时序](../Assets/CloudeMotion/Choreography.cs)、[步法](../Assets/CloudeMotion/Footwork.cs)、[格挡与手技](../Assets/CloudeMotion/GuardAndHands.cs)、[腿法与跳跃](../Assets/CloudeMotion/KicksAndJumps.cs) 和 [受击与收势](../Assets/CloudeMotion/Reaction.cs) 描述姿态。[CloudeRig](../Assets/CloudeMotion/CloudeRig.cs) 计算双手指节、手腕扭转、双脚、长发、裙摆和腰带。[Rehearsal](../Assets/CloudeMotion/Rehearsal.cs) 只负责展示用的位移和连招衔接。

```csharp
using Cloude.Motion;

// 从未改动的 Cloude07 实例建立一次绑定。
var rig = new CloudeRig(actor);

// 宿主完成位移后再采样。phase 为 0 到 1，clock 为连续秒数。
int face = facingRight ? 1 : -1;
actor.localRotation = UnityEngine.Quaternion.Euler(0, -90 * face, 0);
rig.Sample(MotionId.Jab, phase, clock, face);

// 退出预览时恢复初始姿态。
rig.Restore();
```

宿主负责移动、朝向、跳跃高度、攻击判定、硬直和取消时机。采样器不读取按键，也不写玩家根节点的位移。转身期间保持原朝向符号，转身结束后再换符号和模型朝向。连续攻击可参考 `Rehearsal.Pose` 的短时间混合，时长和动作重点都可以由新的战斗系统重定时。

## 动作索引

时长以每秒 60 帧为基准。强调帧从动作起点算起。前手直拳在第 6 帧达到击点，单次播放时保留整段回收。排练里的连招在强调帧后第 6 帧开始接续，接下来的两段动作重叠约 94 毫秒。正式对战的命中帧和取消窗口由宿主决定。

| 动作 | 枚举值 | 总帧数 | 强调帧 | 首次演示起始帧 |
| --- | --- | ---: | ---: | ---: |
| 迎敌呼吸 | `Breathe` | 240 | 54 | 1 |
| 滑步进身 | `StepIn` | 34 | 13 | 97 |
| 回撤 | `StepOut` | 37 | 14 | 269 |
| 侧身潜避 | `Duck` | 36 | 14 | 441 |
| 高位格挡 | `Cover` | 32 | 7 | 388 |
| 下段格挡 | `LowCover` | 40 | 11 | 477 |
| 拨挡 | `Parry` | 26 | 8 | 318 |
| 提膝跃起 | `Hop` | 49 | 22 | 1265 |
| 弓步前冲 | `Rush` | 24 | 9 | 1032 |
| 撤身 | `Retreat` | 26 | 10 | 1065 |
| 前手直拳 | `Jab` | 20 | 6 | 140 |
| 后手直拳 | `Cross` | 26 | 8 | 190 |
| 贯掌 | `Palm` | 34 | 11 | 332 |
| 进身肘 | `Elbow` | 33 | 11 | 204 |
| 低段截踢 | `LowKick` | 32 | 11 | 858 |
| 侧身蹬踢 | `SideKick` | 45 | 17 | 910 |
| 低位扫腿 | `Sweep` | 47 | 19 | 1583 |
| 踏步冲拳 | `Lunge` | 38 | 14 | 1112 |
| 腾身上勾 | `Rise` | 54 | 19 | 1737 |
| 旋身后踢 | `Spin` | 56 | 25 | 1648 |
| 空中压掌 | `AirPalm` | 51 | 21 | 1339 |
| 空中侧踹 | `AirKick` | 54 | 24 | 1414 |
| 卸力反架 | `GuardImpact` | 27 | 6 | 401 |
| 受创失衡 | `Stagger` | 34 | 7 | 536 |
| 侧仰倒地 | `Down` | 54 | 50 | 584 |
| 撑掌起身 | `Recover` | 70 | 34 | 638 |
| 收势致意 | `Salute` | 105 | 48 | 2032 |
| 轴转换边 | `Pivot` | 31 | 13 | 762 |

## 验证范围

[编辑模式测试](../Assets/CloudeMotion/Tests/CloudeMotionTests.cs) 检查独立采样、恢复绑定姿态、两侧转身衔接、跳跃和屈膝、握拳与松手、肩背落地、撑地手腕位置和独立预览场景，另有 V7 网格通道与脚踝控制器检查。测试只覆盖指定动作与采样点。更换模型、改变地面、接入受击中断或两人接触时，需要复查脚底、裙摆、手部遮挡和碰撞。
