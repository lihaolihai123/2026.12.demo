# 对战接触特效与终结技转场

从 [主菜单](../Assets/Scenes/MainMenu.unity) 进入本地对战、陪练、教学或联机对战。**系统设置 → 减弱特效** 在主菜单与暂停菜单均可调。键盘方向键、手柄方向键、确认键或鼠标均可切换，偏好保存在本机 `Duel.ReduceEffects`。开启后保留动作、判定形状、光束和结果文字，关闭新增的全屏压黑、扭曲、挥击尾迹与额外闪光，减少飞屑。原片、游戏音量与操作时间不变。

## 对接范围

| 项目 | 主线 51206c5 | 本次接入 |
|---|---|---|
| 双人动作 | 两套角色各自取姿 | 共用 147 条基础条目和 20 条实战扩展。双方摆姿后解算裙发和身体接触。独立排练文件保留 |
| 命中与防御 | HUD 火花、文字、音效、震动和击停 | 保留声音、文字、震动和击停。近身特效读取腕、踝、肘、肩与防御前臂，落点固定在战场 |
| 终结技 | 主线时间表和两段原片 | 叠加手势、暗角、短切黑、折页或水波。原片帧号、对拼输入和伤害时间沿用主线 |
| 兼容性 | 主菜单、四张对战地图、本地与联机 | 场景、角色预制体、原始 FBX、网络字段、全局 URP 配置及依赖包保持不变。加入减弱档与场景级独立开关 |

