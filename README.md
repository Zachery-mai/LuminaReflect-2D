# 光迹解谜 · LuminaReflect 2D

一款用 Unity 制作的二维光学解谜游戏。移动和旋转光学元件，让指定颜色的光束持续照亮接收器，直到充能完成。部分目标还要求颜色完全匹配或光束达到最低能量，规划路线时也要避开危险核。

**Windows 玩家**可以下载发行包，选择「全部解压」，打开 `LuminaReflect2D_Win64` 文件夹，双击 `LuminaReflect2D.exe`。首次游玩可从「新手训练营」开始。[下载 Windows 64 位免安装版](Builds/LuminaReflect-Windows-x64.zip)

## 游戏模式

| 主菜单入口 | 玩法 |
| --- | --- |
| 新手训练营 | 3 个教学关，依次练习镜面反射、轨道移动与滤色、分光与门控避险。 |
| 基础模式 | 4 章共 12 关，从单镜反射逐步过渡到折射、RGB 混色和多门联动。选关页显示星级与最佳步数。 |
| 星穹秘境 | 12 个进阶关，引入虫洞传送、黑洞引力、凹面镜、棱镜色散和能量放大。 |
| 无尽挑战 | 根据随机种子和当前连胜数生成谜题，可在关卡中选择「换一题」。 |
| 关卡编辑器 | 放置光学元件、接收器和危险核，调整发射器颜色与方向。可随时切换到试玩验证光路，也可导出或载入自定义 JSON。 |
| 算法实验室 | 6 个实验覆盖单次反射、反射次数上限、分光段数上限、折射临界角、棱镜色散和引力透镜。可比较 Physics2D 与 Analytical2D 的交点误差、角度误差和耗时。 |

**基本操作。** 左键选中元件，拖动主体可沿允许的轨道或区域移动。拖动外围圆点、滚动鼠标滚轮或按 `Q` / `E` 可旋转，按住 `Shift` 可微调。关卡中用 `Ctrl+Z` / `Ctrl+Y` 撤销或重做，`R` 重置，`Esc` 暂停。按 `Tab` 查看光线方向、碰撞法线和角度，按 `F1` 查看性能遥测。

## 在 Unity 中运行

用 Unity Hub 打开包含 `Assets`、`Packages` 和 `ProjectSettings` 的项目根目录。当前项目使用 **Unity 6000.3.16f1**。[工程版本](ProjectSettings/ProjectVersion.txt)

1. **生成场景与资源。** 在编辑模式下点击 `Tools → LuminaReflect → 1. Setup Layers, Assets & Build All Scenes`，生成或修复图层、材质、预制体和三个游戏场景。
2. **校验基础战役。** 点击 `Tools → LuminaReflect → 2. Validate All 12 Levels (Math & Constraints)`。在 Console 查看每关的初始态、参考解和目标命中情况。校验失败时，报告会给出目标坐标与实际光路终点。
3. **启动游戏。** 双击主菜单场景，按 **Play**，在 **Game** 视图选择模式。主菜单界面在运行时生成。[MainMenu.unity](Assets/Scenes/MainMenu.unity)

## 开发分工与源码

| 成员 | 程序集与源码 | 职责 | 依赖的项目内模块 |
| --- | --- | --- | --- |
| C | [Lumina.OpticsCore](Assets/Scripts/01_OpticsCore/) | RGB 运算、反射与折射、色散与引力光路、双后端追踪 | 无 |
| Y | [Lumina.GameplayLogic](Assets/Scripts/02_GameplayLogic/) | 镜面交互与约束、撤销重做、光路调度、接收器、开关门和危险核 | OpticsCore |
| Z | [Lumina.RenderingVFX](Assets/Scripts/03_RenderingVFX/) | 光束与星空背景、角度标注、程序化精灵、音效与背景音乐 | OpticsCore、GameplayLogic |
| H | [Lumina.LevelsUI](Assets/Scripts/04_LevelsUI/) | 关卡装载、模式切换、游戏内编辑器、算法实验室、界面与存档 | OpticsCore、GameplayLogic、RenderingVFX |

