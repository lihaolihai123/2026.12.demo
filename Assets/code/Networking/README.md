# 镜像对决 · 双人联机战斗

## 两台 Windows 电脑联机

房主区域默认自动选择。连接超时时，关闭游戏窗口并改选 ASIA 或 UAE 重新建房，朋友使用新码加入。命令行验证可用 `scripts\Test-Network.ps1 -Combat -Headless -HostRegion uae`。

两人分别解压同一份 `Builds/DuelCombo2-Win64.zip`，运行 `DuelLobby.exe`。房主创建房间，切回启动器复制房间码。朋友粘贴完整房间码加入。两人的电脑都要能连接 Photon，启动器会自动使用房主所选区域。连招版使用 Combo2 房间前缀，两人需使用同一版。

- 双方都用 A / D 移动，W 跳跃，S 下蹲，H 格挡。松开格挡，按 J 刺拳、K 正踢、U 重直拳、I 回旋踢，空格消耗 50 能量释放脉冲。
- 满 100 能量后按住 E 蓄力 3 秒完成突破，伤害增加 20%，跨小局保留。
- 每局 100 秒，先赢两局获胜，平局加赛。小局结束 3 秒后自动开始下一局。整场结束后房主按 R 再战。客人离开会重置战斗，房主退出会解散房间。
- 直接运行 `DuelCombo2.exe` 会进入本地模式，原本的双人键位和电脑陪练仍然可用。

双方使用和本地相同的攻击时序，J / K / U / I / 空格最早在第 5 / 8 / 10 / 14 / 10 战斗帧命中。收招最后 6 帧可以预按下一次攻击。命中后看到「可追击」时，可尝试 J → K → I 或 J → J → K → I。六条推荐路线、自由衔接和伤害衰减详见[混合连招说明](../../../Docs/CloudeDuel.md#混合连招)。

## 构建和测试

1. Unity 菜单选择 `Tools → Networking → Build Windows Combat`，生成 `Builds/DuelCombo2`，无需修改默认场景。
2. 在项目根目录用 Windows PowerShell 运行 `.\scripts\Package-DuelFriends.ps1`，编译启动器并生成压缩包。
3. 单机双窗口试玩用 `scripts\Start-DuelCombat.cmd`。自动验证用 `scripts\Start-DuelCombat.cmd -Headless`，通过 Unity Input System 的两套虚拟键盘验证双方出招、三段和四段连招、累计伤害、格挡、破防、突破、比分、整场结算与再战。日志在 `Builds/DuelCombo2/DuelTest-*.log`。通过启动器运行的日志在 `%LOCALAPPDATA%\DuelCombo2\Logs`。
4. 移动回归测试保留 `Build Windows Movement` 和 `scripts\Start-DuelMovement.cmd -Headless`，方块测试用 `Build Windows Test` 和 `scripts\Start-NetworkTest.cmd`。

## 战斗同步

启动器传入 `-duelOnline` 和 `-networkRoom`，房主使用 `-networkHost`，客人通过 `-networkRegion` 进入相同区域。双方各自采集本机按键，由 `FusionFightingInputBridge` 提交输入。房主在 `Resources/DuelMovement` 对局对象中按 PlayerRef 读取双方输入，使用同一份 `MatchController` 每秒推进 60 次。只有房主计算碰撞、命中和结算。网络缺帧最多沿用 3 Tick 持续输入。每个输入包使用 DuelRound 区分小局。AttackHistory 记录按键序号和最近两次攻击，在之后最多 3 个 Tick 内携带，房主按顺序接收并去重。格挡、切出游戏和跨局时清理预存攻击。

每份 `CombatFrame` 记录连招段数、剩余衔接帧、累计有效伤害、双方姿态、招式、百分之一单位的生命、防御、能量、突破、剩余时间、比分和回合阶段。按来源分别保留一次最近命中，显示层以小局序号和命中帧去重。命中停顿由 `Strike.HitStopTicks` 配置，计时器继续走，双方角色冻结，停顿期间按顺序保留最多两次攻击，恢复后每个战斗帧最多处理一招。客户端插值显示对局位置，当前不进行客户端预测，高延迟时操作反馈可能滞后。

以下方块示例和单角色模板独立于上述战斗模式。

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
