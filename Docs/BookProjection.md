# 恕不续写 · V2 立体折页

使用 Unity 6000.3.30f1 打开项目。先运行 `git lfs pull`，确保动画缓存和音效已下载。预览读取 [Take.v2mesh](../Assets/StreamingAssets/CloudeV2/Take.v2mesh)（256,226,218 字节）和 [Signature.wav](../Assets/BookProjectionProof/Signature.wav)。

## 直接测试

打开 [BookProjectionTest.unity](../Assets/Scenes/BookProjectionTest.unity)，或选择 **Tools → 恕不续写 → 打开折页测试场景**。按 Play 后点一下 Game 视图，默认从桃溪开播。可在 Inspector 里修改初始地图、自动播放、静音、渲染宽度和取景落脚点。

| 操作 | 按键或面板 |
|---|---|
| 切换桃溪、秋谷、冰川 | 1、2、3 |
| 暂停或继续，重播 | 空格、R |
| 前后逐帧 | 左、右方向键 |
| 关闭或打开音效 | M |
| 隐藏或恢复面板 | H，净画面时也可单击画面或按 Esc 恢复 |
| 比较场景 | 右上角选「原景」「墨稿」「演出」 |
| 定位或反复观看 | 拖动进度条、点章节按钮或开启「循环」 |

在「立体折页」停到 F221 后按 1、2、3，可以固定机位、姿势和剪辑帧来比较三张地图。进入「原景」或「墨稿」会自动暂停，返回「演出」后按空格继续。单步检查「显墨」的下一帧，源帧应从 F47 直接到 F203。

测试场景使用各关的环境预制件、灯光和后处理配置。预制件按静态初始状态取样，不运行依赖对局状态的机关、战斗逻辑、HUD 或联网。每次切图重新采集几何和颜色，重播复用采集结果。该场景只用于独立测试，未加入正式构建列表。

## 在正式关卡中检查当前对局的折页

1. 打开 [桃溪分水渠](../Assets/Scenes/PeachWeir.unity)、[秋谷索道站](../Assets/Scenes/AutumnGorge.unity) 或 [冰川观测站](../Assets/Scenes/GlacierWatch.unity)。
2. 选择 **Tools → 恕不续写 → 播放当前地图的 V2 折页**。菜单会进入 Play Mode。切换到 Game 视图，将鼠标移至底部可以暂停、拖动、重播、静音和退出。
3. 重播会复用本次采集的场景。再次执行菜单命令会重新采集当前地图。

食指在 F1–47 划过扉页。下一帧直切 F203 的书中人物近景，随后拉远、闭眼、夹击、双手合书，最终在 F450 落纸。共 295 帧，30 帧/秒，约 9.83 秒。演出层独立于战斗，不暂停对局或接管命中结算。当前使用工程的 BigFish07 预制件和骨架演示受击。

## 场景取样和复用

[BoundBookPreview.Begin](../Assets/BookProjectionProof/BoundBookPreview.cs) 接收战斗相机、落脚点和可选的环境根节点。菜单默认取世界原点。运行时调用前需设置角色贴图、预制件、着色器和音效引用。退出时调用 `StopShow()` 释放资源。

[BookProjection](../Assets/BookProjectionProof/BookProjection.cs) 采集当前场景的原始视角和广角视图。扉页上的线条来自颜色与深度边界。[FoldedStage](../Assets/BookProjectionProof/FoldedStage.cs) 将实际环境网格绑定到原书两侧，按书脊裁切。可见表面用深度校验后的原场景颜色补充，遮挡处保留材质着色和远景近似。

新地图使用活动的 MeshRenderer 和 MeshFilter。多个环境根节点可通过 `Begin` 显式指定，也可在目标根节点加一个 `BookEnvironmentRoot`。捕获需有一个空闲且未命名的图层。Terrain、特殊 GPU 实例绘制和动态蒙皮环境需另行适配。缓存位于 StreamingAssets，会随构建打包。

## 回归测试

在 Unity Test Runner 的 EditMode 中运行 `BookProjectionTestChecks`、`BookSceneChecks` 和 `V2Checks`。独立测试从测试场景自动开播，依次验证同帧换图、对照视图、跨切点逐帧、重播、循环和清理。三关会进入 Play Mode 验证地形、角色、镜头切点、合书后残留与播放控制。另有一个无需登记地图名的临时 LOD 场景。

默认只输出关键帧。环境变量 `BOOK_CAPTURE=film` 会使 `V2Checks` 在 `Library/V2FilmChecks` 下写入三份 2560×1440、30 fps、底行在前的 RGB24 文件，合计约 9.8 GB。音效另存于 Signature.wav。
