# 场景美术与渲染

`codex/stage-art` · [分支总览](../../README.md)

加入霓虹街道背景、舞台材质、着色器和移动端 URP 配置。基于主分支的工程资源。完整试玩请使用 `codex/cloude-duel`。

[NeonStreet.mat](../../Assets/Art/Stages/NeonStreet.mat) 引用 [街景贴图](../../Assets/Art/Stages/NeonStreet.png) 和 [StreetStage.shader](../../Assets/Shaders/StreetStage.shader)。另保留 MoonCourt 着色器供美术调试。贴图由 Git LFS 管理。

## 验收

检查材质预览和贴图引用。在联调场景分别用 16∶9 和较窄窗口预览，确认舞台铺满、脚底光圈跟随角色，跳跃和镜头缩放时背景没有拉伸。移动端渲染配置随本次资源提交，仍需在目标设备上验证。
