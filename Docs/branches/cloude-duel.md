# 完整对战联调

`codex/cloude-duel` · [分支总览](../../README.md)

接入对战场景、相机、音效、构建入口和操作说明。合入公共接口、战斗逻辑、输入、角色动画、战斗界面与舞台资源。

本分支汇集其余六个模块。入口为 [CloudeDuel.unity](../../Assets/Scenes/CloudeDuel.unity)，主相机上的 [CloudeDuel.cs](../../Assets/Scripts/Unity/CloudeDuel.cs) 负责生成双方、推进对局、更新相机和播放反馈。构建列表首场景为 CloudeDuel，保留 SampleScene。

## 验收

1. 运行 EditMode 战斗测试。
2. 打开对战场景，点击 Play 并聚焦 Game 窗口。按住 D 靠近对手，按 J 确认扣血与反馈。
3. 按 Esc 暂停，再按一次恢复。按 R 重开，按 Tab 切换电脑陪练，检查位置、血量和模式。
4. 完成一局并检查结算。详细按键、招式帧数和 UI 编辑方式见 [试玩说明](../CloudeDuel.md)。

当前支持单局对战。BO3、跨小局成长及专用受击和倒地片段仍待补充。