第一次打开工程请等待资源导入。若角色沿用旧的导入缓存，按 [角色绑定说明](CharacterRigs.md#当前战斗模型) 对两个 07 模型重新导入，让导入器写入裙发接触所需的顶点通道。场景里的角色无需再挂一套解算组件。

## 战场反馈

| 结果 | 主要形状 | 观察点 |
|---|---|---|
| 轻命中 | 金橙色小星和定向短屑 | 8 帧。截腿跟随小腿高度 |
| 中、重命中 | 有受力方向的楔形亮线、半弧与压环 | 11、15 帧。上勾朝上，重砸向下，回旋踢跟随右脚 |
| 普通格挡 | 青色月牙盾向内压，碎光返回 | 11 帧。按住防御时静默，每次接触单独点亮 |
| 精准格挡 | 金白交叉线、收缩窄环和反向亮点 | 12 帧。中心亮线在前 6 帧内收完，给反击让位 |
| 破防 | 护盾裂开，碎片沿受力方向散出 | 18 帧。同一击不重复显示普通格挡 |
| 同招角力 | 两侧相向的双色弧，脚下滑尘 | 确认进入时触发一次。保留 7 帧相持、18 帧滑退，无伤害 |
| 互击 | 两处独立接触图形 | 保留两边战果。原镜头和拟音只取较重的一次 |
| 落地、倒地 | 脚下轻尘、贴地扁环 | 8、16 帧。倒地后的回弹和起身不重复触发 |
| 爆气、突破 | 外扩气浪、上升金线或熄灭碎屑 | 原有常驻气流保留。主动松开突破不冒受击光屑 |
| 空格脉冲 | 双手汇光、窄光束、盾前分流 | ActionFrame 12–34 显示，18–24 可判定。空放没有命中火花 |

表中帧数按每秒 60 帧折算。视觉余光在击停期间继续衰减，身体与服饰保持接触姿势。暂停时本地对战和转场停留在当前画面。联机菜单沿用主线的对战时钟。

[CloudeDuel](../Assets/Scripts/Unity/CloudeDuel.cs) 从本地 `EventRaised` 或联机 `FirstHit / SecondHit` 获取结果，保留伤害、连击、教学、手柄与停顿逻辑。双方 `Apply` 后统一调用 `ResolvePair`，再读取 [手脚和前臂](../Assets/Scripts/Unity/CloudeView.cs)。接触瞬间的世界位置固定下来。换边、换招或收到延迟记录时回退到确认位置附近。攻击方被精准格挡或发生互击时，当前状态可能已经切到受击，因此触点仍按事件中的招式取样。

每名攻击者在单个战斗帧最多形成一次接触。按局次清空的单调帧号分别记录双方接触与突破，允许互击和突破中止同时发生。联机只读取房主最近实际确认的结果，超过视觉寿命的旧记录不再补播。预测只影响动作、挥击和释放轨迹。查看 [同步实现](../Assets/code/Networking/DuelMovement.cs) 与 [状态机](../Assets/Scripts/Combat/Fighter.Impact.cs)。

## 两段终结技

满蓝指令见 [按键与连招](CloudeDuel.md)。在「新手教学」按 **F4** 进入第 9 课看大肥鱼，再按 **Tab** 切到第 10 课看克劳德。按 **V** 重播示范。玩家练习时在 0.8 秒内输入一次下前（大肥鱼）或下后（克劳德），按 **O** 确认。第 11 课可练防守。空格脉冲与满蓝终结技使用不同的表现流程。

| 时间 | 画面与结算 |
|---|---|
| 前摇 1–11 | 克劳德指尖聚墨，金线折出纸边。大肥鱼双掌聚水，脚下出现水环。第 5 帧起画面边缘逐步压至 15% |
| 前摇第 12 步 | 取战斗系统给出的结果。被挡、破防、打断、超距或闪避都不切黑。对拼撤去单人暗角，沿用原双圈和判胜 |
| 演出 T1 | 原场景采集或演出相机初始化后切黑一帧。收到较晚的确认帧时直接进入对应进度 |
| T2–11 | 「恕不续写」沿金色书脊打开，短边 1080 像素时折痕位移上限 8 像素。「无量白饭」产生向外扩散的折射波，位移上限 12 像素 |
| T12 起 | 完全移除入场转场。克劳德 T394 结算、T590 结束。大肥鱼 T834 结算、T924 结束 |
| 结束前后各 4 帧 | 轻微暗角衔接战场。回场时按最新快照重取双人姿势，避免残留蓄势动作。跳过、重开、断线、卸载或异常退出时直接清除 |

[FinisherTransition](../Assets/Scripts/Unity/FinisherTransition.cs) 读取 `IFinisherView`。克劳德使用 [BookPlayback](../Assets/Scripts/Unity/BookPlayback.cs) 已采集好的 16∶9 画面，只在 RawImage 上应用 [折页材质](../Assets/Scripts/Unity/Resources/DuelBookFold.shader)。大肥鱼只对 [RicePlayback](../Assets/Scripts/Unity/RicePlayback.cs) 当前演出镜头登记 URP 通道，透明物之后和后处理之前采样 [水波](../Assets/Scripts/Unity/Resources/DuelRiceWave.shader)。当前颜色与输出分离，后续通道读取替换的颜色句柄。普通战斗不登记这个通道。移动平台、低着色器档或缺少对应着色器时，用无输入拦截的 [几何遮罩](../Assets/Scripts/Unity/DuelVeil.cs) 代替折射。完整档保留 T1 切黑。菜单画布排序 200，始终位于演出和遮罩上方。

## 参数与开销

- 做开销对照时，可在对战相机的 `CloudeDuel` 组件分别勾选 **Use Legacy Hit Effects**（沿用原 HUD 接触效果）和 **Skip Finisher Transition**（跳过额外压暗与扭曲）。两个选项默认关闭，进场时读取。它们与玩家的减弱档独立。
- [DuelVfxProfile](../Assets/Scripts/Unity/DuelVfxProfile.cs) 管颜色、方向、寿命与减弱档。[DuelVfx](../Assets/Scripts/Unity/DuelVfx.cs) 保留 16 个接触和能量槽、4 个地面槽、每人 6 个挥击采样点。优先回收快消失的余光。
- [接触图形](../Assets/Scripts/Unity/DuelVfx.Impact.cs) 与 [持续动作](../Assets/Scripts/Unity/DuelVfx.Motion.cs) 共用 [DuelStrokes](../Assets/Scripts/Unity/DuelStrokes.cs) 的一张动态网格，容量 3072 个四边形。索引只写一次，每次上传使用中的顶点。没有可见特效时停用渲染器。[笔触着色器](../Assets/Scripts/Unity/Resources/DuelStrokes.shader) 不支持时启用原 HUD 火花、光束与落尘。
- 对战规则、Fusion 包结构、全局时间倍率和画质配置不随显示档位改变。建议在同一场地和分辨率复现同一套输入，对比完整档与减弱档。预热后分别检查 CPU、GPU、GC、过绘和峰值帧。原方案的 CPU P95 增量 0.25 ms、普通效果 GPU 0.6 ms、转场 GPU 1.2 ms 与持续特效 0 B/帧均为目标，需在目标设备实测。

## 人工复核

1. 在神社庭院、赛博竞技场、罗马斗兽场、秋日峡谷分别看明暗对比和相机跟随。用 J、I 与脉冲对照挥空、命中、格挡、精准格挡和破防。互击看两处火花，同招角力看接触后无扣血。
2. 双方互换角色、同角色镜像、贴墙和跳过对手。按 [动作校对说明](CombatSheets.md) 查看 C07 F43–49、M01 和 B02 F16、16.5、21.5、22，切换减弱档观察衣物和关节。
3. 终结技分别检查最后一步打断、格挡、躲避、对拼平局和胜出。观察 T1、T6、T12、结算和片尾。对照跳过、菜单暂停、换人重开和场景退出，检查相机、灯光、音轨和暗角恢复。
4. 房主和客机分别检查延迟确认、连续重复包、跳过前 12 帧、断线及换局。确认没有重复命中反馈，比分、血量、防御、能量和操作机会一致。

已更新 [实战播放检查](../Assets/Tests/SheetPlayback/DuelLiveMotionTest.cs)、[招式与状态切换检查](../Assets/Tests/EditMode/SheetMotionTests.cs) 和 [落地受击检查](../Assets/Tests/EditMode/ImpactResponseTests.cs)。本次只做源码、资源引用与版本检查。未启动 Unity、构建客户端、运行测试、联机实测或采集性能数据。

## 开发参考

Unity 技能中的 `character-motion.md`、`game-feel.md` 和 `vfx.md` 用于动作层次、时机与资源复用。项目沿用已有的战斗帧、镜头和 HUD 色板。实现对照 Unity 6000.3 的 [Mesh.SetVertexBufferData](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Mesh.SetVertexBufferData.html)、[按相机注入渲染通道](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/customize/inject-render-pass-via-script.html)、[Render Graph 的 Blit](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/render-graph-blit.html)，以及工程安装的 URP 17.3 BlitWithMaterial 示例。
