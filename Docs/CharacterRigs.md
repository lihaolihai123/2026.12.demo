# 角色预制体与衣物控制

用 Git LFS 拉取模型和贴图，等待 Unity 导入完成。角色位于 [Assets/Prefabs/Characters](../Assets/Prefabs/Characters)。将预制体拖入 URP 场景并添加方向光。进入播放模式后，平移角色根物体或改变朝向即可观察裙摆惯性。直接拖入 FBX 会缺少预制体上的摆动组件。

| 预制体 | 动画与表情 | 衣物控制 |
| --- | --- | --- |
| [Cloude](../Assets/Prefabs/Characters/Cloude.prefab) | 原有控制器、12 个动作、43 个表情 | 16 条七节裙链和一条三节飘带。原动作已烘焙服饰曲线，额外惯性默认按 30% 混入 |
| [CloudeBindPose](../Assets/Prefabs/Characters/CloudeBindPose.prefab) | 同一角色的 A 姿，未挂控制器，可使用 Cloude.controller | 同上。单独使用时可增大 Baked Motion Mix |
| [BigFish](../Assets/Prefabs/Characters/BigFish.prefab) | A 姿，16 个表情，未挂动作控制器 | 8 条三节裙链和 3 条两节围裙链。围裙跟随相邻前裙，抬腿时前后裙根可避让 |

两人均使用 Generic 和独立 Avatar。朝向为 +Z，Root 在地面，Hips 控制骨盆。以米为单位，含头发的装配高度约 1.70 米和 1.75 米。身体、四肢、手指共 53 条主骨路径一致。静止角度和身材不同，跨角色复用 Generic 曲线时需校正关节角度和脚底位置。单顶点最多 4 个骨骼权重。保留顶点色和第二套 UV，供克劳德礼服着色器使用。

## Cloude 头部

Cloude 与 CloudeBindPose 采用 SheepyLord 的 Claude.pmx 头部。脸、眉眼、耳朵及口腔并入 CloudeBody，沿颈部共边连接身体。形态键前 31 项保持原顺序和名称，原动作继续使用眨眼、眉形和口型。其余 12 项补充 PMX 表情。部分旧口型和视线已按新脸重新适配，变形幅度会与旧头不同。

CloudeMarigold 使用 CloudeFace 及 CloudeFaceGlow。第二套 UV 的负 X 值标识新脸贴图区域，重新导入时请保留模型自带的 UV 和顶点色。

## 裙下灯笼裤

两件灯笼裤均为独立蒙皮网格。它们跟随腰、髋、腿部原有骨骼，单顶点至多四个权重。原有的裙摆惯性仍由 CharacterClothSway 控制。

| 角色 | Unity 子物体 | 服装与材质 |
| --- | --- | --- |
| Cloude、CloudeBindPose | Lining | 金盏花款。奶油色蓬褶、金橙腰带、花结和金边荷叶裤口。沿用 CloudeMarigold，保留顶点色和第二套 UV |
| BigFish | BigFishBloomers | 海浪款。靛蓝裤身、贝壳扣、鱼尾结、珠饰和白色扇贝边。BigFishBloomers 材质通过 Characters/Bloomers 读取顶点色，保留原袜和鞋 |

Cloude 的旧咖色打底裤已替换。两份 Cloude FBX 均省略了被裤身完全覆盖的 3,216 个身体三角面，使用时请保持 Lining 开启。换成更短的衣物时，请从完整 Blender 工程重新导出。BigFish 的灯笼裤覆盖在原连裤袜外。

检查单件时可在预制体副本上只显示对应的 Skinned Mesh Renderer。两件都使用骨骼蒙皮，未启用布料碰撞。深蹲、踢腿及交叉步时，Cloude 的裤脚内侧可能与腿接触。BigFish 的腰部与原裙内衬局部重叠。

## 调节摆动

[CharacterClothSway](../Assets/code/Characters/CharacterClothSway.cs) 在 LateUpdate 给服饰骨叠加旋转。Strength 控制整体强度，Frequency Hz 控制回弹速度，Max Angle 限制单链的惯性转角。BigFish 的抬腿避让另限 30°。禁用组件会撤销附加旋转，保留动画本身的姿势。运行时替换骨架后调用 ResetMotion() 重新收集骨链。

脚本只影响角色外观，不写入根运动、战斗判定或网络状态。没有布料自碰撞和场景碰撞。自定义大步幅、快速转身或极端姿势需要复查裙层与腿部、长发与衣袖的交叠。

## 素材说明

- 克劳德的 [头部、原发与角色设计](../Assets/Models/Characters/Cloude/CloudeHairSource.txt) 和 [动作署名](../Assets/Models/Characters/Cloude/CloudeMotionCredits.txt) 随模型保留。角色设计、头部及发片附非商业使用限制。
- 大肥鱼模型来自 Akazure / 银月风尘，原设参考 ZipZipPipe。[原文件说明](../Assets/Models/Characters/BigFish/BigFishSource.txt) 允许修改，列出商用、付费和内容限制。本次仅接入独立角色资源，未接入战斗场景或绑定格斗动作。用于具体内容、对外发布或另行分发前，请核对原作者的使用范围。
