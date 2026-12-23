# Cloude V7 战斗动作排练

## 在 Unity 中查看

打开 [CloudePreview.unity](../Assets/CloudeMotion/CloudePreview.unity)，选择根对象 **Cloude07 • Motion Preview**，点击 Play。完整排练为 36 秒，包含 28 种动作。场景单独使用秋谷索道站布景，不依赖战斗脚本。主菜单、构建列表、六张正式对战地图和已有的 Cloude06 预制体保持原样。

在 Inspector 中关闭「整套预览」即可单独选动作。使用「初始面朝左侧」检查换边，拖动「观察角度」检查侧面和背面。拖动进度可以暂停，再按「上一帧」「下一帧」以 1/60 秒为单位检查。单独预览转身时，角色会往返各转一次。单独播放受击跪地或起身时会循环到自身起点，完整衔接请看整套排练。

| 预览时刻 | 动作重点 |
| --- | --- |
| 0.00 秒 | 前手放松测距，手心向下。后手较高，护住面颊。呼吸、眨眼与指尖有各自的节奏 |
| 2.15 秒 | 视线先行，双脚先后换位，后发和裙角稍后回稳 |
| 3.08 秒 | 向左提膝跳，前脚找地，后脚跟上，再屈膝卸力 |
| 5.48 秒 | 连续滑步、前冲与后撤 |
| 9.60 秒 | 高位护架、引手拨挡、沉身下蹲和低位护架 |
| 12.72 秒 | 前手刺拳，约 76 毫秒到伸展重点 |
| 13.37 秒 | 刺拳接后手直拳和贯掌，随后演示接顶肘及双掌 |
| 16.90 秒 | 低踢、侧蹬和扫腿。屈膝时前裙折下，伸腿时下摆跟随小腿 |
| 19.77 秒 | 弧步升拳和回旋踢，回旋时支点靠近后脚前掌 |
| 22.47 秒 | 换边拨挡和反击 |
| 25.67 秒 | 正向跳跃、空中劈掌和腾空飞踢 |
| 29.57 秒 | 格挡受力、后仰、沉膝及起身 |
| 32.65 秒 | 收势行礼，接回起始呼吸循环 |

侧身蹬踢、回旋蹬踢和腾空飞踢在提膝后逐渐勾脚。脚底朝向由求解后的小腿方向决定，脚跟先出，屈膝回收后再恢复站姿。低位点踢与扫腿保留各自的脚型。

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

下表表示单独动作的原始时长。强调时刻是美术用的关键姿态，快速连段可以缩短收招段。

| 动作 | 枚举值 | 时长（毫秒） | 强调时刻（毫秒） |
| --- | --- | ---: | ---: |
| 战斗待机 | `Breathe` | 4000 | 1370 |
| 换步转身 | `Pivot` | 516 | 251 |
| 滑步前进 | `StepIn` | 535 | 207 |
| 滑步后撤 | `StepOut` | 586 | 254 |
| 疾进 | `Rush` | 388 | 171 |
| 闪退 | `Retreat` | 397 | 150 |
| 沉身下蹲 | `Duck` | 604 | 236 |
| 高位护架 | `Cover` | 656 | 222 |
| 低位护架 | `LowCover` | 642 | 215 |
| 引手拨挡 | `Parry` | 457 | 123 |
| 提膝跃起 | `Hop` | 903 | 423 |
| 前手刺拳 | `Jab` | 273 | 76 |
| 后手直拳 | `Cross` | 334 | 102 |
| 贯掌 | `Palm` | 424 | 143 |
| 近身顶肘 | `Elbow` | 485 | 163 |
| 低位点踢 | `LowKick` | 367 | 126 |
| 侧身蹬踢 | `SideKick` | 553 | 202 |
| 下盘扫腿 | `Sweep` | 580 | 238 |
| 踏步双掌 | `Lunge` | 523 | 167 |
| 弧步升拳 | `Rise` | 818 | 235 |
| 回旋蹬踢 | `Spin` | 798 | 352 |
| 空中劈掌 | `AirPalm` | 746 | 300 |
| 腾空飞踢 | `AirKick` | 776 | 318 |
| 格挡受力 | `GuardImpact` | 412 | 109 |
| 受击后仰 | `Stagger` | 395 | 84 |
| 单膝跪地 | `Down` | 822 | 636 |
| 撑膝起身 | `Recover` | 710 | 324 |
| 收势行礼 | `Salute` | 2380 | 1130 |

## 验证范围

项目里的 [编辑模式测试](../Assets/CloudeMotion/Tests/CloudeMotionTests.cs) 覆盖模型通道、左右朝向、独立采样、转身连续性、脚踝与脚尖控制器、跳跃、手掌、跪地恢复及独立场景。Unity 录制时按 60 fps 逐帧检查了 24 个网格在镜头中的上下边界。

另外在 Blender 5.3.1 中比较了从左右两种初始朝向开始的完整排练。每种朝向 2,160 帧，检查腿及鞋与主裙和衬裙、腰部饰带下段与主裙、手与脸和衬衣、手及袖口与主裙和前发束，共 11 组指定区域。两次排练在这些区域均没有检出三角面相交。检测范围限于选定区域和这套时序，未覆盖所有布层之间的接触、速度变化或以后由战斗系统自由混合的新姿态。
