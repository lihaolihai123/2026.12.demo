# 第一天 · 三维格斗训练场

## 打开原型

用 Unity 6000.3.30f1 打开这份工程，双击 `Assets/Scenes/Prototype.unity`，点 Play（运行），再单击 Game（游戏）窗口使其获得键盘焦点。构建列表的首场景也是这个训练场。原始示例场景已保留。

| 操作 | 预期结果 |
| --- | --- |
| W / S，A / D | 蓝色玩家前后、左右移动，松开停止。斜向与直线速度均为 4 米/秒。 |
| 持续走向橙色假人 | 双方中心至少相距 1 米。绕到另一侧时双方自动转身。 |
| 沿四边和角落移动 | 玩家中心的 X、Z 坐标限制在正负 4.5 米内。 |
| K | 每次按下为假人扣 10 点测试血量。按住不会重复扣减，最低为 0。 |
| R | 回到左右出生点，双方恢复 100 点血量。 |

K 是独立的界面测试按键，任何距离都生效。当前版本未做攻击、受击判定、胜负判定、联网或对手 AI。

## 对接说明

- 策划在 Round（对局管理）调整出生点，在 Player（玩家）预制体的 FighterMovement（移动组件）调整速度。Training deck（擂台）的 ArenaBounds（场地限制）控制逻辑边界。改动尺寸时也要同步更新场地模型。
- 程序 B 接入正式双血条后，删除 Temporary HUD（临时界面）对象，避免两个组件同时响应 K。把血量组件的公开无参方法 `ResetHealth()` 绑定到 Round 上 GameManager 的 On Round Reset（对局重置事件）。事件在开局和按 R 时触发。
- 美术 A 将正式外观替换到 Player / Dummy（玩家 / 假人）预制体的 Model（模型）子节点位置，并清空 FighterController 的 Pose（简模动作）引用。保留逻辑根节点。脚底中心为原点，本地 +Z 朝前，1 单位为 1 米。
- 美术 B 替换 Training deck 下的简模，保留 ArenaBounds 组件。擂台中心在原点，台面为 Y = 0，边长 10 米。相机和灯光由主场景提供。
- 同一时间只由一人修改主场景。当前占位角色均按水平面上的圆形轮廓处理移动阻挡，不依赖刚体模拟。

## 自动回归

关闭当前工作树中的 Unity 编辑器后，在工程根目录用 PowerShell（命令行）运行以下命令。将编辑器路径改为本机安装位置。测试会进入播放模式并自动退出，需图形设备，不要加 `-quit` 或 `-nographics`。

```powershell
$editor = 'E:\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
$arguments = @('-batchmode', '-projectPath', ('"' + (Get-Location).Path + '"'), '-executeMethod', 'DayOnePlayCheck.Run', '-logFile', ('"' + (Get-Location).Path + '\Logs\arena-test.log"'))
$process = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
$process.ExitCode
Select-String -Path Logs/arena-test.log -Pattern 'PASS:|FAIL:|ARENA PASS'
```

退出码为 0 且日志有 `ARENA PASS` 表示通过。测试用新输入系统注入按键，检查出生点、移动、碰撞、朝向、血量和重置，再执行 2500 步固定种子的随机移动。测试截图保存在 Logs（本机日志）目录。
