# 克劳德 · 镜像对决

想直接试玩，请使用 [完整对战分支](https://github.com/lihaolihai123/2026.12.demo/tree/codex/cloude-duel)。使用 Git LFS 拉取模型与图片，用 Unity 6000.3.30f1 打开工程，进入 `Assets/Scenes/CloudeDuel.unity`，点击 Play 后聚焦 Game 窗口。按 F1 查看操作，Tab 切换电脑陪练，R 重开。

## 功能分支

点击分支名查看相应的中文说明和验收步骤。只有完整联调分支包含对战场景。

| 分支 | 模块 | 本次提交 |
| --- | --- | --- |
| [codex/combat-contracts](https://github.com/lihaolihai123/2026.12.demo/blob/codex/combat-contracts/Docs/branches/combat-contracts.md) | 战斗公共接口 | 定义输入、快照、事件、招式与对局参数 |
| [codex/combat-rules](https://github.com/lihaolihai123/2026.12.demo/blob/codex/combat-rules/Docs/branches/combat-rules.md) | 战斗逻辑与测试 | 实现双人移动、出招、命中、格挡、突破与单局结算 |
| [codex/duel-input](https://github.com/lihaolihai123/2026.12.demo/blob/codex/duel-input/Docs/branches/duel-input.md) | 双人输入与电脑陪练 | 接入双人键盘映射和 P2 陪练策略 |
| [codex/character-animation](https://github.com/lihaolihai123/2026.12.demo/blob/codex/character-animation/Docs/branches/character-animation.md) | 角色动画表现 | 按战斗帧采样克劳德动画并同步朝向、受击与倒地 |
| [codex/battle-ui](https://github.com/lihaolihai123/2026.12.demo/blob/codex/battle-ui/Docs/branches/battle-ui.md) | 战斗界面 | 加入双方头像、血条、能量、连击反馈、暂停和结算界面 |
| [codex/stage-art](https://github.com/lihaolihai123/2026.12.demo/blob/codex/stage-art/Docs/branches/stage-art.md) | 场景美术与渲染 | 加入霓虹街道背景、舞台材质、着色器和移动端 URP 配置 |
| [codex/cloude-duel](https://github.com/lihaolihai123/2026.12.demo/blob/codex/cloude-duel/Docs/branches/cloude-duel.md) | 完整对战联调 | 接入对战场景、相机、音效、构建入口和操作说明 |

## 协作与合并

- 公共接口供战斗逻辑、输入、动画、UI 四个分支共用。舞台美术可以独立更新。各模块的 Unity 资源和对应的 `.meta` 文件一起提交。
- 修改脚本或资源后，先在对应分支验证，再合入 `codex/cloude-duel` 测试整局。场景对象、相机挂载和构建顺序在联调分支维护。新提交需要再次合并才会出现在联调分支。
- [战斗系统概要设计](Assets/Docs/战斗系统概要设计.md) 记录目标规则。当前可玩版本支持单局对战，具体实现和待办见各分支说明。
