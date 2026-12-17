# 克劳德 · 镜像对决

**[2026-12-17 完整联调分支](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-duel)** 汇集本地对战和双人联机。试玩请直接使用这个分支，单项开发分支只包含各自的依赖和功能。

## 快速开始

1. 安装 Git LFS，在仓库中切换到 `codex/1217-duel`，运行 `git lfs pull` 拉取模型、贴图和插件。
2. 用 Unity 6000.3.30f1 打开项目，进入 `Assets/Scenes/CloudeDuel.unity`。点击 Play，聚焦 Game 窗口。默认本地双人，Tab 切换电脑陪练，F1 查看按键，R 重开。
3. 按 D 靠近对手，松开后依次按 J、J、K、I。两次 J 中间要松开。未突破时四次命中共扣 99 点生命。详见[本地操作和连招](https://github.com/lihaolihai123/2026.12.demo/blob/codex/1217-duel/Docs/CloudeDuel.md)。
4. 两台电脑试玩请按[联机构建与房间说明](https://github.com/lihaolihai123/2026.12.demo/blob/codex/1217-duel/Assets/code/Networking/README.md)生成相同版本的压缩包，用 DuelLobby 创建和加入房间。程序包、日志和 Unity 缓存不随源码提交。

## 12 月 17 日分工

| 分支 | 负责内容 | 验收方法 |
|---|---|---|
| [codex/1217-combat](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-combat) | 战斗规则、三局两胜、混合连招、伤害衰减、陪练和回归测试 | 在 Test Runner 运行 EditMode，核对追击窗口、破防、比分和换局 |
| [codex/1217-fusion](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-fusion) | 60 Hz 同步、房间参数和输入采集 | 在 NetworkRunner 场景检查建房、加入和共享方块 |
| [codex/1217-online](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-online) | 双人移动、房主判定、战斗快照、镜头、比分和连击界面 | 在联调版对照两端的位置、生命、能量、连击数与胜负 |
| [codex/1217-local](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-local) | 启用本地快速攻击、按键缓存、收招预输入和动作过渡 | 运行 LocalResponseTests，检查快速连按、挥空、被挡和暂停 |
| [codex/1217-playtest](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-playtest) | 房间码启动器、Windows 打包、双端自动化验证 | 构建 Windows Combat 后执行 `scripts\Start-DuelCombat.cmd -Headless` |
| [codex/1217-duel](https://github.com/lihaolihai123/2026.12.demo/tree/codex/1217-duel) | 汇总上述模块和主线角色资源 | 运行整套 EditMode 测试，再按上方步骤试玩 |

战斗规则和联网基础从同一个工程版本分出，合入联网战斗后，再分别接入本地手感和联机工具。完整联调分支已包含五个分支的提交，无需逐个合并。新的攻击时序只在本地模式启用，联机继续使用原来的时序。

主线基于 `aaf51c8`，场景沿用 `codex/cloude-duel` 的 `3e9eeea`。构建列表以 CloudeDuel 为首场景，保留 NetworkRunner 和停用的 SampleScene。可查阅[角色与衣物控制](Docs/CharacterRigs.md)、[战斗概要](Assets/Docs/战斗系统概要设计.md)和[网络同步规范](Assets/Docs/网络帧同步与状态同步规范.md)。

## 12 月 16 日分支存档

以下分支记录第一版单局原型的模块划分。

| 分支 | 模块 | 本次提交 |
| --- | --- | --- |
| [codex/combat-contracts](https://github.com/lihaolihai123/2026.12.demo/blob/codex/combat-contracts/Docs/branches/combat-contracts.md) | 战斗公共接口 | 定义输入、快照、事件、招式与对局参数 |
| [codex/combat-rules](https://github.com/lihaolihai123/2026.12.demo/blob/codex/combat-rules/Docs/branches/combat-rules.md) | 战斗逻辑与测试 | 实现双人移动、出招、命中、格挡、突破与单局结算 |
| [codex/duel-input](https://github.com/lihaolihai123/2026.12.demo/blob/codex/duel-input/Docs/branches/duel-input.md) | 双人输入与电脑陪练 | 接入双人键盘映射和 P2 陪练策略 |
| [codex/character-animation](https://github.com/lihaolihai123/2026.12.demo/blob/codex/character-animation/Docs/branches/character-animation.md) | 角色动画表现 | 按战斗帧采样克劳德动画并同步朝向、受击与倒地 |
| [codex/battle-ui](https://github.com/lihaolihai123/2026.12.demo/blob/codex/battle-ui/Docs/branches/battle-ui.md) | 战斗界面 | 加入双方头像、血条、能量、连击反馈、暂停和结算界面 |
| [codex/stage-art](https://github.com/lihaolihai123/2026.12.demo/blob/codex/stage-art/Docs/branches/stage-art.md) | 场景美术与渲染 | 加入霓虹街道背景、舞台材质、着色器和移动端 URP 配置 |
| [codex/cloude-duel](https://github.com/lihaolihai123/2026.12.demo/blob/codex/cloude-duel/Docs/branches/cloude-duel.md) | 完整对战联调 | 接入对战场景、相机、音效、构建入口和操作说明 |
