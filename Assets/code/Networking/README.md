# 格斗游戏 Fusion 帧输入模板

此目录用于集中存放项目网络模块，位于 `Assets` 内，Unity 会自动导入和编译。

## 创建并加入测试房间

`FusionSessionAutoStart` 已提供最小自动启动入口：

- 在 Unity Editor 点 Play：以 Host 模式创建 `ArenaDemoRoom`。
- 构建并运行独立客户端：以 Client 模式加入 `ArenaDemoRoom`。
- 两端的 Fusion App ID 必须相同；先启动 Editor Host，再启动客户端。

把 `FusionSessionAutoStart`、`NetworkRunner` 和 `FusionFightingInputBridge` 挂在同一个 `NetworkManager` 物体上。Runner 字段可以在 Inspector 指向同一个物体上的 `NetworkRunner`；自动启动脚本也会在开始时绑定它。将测试场景加入 Build Settings 的 Scenes In Build，保证独立客户端启动的是同一场景。

启动后在 Console 中查找“Fusion 已启动”日志。启动失败时看同一条错误日志；常见原因是 App ID 未配置、客户端启动得比 Host 早，或两端 Session 名称不一致。

这个入口只负责创建/加入房间，不会自动生成或移动方块。方块同步还需要给网络预制体添加 `NetworkObject` 和模拟/位置同步脚本，并由 Host 生成。

`NetworkCubeSpawner` 是单方块生成器：将它挂到 `NetworkManager`，把带 `NetworkObject` 和 `NetworkTransform` 的 Cube Prefab 指定到 `Cube Prefab` 字段。Host 启动并收到玩家加入事件后会生成一个共享方块，其他客户端会看到它。这个脚本只负责生成；要验证位置同步，还需让 Host 的模拟逻辑改变方块 Transform。

## 数据流

```text
Input System 的 InputAdapter
  -> FusionFightingInputBridge.SetMove / SetButton
  -> NetworkRunner.OnInput（每个 Fusion Tick 取一份 FightingInputFrame）
  -> NetworkObject 的 Input Authority / State Authority
  -> FightingInputSimulation.FixedUpdateNetwork
  -> FighterStateMachine / MatchController 的战斗规则
```

输入包只包含“玩家想做什么”：平面移动、跳跃、下蹲、格挡、蓄能、突破和招式按键。HP、命中结果、招式阶段、硬直与资源变化仍由战斗模拟判定。受击期间继续采集和发送按钮状态；`HitStun` 状态按概要设计拒绝执行动作。后续可按规则增加输入缓冲。

## 接入步骤

1. 场景中的 `NetworkManager` 物体挂 `NetworkRunner`、`FusionSessionAutoStart` 和 `FusionFightingInputBridge`。
2. 如果 Runner 动态生成，创建后调用输入桥的 `BindRunner(runner)`。
3. 现有/后续 `InputAdapter` 每帧调用 `SetMove` 和 `SetButton`。这里不直接读取设备输入，便于本地双人、键鼠/手柄与 AI 共用同一输入格式。
4. 玩家预制体添加 `NetworkObject` 和继承 `FightingInputSimulation` 的角色模拟组件。模拟逻辑从 `GetInput` 得到本 Tick 输入，并按概要设计里的 `FighterStateMachine` 规则处理。
5. 按钮按下沿用 `input.WasPressed(FightButton.BasicAttack, previousButtons)` 判断；格挡等持续动作使用 `input.IsHeld(...)`。按下沿会在输入桥接层累积到下一次 `OnInput`，避免快速点按刚好错过采样。

## 同步语义

这是 Fusion Host/Client 的 Tick 输入、状态权威、预测与重模拟接入模板，不是已经实现了跨设备严格确定性的锁步模拟。角色移动/命中规则要逐步改为可重复的 Tick 逻辑；命中、伤害和状态结果由 State Authority 决定并同步。音效、粒子等一次性表现应避免在回滚重模拟时重复触发。

尚未包含玩家对象生成、方块移动、战斗状态网络变量、回滚安全的命中事件、输入缓冲和 AI 输入适配；这些依赖后续玩法代码再补。