调整默认场景组件、图层或预制体时，从工程构建器和资产生成器入手，再运行第 1 个菜单。添加光路显示效果时，在 `OnEnable` 订阅 `OnRayTraceUpdated`，在 `OnDisable` 退订。收到空结果时清除旧光束，以便关卡重置后画面与仿真同步。[工程构建器](Assets/Editor/LuminaProjectSetup.cs) · [资产生成器](Assets/Editor/LuminaProjectAssets.cs) · [光束渲染示例](Assets/Scripts/03_RenderingVFX/LaserBeamRenderer.cs)

### 修改关卡与回归测试

- **基础战役**使用 `Assets/Resources/Levels/Level_01.json` 至 `Level_12.json`。修改元件时，同时检查初始位姿、参考解位姿和移动或转角约束。例如第 1 关的镜面初始角为 15°，参考解为 45°，把向右的红光反射向上。已知入射和期望出射的单位方向时，单面镜的世界法线为 `normalize(referenceOut - referenceIn)`，其默认局部法线沿 Y 轴正方向。[第 1 关示例](Assets/Resources/Levels/Level_01.json) · [字段定义](Assets/Scripts/04_LevelsUI/LevelDataModels.cs)
- **训练营、星穹秘境和无尽挑战**在代码中定义。修改训练营或秘境后，可在 EditMode 运行 `AstralAndTutorialLevelTests`，检查开局、参考解和危险核。该测试类也覆盖编辑器初始模板与黑洞拖动。[关卡目录与生成器](Assets/Scripts/04_LevelsUI/SpecialModeCatalogs.cs) · [对应测试](Assets/Tests/EditMode/AstralAndTutorialLevelTests.cs)
- **全工程回归**在退出播放模式后运行。打开 `Window → General → Test Runner`，在 **EditMode** 和 **PlayMode** 页签分别点击 **Run All**。其中 PlayMode 的 `TestAll12LevelsSolvabilityRegression` 会用两个追踪后端逐关加载基础战役，步进物理、门体和接收器充能，检查通关事件。[PlayMode 集成测试](Assets/Tests/PlayMode/LaserIntegrationPlayModeTests.cs)

## 构建 Windows 64 位发行版

给当前 Unity 编辑器安装 Windows Build Support，完成场景配置后，在编辑模式下点击 `Tools → LuminaReflect → 3. Build Windows Standalone (.exe + .zip)`。工具按 `MainMenu → Gameplay → AlgorithmLab` 的顺序构建场景，并重新生成以下产物。[Windows 构建器](Assets/Editor/LuminaWindowsBuilder.cs)

- **本地运行**用 `Builds/LuminaReflect2D_Win64/LuminaReflect2D.exe`。
- **分发给玩家**用整个 `Builds/LuminaReflect2D_Win64.zip`，解压后保留可执行文件、数据目录和 DLL 的相对位置。仓库首页的下载链接使用发布文件名 `Builds/LuminaReflect-Windows-x64.zip`。更新该下载包时，将新生成的 ZIP 复制到这个路径即可。

## 存档与自定义关卡

游戏使用 `Application.persistentDataPath` 保存本地数据。在 Windows 资源管理器地址栏输入 `%USERPROFILE%\AppData\LocalLow\LuminaTeam\LuminaReflect2D` 可打开该目录。

- `lumina_save.json` 保存基础战役的解锁进度、星级、最佳步数和全局设置。测试首次启动时，先退出播放并备份主档及已有的 `lumina_save.json.bak`，再将两者移出存档目录。[存档实现](Assets/Scripts/04_LevelsUI/SaveSystem.cs)
- `CustomLevels/custom_level.json` 是游戏内编辑器导出和载入共用的文件。再次导出会覆盖这份 JSON，保留多个作品时先把上一份另存为其他文件名。[关卡编辑器](Assets/Scripts/04_LevelsUI/LevelEditorController.cs)
