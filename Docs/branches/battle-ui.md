# 战斗界面

`codex/battle-ui` · [分支总览](../../README.md)

加入双方头像、血条、能量、连击反馈、暂停和结算界面。基于 `codex/combat-contracts`。完整试玩请使用 `codex/cloude-duel`。

在 [BattleHUD.prefab](../../Assets/Prefabs/UI/BattleHUD.prefab) 编辑布局。双方共用 [克劳德头像](../../Assets/Art/UI/Battle/Cloude.png)。[DuelHud](../../Assets/Scripts/Unity/DuelHud.cs) 读取快照和事件，[DuelShape](../../Assets/Scripts/Unity/DuelShape.cs) 绘制斜边和分段条。

## 验收

在 Prefab 模式查看双方头像、数值条和时钟。替换节点时检查左右两组组件引用。在联调场景近距离按 J 命中未格挡的满血对手，确认对手从 300 HP 降至 276 HP。按 Esc 检查暂停面板，按 R 确认界面复位。
