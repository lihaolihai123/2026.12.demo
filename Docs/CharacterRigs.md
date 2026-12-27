# 角色预制体与衣物控制

## 当前战斗模型

各对战地图使用 [BigFish07](../Assets/EFStudio/BigFish07.prefab) 和 [Cloude07](../Assets/EFStudio/Cloude07.prefab)。两套预制体保留原始蒙皮、骨架、表情形态键和材质。编辑器里的预制体以 A 姿展示。开战后由 [FighterMotion](../Assets/Scripts/FighterMotion/FighterMotion.cs) 负责采样动作，每个角色实例各自持有骨架和过渡姿势。无需再挂 Animator 或衣物摆动组件。EFHeadFrame 读取头部朝向以更新面部光照。

[CloudeView](../Assets/Scripts/Unity/CloudeView.cs) 将各自根节点放在快照的脚底位置。[SheetRig](../Assets/Scripts/FighterMotion/SheetRig.cs) 读取骨长，按 [动作表](CombatSheets.md) 解算关节、鞋底和手型。双方姿势完成后执行一次 `one.ResolvePair(two)`，处理身体接触、裙层与头发。单独的演出角色只做自身解算。

[导入器版本 10](../Assets/Editor/DuelClothImport.cs) 为这两份模型的指定网格写入 TEXCOORD4。更新时要连同 [SoftPortrait](../Assets/EFStudio/SoftPortrait.shader) 和 [表面解算](../Assets/Scripts/FighterMotion/SheetRig.Surface.cs) 一起更新。如果沿用了旧导入缓存，请重新导入 `Assets/EFStudio/Models` 下的 BigFish07.fbx 和 Cloude07.fbx。检查裙腰固定区、背面标签和荷叶内衬。完整骨骼映射与重点帧见 [双人校对说明](CombatSheets.md)。

## 旧版预制体（保留供参考）

用 Git LFS 拉取模型和贴图，等待 Unity 导入完成。角色位于 [Assets/Prefabs/Characters](../Assets/Prefabs/Characters)。将预制体拖入 URP 场景并添加方向光。进入播放模式后，平移角色根物体或改变朝向即可观察裙摆惯性。直接拖入 FBX 会缺少预制体上的摆动组件。

| 预制体 | 动画与表情 | 衣物控制 |
| --- | --- | --- |
| [Cloude](../Assets/Prefabs/Characters/Cloude.prefab) | 原有控制器、12 个动作、43 个表情 | 16 条七节裙链和一条三节飘带。原动作已烘焙服饰曲线，额外惯性默认按 30% 混入 |
| [CloudeBindPose](../Assets/Prefabs/Characters/CloudeBindPose.prefab) | 同一角色的 A 姿，未挂控制器，可使用 Cloude.controller | 同上。单独使用时可增大 Baked Motion Mix |
| [BigFish](../Assets/Prefabs/Characters/BigFish.prefab) | A 姿，16 个表情，未挂动作控制器 | 8 条三节裙链和 3 条两节围裙链。围裙跟随相邻前裙，抬腿时前后裙根可避让 |
| [BigFishCombat](../Assets/Prefabs/Characters/BigFishCombat.prefab) | BigFish 的战斗变体，挂载独立的 [12 段动作和控制器](../Assets/Animations/Characters/BigFish)，待机时眨眼 | 动作包含裙摆和围裙根部旋转，另叠加轻量惯性 |

旧版对战使用 BigFishCombat。动作按克劳德的原始节奏转到大肥鱼的骨架，保留目标骨长并校正站立高度。战斗变体使用 [独立材质](../Assets/Materials/Characters/BigFish/Duel) 和 [战斗着色器](../Assets/Shaders/Characters/BigFishDuel.shader)，原始 A 姿预制体仍可单独使用。[操作说明](CloudeDuel.md#切换角色)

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

## 旧版预制体的摆动

[CharacterClothSway](../Assets/code/Characters/CharacterClothSway.cs) 在 LateUpdate 给服饰骨叠加旋转。Strength 控制整体强度，Frequency Hz 控制回弹速度，Max Angle 限制单链的惯性转角。BigFish 的抬腿避让另限 30°。禁用组件会撤销附加旋转，保留动画本身的姿势。运行时替换骨架后调用 ResetMotion() 重新收集骨链。

脚本只影响角色外观，不写入根运动、战斗判定或网络状态。没有布料自碰撞和场景碰撞。自定义大步幅、快速转身或极端姿势需要复查裙层与腿部、长发与衣袖的交叠。

## 素材说明

- 克劳德的 [头部、原发与角色设计](../Assets/Models/Characters/Cloude/CloudeHairSource.txt) 和 [动作署名](../Assets/Models/Characters/Cloude/CloudeMotionCredits.txt) 随模型保留。角色设计、头部及发片附非商业使用限制。
- 大肥鱼模型来自 Akazure / 银月风尘，原设参考 ZipZipPipe。[原文件说明](../Assets/Models/Characters/BigFish/BigFishSource.txt) 允许修改，禁止商用、付费内容以及涉及血腥、暴力等损害角色形象的内容。对外展示或发布格斗玩法前，请先向作者确认授权范围。
