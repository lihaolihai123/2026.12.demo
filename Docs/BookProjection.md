# 恕不续写 · V2 立体折页

使用 Unity 6000.3.30f1 打开项目。先运行 `git lfs pull`，确保动画缓存和音效已下载。预览读取 [Take.v2mesh](../Assets/StreamingAssets/CloudeV2/Take.v2mesh)（256,226,218 字节）和 [Signature.wav](../Assets/BookProjectionProof/Signature.wav)。

## 在编辑器中观看

1. 打开 [桃溪分水渠](../Assets/Scenes/PeachWeir.unity)、[秋谷索道站](../Assets/Scenes/AutumnGorge.unity) 或 [冰川观测站](../Assets/Scenes/GlacierWatch.unity)。
2. 选择 **Tools → 恕不续写 → 播放当前地图的 V2 折页**。菜单会进入 Play Mode。切换到 Game 视图，将鼠标移至底部可以暂停、拖动、重播、静音和退出。
3. 重播会复用本次采集的场景。再次执行菜单命令会重新采集当前地图。

食指在 F1–47 划过扉页。下一帧直切 F203 的书中人物近景，随后拉远、闭眼、夹击、双手合书，最终在 F450 落纸。共 295 帧，30 帧/秒，约 9.83 秒。演出层独立于战斗，不暂停对局或接管命中结算。当前使用工程的 BigFish07 预制件和骨架演示受击。

## 场景取样和复用

[BoundBookPreview.Begin](../Assets/BookProjectionProof/BoundBookPreview.cs) 接收战斗相机、落脚点和可选的环境根节点。菜单默认取世界原点。运行时调用前需设置角色贴图、预制件、着色器和音效引用。退出时调用 `StopShow()` 释放资源。

[BookProjection](../Assets/BookProjectionProof/BookProjection.cs) 采集当前场景的原始视角和广角视图。扉页上的线条来自颜色与深度边界。[FoldedStage](../Assets/BookProjectionProof/FoldedStage.cs) 将实际环境网格绑定到原书两侧，按书脊裁切。可见表面用深度校验后的原场景颜色补充，遮挡处保留材质着色和远景近似。

新地图使用活动的 MeshRenderer 和 MeshFilter。多个环境根节点可通过 `Begin` 显式指定，也可在目标根节点加一个 `BookEnvironmentRoot`。捕获需有一个空闲且未命名的图层。Terrain、特殊 GPU 实例绘制和动态蒙皮环境需另行适配。缓存位于 StreamingAssets，会随构建打包。

## 回归测试

在 Unity Test Runner 的 EditMode 中运行 `BookSceneChecks` 和 `V2Checks`。三关会进入 Play Mode 验证地形、角色、镜头切点、合书后残留与播放控制。另有一个无需登记地图名的临时 LOD 场景。

默认只输出关键帧。环境变量 `BOOK_CAPTURE=film` 会使 `V2Checks` 在 `Library/V2FilmChecks` 下写入三份 2560×1440、30 fps、底行在前的 RGB24 文件，合计约 9.8 GB。音效另存于 Signature.wav。
