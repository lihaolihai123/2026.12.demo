# 2026.12.demo 项目索引

## 用户的测试偏好

后续测试由用户自行进行。除非用户明确要求，完成修改后不主动运行测试、启动 Unity 验证或创建测试副本。交付时简述改动和使用方法，注明未运行测试。

## 代码与动画

[代码机制与动画切换索引](Docs/CodeAndMotion.md) 记录了战斗、角色编舞、联机回滚、场景绑定、构建和测试入口，以及各模块的设计理由。它基于提交 `bb1b627` 的静态分析，后续版本以当前源码和场景引用为准。

主菜单从 `Assets/Scenes/MainMenu.unity` 进入。对战由 `CloudeDuel` 连接 `MatchController` 与画面。当前 07 角色的动作映射在 `Assets/Scripts/FighterMotion/FighterMotion.cs`，具体姿势在 `Assets/BigFishMotion` 和 `Assets/CloudeMotion`。联机入口在 `Assets/code/Networking`。
