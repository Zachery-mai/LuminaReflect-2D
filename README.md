# 光迹解谜 · LuminaReflect 2D

一个有 12 个关卡的二维光学解谜游戏。玩家移动或旋转光学元件，让指定颜色的光束持续照亮接收器。Windows 玩家可直接解压发行包，双击 `LuminaReflect.exe` 开始游戏。[Windows 64 位免安装版](Builds/LuminaReflect-Windows-x64.zip)

## 在编辑器中运行

用 Unity Hub 打开项目根目录，选择工程版本 **Unity 6000.3.29f1**，等待资源导入和脚本编译完成。

1. **生成工程。** 点击 `Tools → LuminaReflect → 1. Setup Layers, Assets & Build All Scenes`，自动配置图层、材质、预制体和三个游戏场景。Console 会显示构建结果。
2. **校验并运行游戏。** 点击同一菜单下的 `2. Validate All 12 Levels (Math & Constraints)`，在 Console 查看十二关报告。在 Project 窗口双击 [MainMenu.unity](Assets/Scenes/MainMenu.unity)，按 **Play**，从主菜单选择「开始游戏」或「算法实验室」。
3. **运行自动化测试。** 退出播放模式，打开 `Window → General → Test Runner`。在 **EditMode** 和 **PlayMode** 页签分别点击 **Run All**，等待各自完成。展开 `Lumina.Tests.EditMode` 或 `Lumina.Tests.PlayMode` 可查看每个用例的结果和失败断言。

主菜单由脚本在运行时创建。打开 `MainMenu` 后，Scene 视图里看到相机和网格是正常的，按 **Play** 后可在 **Game** 视图操作菜单。

## 源码与模块分工

| 程序集与源码 | 负责人 | 修改入口 | 引用的项目内程序集 |
| --- | --- | --- | --- |
| [Lumina.OpticsCore](Assets/Scripts/01_OpticsCore/) | 陈嘉一 | 反射、折射、RGB 运算和两个追踪后端 | 无 |
| [Lumina.GameplayLogic](Assets/Scripts/02_GameplayLogic/) | 袁张杰 | 镜面交互、撤销重做、接收器、开关和门 | OpticsCore |
| [Lumina.RenderingVFX](Assets/Scripts/03_RenderingVFX/) | 翟子璇 | 光束合并、特效、角度标注和程序音效 | OpticsCore、GameplayLogic |
| [Lumina.LevelsUI](Assets/Scripts/04_LevelsUI/) | 郝欣康 | 关卡装载、菜单、HUD、存档和算法实验室 | OpticsCore、GameplayLogic、RenderingVFX |

`LaserSimulationManager` 重新计算光路后会发布 `OnRayTraceUpdated`。新增显示效果时，在 `OnEnable` 订阅、在 `OnDisable` 退订，并处理结果为 `null` 的情况。重置关卡或停用仿真时，这个通知用于清除上一帧的光束。[光束渲染示例](Assets/Scripts/03_RenderingVFX/LaserBeamRenderer.cs) · [设计文档第 5 节](PROJECT_DESIGN.md#5-跨模块稳定接口契约) · [程序集约束](AGENTS.md)

调整默认场景组件、图层、材质或预制体时，修改 [工程构建器](Assets/Editor/LuminaProjectSetup.cs) 或 [资产生成器](Assets/Editor/LuminaProjectAssets.cs)，再运行第 1 个菜单。共享工程时一并保留 `Assets` 下的 `.meta`、`Packages` 和 `ProjectSettings`，其他开发者重新导入后即可解析同一组资源引用。

## 修改关卡与排查光路

1. **编辑关卡数据。** 12 关位于 `Assets/Resources/Levels/`。以第 1 关为例，镜面的 `initialAngleDeg` 为 15°，`solutionAngleDeg` 为 45°。初始和参考位姿都要满足 `constraints`，开局光路稳定后应至少有一个目标无法充满。[第 1 关 JSON](Assets/Resources/Levels/Level_01.json) · [关卡字段定义](Assets/Scripts/04_LevelsUI/LevelDataModels.cs)
2. **检查镜面朝向。** 单面矩形镜的镀膜法线默认沿局部 Y 正方向。若已知入射和期望出射的单位方向，世界法线为 `normalize(referenceOut - referenceIn)`。第 1 关从右行转为上行，对应左上的法线。可以在游戏里按 **Tab** 看实际命中点和法线，或到「算法实验室」比较两个后端的交点误差。
3. **验证可解性。** 运行第 2 个菜单，查看 Console 是否显示 **12/12 关通过**。若某关失败，报告会给出目标位置和实际光路终点。涉及门控或多色接收器时，再在 PlayMode 运行 `TestAll12LevelsSolvabilityRegression`，它会步进物理、门体和充能，在两个后端逐关检查通关事件。[集成测试](Assets/Tests/PlayMode/LaserIntegrationPlayModeTests.cs)

## 构建 Windows 64 位发行版

1. 在 Unity 6 打开 `File → Build Profiles`，选择 **Windows**。若缺少平台模块，通过 Unity Hub 给当前编辑器安装 Windows Build Support。若当前启用的是其他平台，点击 **Switch Profile**。架构选择 **Intel 64-bit**，适用于 Intel 和 AMD 的 x64 电脑。[Unity 6.3 Windows 构建设置](https://docs.unity3d.com/6000.3/Documentation/Manual/WindowsStandaloneBinaries.html)
2. 使用工程的共享场景列表，确认已勾选的顺序为 `MainMenu → Gameplay → AlgorithmLab`。发布时关闭 **Development Build**，点击 **Build**，输出到工程下单独的目录，例如 `Builds/Windows-x64/`。
3. 将可执行文件、对应的 `_Data` 目录、`UnityPlayer.dll`、`MonoBleedingEdge` 和同目录的其他运行文件一起压缩，保持相对位置。交付前在 Windows 上解压，打开主菜单、进入第 1 关并完成一次反射，能同时检查字体、输入和光束显示。

## 本地存档

通关记录和设置保存在 `Application.persistentDataPath`。按本工程的公司名和产品名，在 Windows 资源管理器地址栏输入 `%USERPROFILE%\AppData\LocalLow\DefaultCompany\LuminaReflect 2D` 即可找到 `lumina_save.json`。如需测试首次启动，先退出游戏或编辑器播放模式，把主档和已有的 `lumina_save.json.bak` 一起移到备份目录。主档缺失时游戏会尝试读取备份。[存档实现](Assets/Scripts/04_LevelsUI/SaveSystem.cs)
