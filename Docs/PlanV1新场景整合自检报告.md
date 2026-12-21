# Plan V1 新场景整合自检报告

日期：2026-12-18

## 已完成

- 从旧 `CloudeDuel` 场景复制为独立 `Assets/Scenes/PlanV1Duel.unity`，仅将旧战斗控制器替换成 Plan V1 控制器。
- 复用旧场景的角色 prefab、街景背景 `MeshRenderer` 与 `DuelHud`，并保留 `Assets/Scenes/CloudeDuel.unity` 原规则入口。
- 将 Plan V1 场景排在 Build Settings 第一项，并把 Windows 构建菜单的入口指向新场景。
- 输入改为旧版本地键位：P1 使用 A/D、W/S、H、E、J/K/U/I、Space；P2 使用方向键、0、Enter、1/2/4/5/3。Tab 切换 CPU，F1/Esc 暂停说明，N 下一局，R 重开。
- 旧 HUD 的生命条按新模拟器 1000 HP 归一化；角色动画通过旧 `CloudeView` 显示，新模拟器仍独立决定位置、攻击阶段、命中、格挡、资源和回合结果。
- 删除了先前的错误屏幕录制文件；本次没有录制视频。

## 静态检查

- 新场景的组件脚本 GUID、旧角色 prefab、背景 renderer 和 HUD 引用均已逐项比对。
- 旧场景仍引用原 `CloudeDuel` 组件。
- Build Settings 中 Plan V1 场景位于旧场景之前。
- 输入适配代码包含旧版两名玩家的主要按键；HUD 使用配置的生命值上限。

## 未能完成的验证

Unity Editor 命令行编译/打开场景未能完成：根项目被一个已打开的 Unity 实例锁定；使用临时验证副本时，Unity Licensing 初始化停在 `Licensing is not yet initialized`。因此本报告不把场景加载、运行画面、完整键位实测或 Windows 构建标记为通过。请在当前 Unity Editor 完成脚本导入后打开 `PlanV1Duel` 场景；若 Console 有编译错误，需据错误继续修正。

独立飞行物、完整招式动画与完整策划案其余系统仍未接入，详见 `AI娘的奇妙冒险-PlanV1战斗白模试玩说明.md`。

## 角色 prefab 缺失引用修复补充

- 控制器字段增加 `FormerlySerializedAs("fighter")`，可兼容从旧 `CloudeDuel` 组件保留下来的序列化字段名。
- 场景生成工具改为通过 `SerializedObject` 显式写入 `fighterPrefab`、背景与 HUD 引用，并标记场景保存。
- `PlanV1Duel.unity` 当前包含 Cloude prefab 的 GUID/fileID；静态校验通过。
- 运行时缺少 prefab 时现在会显示带 Inspector 赋值路径的错误信息。
- 受 Unity Editor 批处理许可初始化问题影响，本次仍未能在 Unity 内实际启动场景验证。

## 角色动画状态连接修复补充

- `DuelFighterFrame` 增加独立移动方向；移动快照现在区分朝向和行进方向，旧 `CloudeView` 可正确选择 `Advance`/`Retreat`。
- Plan V1 的持续移动、格挡、下蹲状态现在递增动作帧，动画采样不再停在片段第一帧。
- 未格挡的普通命中现在进入 12 帧受击硬直并回到 Idle/Jump；重击仍进入倒地；致死命中进入 Dead。
- Cloude 资源的 FBX 动作包含 `Advance`、`Retreat` 等移动片段，但没有独立 Hit/Hurt 片段；受击以 Ready 姿态和脊柱后仰实现，不引用不存在的动作。
- 纯 C# 回归检查通过：受击动作状态、后退方向/朝向分离、持续移动动作帧递增，以及原有 18 项规则检查。

## R 招式与旧版联机入口修复补充

- R01/R02 此前没有有效判定距离，造成 HUD 光束出现但模拟器不可能在正常间距命中。现在补齐远程判定通道范围；R01 在中高段，R02 覆盖较低/空中段。纯 C# 检查确认 R01 第 17 帧可造成远距离命中和伤害。
- HUD 光束现在要求角色正处于 Ultimate 攻击状态，普通招式/待机不会借用上一次的脉冲表现；光束长度由 Plan V1 的 R01 范围决定。
- PlanV1Duel 场景保留了禁用状态的旧 `CloudeDuel` 驱动。勾选控制器 `Use Legacy Network` 或使用 `-duelOnline` 会关闭 Plan V1 本地模拟并通过旧 `DuelMovementSession`、`FusionSessionAutoStart` 连接房间；该联机分支仍运行旧战斗规则。Plan V1 新规则尚未接入网络状态同步。
- 验证：纯 C# 模拟检查全部通过，包括远程命中、移动方向/动画帧、受击状态及原有规则；Unity 编辑器内的 Fusion 联机实测仍需运行环境验证。


## 脉冲与 E 突破资源修复补充

- R01/R02 开始时由 FighterResources 原子扣除 50 Token；余额不足时招式不会启动。R01/R02 命中仍由既有固定帧范围判定处理。
- 有效的 E 输入现在把角色切换到 Breakthrough 状态，旧 HUD 突破条读取模拟器 ChargeProgress；站定且可行动才增长。E 不恢复 Token，Q/右 Shift 才进行主动聚能。
- 纯 C# 回归检查通过：50 Token 扣除、不足拒绝、E 按住时 10/120 进度与 HUD 状态所需数据、R01 命中与伤害。

## 命中回能规则补充

- 与旧版 `Fighter.Confirm` 对齐：非脉冲招式命中或被格挡时由攻击方获得 13 Token，最高 100；挥空不回能。
- 被命中或格挡的一方不会因为承受攻击获得 Token；R01/R02 脉冲本身不返还 Token。
- 回归检查覆盖命中、被格挡、受击方不加能、脉冲不返还和 100 点上限。

## P1/P2 双模型显示补充

- PlanV1Duel 场景的 P1 prefab 指向 Cloude，P2 指向 BigFish；旧联机驱动也写入相同两项。
- 两席仍使用同一 DuelV1Simulator/MatchController 的战斗规则与输入路径，仅角色视图 prefab 不同。
- CloudeView 支持把 P1 Animator Controller 作为 P2 的共享动作来源；已核对 BigFish prefab 有 Animator、Spine 与 Hips 骨骼。运行时画面仍需在 Unity Editor 确认跨模型采样效果。
