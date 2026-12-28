# 镜像对决 · 双人联机战斗

## 两台 Windows 电脑联机

两端使用同版本客户端，从主菜单进入好友房、在线大厅或排位。开发时可从 `Assets/Scenes/MainMenu.unity` 进入。所有入口固定连接中国大陆（`cn`），NameServer 为 `ns.photonengine.cn`。房间操作和手柄输码方法见[好友对战说明](../../../Docs/Adventure.md#和好友对战)。

每台电脑控制一个角色。双方都可以用键盘或手柄，战斗按键与本机设置一致。手柄断开可直接换键盘。联机菜单阻止本机输入，比赛继续。房主选择地图，地图编号 1–6 依次对应神社庭院、赛博竞技场、罗马斗兽场、秋日峡谷、桃溪分水渠和冰川观测站。编号 0 已停用。排位随机选图。

## 独立战斗测试版

以下命令适用于重新构建的独立测试版。命令行验证入口为 `scripts\Test-Network.ps1 -Combat -Headless -HostRegion cn`。

两人分别解压同一份 `Builds/DuelCombo2-Win64.zip`，运行 `DuelLobby.exe`。房主创建房间，切回启动器复制房间码。朋友粘贴完整房间码加入。两人的电脑都要能连接 Photon 中国区。连招版使用 Combo2 房间前缀，两人需使用同一版。

- 双方用 A / D 移动，W 跳跃，S 下蹲，H 格挡。J 刺拳、K 正踢、U 升龙、I 回旋踢。按前方向后 4 帧内按 J 突进，走稳后按 J 刺拳。
- 每小局 500 生命、0 蓝，拳脚命中回蓝。空格消耗 20 蓝释放脉冲，L 消耗 50 蓝爆气。满蓝时大肥鱼下前、克劳德下后，0.8 秒内搓一次再按 O。两人发动相隔不超过 9 帧进入对拼，双圈重合时点按刺拳。详见[手柄键位](../../../Docs/CloudeDuel.md#本地手柄)。
- 满 100 能量后按住 E 蓄力 3 秒完成突破，伤害增加 20%，跨小局保留。
- 每局 100 秒，先赢两局获胜，平局加赛。小局结束 3 秒后自动开始下一局。整场结束后房主按 R 再战。客人离开会重置战斗，房主退出会解散房间。
- 直接运行 `DuelCombo2.exe` 会进入本地模式，原本的双人键位和电脑陪练仍然可用。

双方使用和本地相同的攻击时序，J / K / U / I / 空格最早在第 5 / 8 / 10 / 14 / 10 战斗帧命中。收招最后 6 帧可以预按下一次攻击。命中后看到「可追击」时，可尝试 J → K → I 或 J → J → K → I。推荐路线、自由衔接和伤害衰减详见[混合连招说明](../../../Docs/CloudeDuel.md#混合连招)。

## 构建和测试

1. Unity 菜单选择 `Tools → Networking → Build Windows Combat`，生成 `Builds/DuelCombo2`，无需修改默认场景。
2. 在项目根目录用 Windows PowerShell 运行 `.\scripts\Package-DuelFriends.ps1`，编译启动器并生成压缩包。
3. 单机双窗口试玩用 `scripts\Start-DuelCombat.cmd`。自动验证用 `scripts\Start-DuelCombat.cmd -Headless`，通过 Unity Input System 的两套虚拟键盘验证双方出招、三段和四段连招、累计伤害、格挡、破防、突破、比分、整场结算与再战。日志在 `Builds/DuelCombo2/DuelTest-*.log`。通过启动器运行的日志在 `%LOCALAPPDATA%\DuelCombo2\Logs`。
4. 移动回归测试保留 `Build Windows Movement` 和 `scripts\Start-DuelMovement.cmd -Headless`，方块测试用 `Build Windows Test` 和 `scripts\Start-NetworkTest.cmd`。

## 战斗同步

启动器传入 `-duelOnline` 和 `-networkRoom`，房主使用 `-networkHost`，中国区由游戏固定，启动参数不能覆盖。好友房与广场使用 `Duel-Rollback-6`，六图版与旧版分开匹配。排位使用独立的 `Duel-CN-Ranked-S1-v4` 匹配池，双方必须使用相同版本。榜单由 `Duel-CN-Board-S1` 隐藏房间和本机缓存合并，详见[排位说明](../../../Docs/Adventure.md#真人排位与排行榜)。双方各自采集本机按键，由 `FusionFightingInputBridge` 提交输入。房主在 `Resources/DuelMovement` 对局对象中按 PlayerRef 读取双方输入，使用 `MatchController` 每秒推进 60 次。网络缺帧最多沿用 3 Tick 持续输入。每个输入包使用 DuelRound 区分小局。`AttackHistory` 记录序号及最近两次输入事件，包含跳跃、攻击时的方向、搓招关键方向、爆气与终结技确认键。事件最多再携带 3 次，房主按序接收并去重。

房主用 `CombatFrame` 发布已确认状态和客机输入序号。回滚部分 `RollbackFrame` 共 136 个 32 位字，含 `DuelCheckpoint` 127 字（每个 `FighterCheckpoint` 52 字）、两份各 4 字的接收队列和 1 字命中停顿。检查点包含场地边界、追击、倒地、爆气、终结技与对拼进度。每个角色的逻辑动作帧与显示动画帧分开，保证连招、硬直、浮空及冷却能从任意确认帧继续。命中停顿期间按顺序保留最多四次按键，恢复后依序处理。

客机在 `DuelRollback` 中保存最近 64 个输入及推演后的双方状态。对手未到达的输入仅延续方向、格挡等持续操作。每次收到新的房主帧，从该帧还原并重演尚未处理的客机输入。菜单、失焦、换局或超出历史长度时放弃旧预测。位置平滑只影响显示。房主保留最终裁定权，客机模拟不能更改比分、血量或重复触发已确认的打击音效。

客机战斗日志的 `[Rollback]` 行显示近期 RTT 范围、渲染帧率、连接路径和本局重算统计。`pending` 是待确认帧数，`rewinds` 是恢复后重算的次数，`corrections` 表示已预测姿态与确认帧有差异。`overflow` 记录历史超限，`missingInputTicks` 是房主缺少客机输入的时钟步数，`skippedViewTicks` 是显示跳过的模拟帧，`lostStateGroups` 来自 Fusion 的状态分片丢失统计。这些指标不能直接换算成线路丢包率。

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
