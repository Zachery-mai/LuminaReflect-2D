# 贡献指南

修改经典 2D 初版时以 `main` 为基线，修改旗舰新版时以 `flagship-v2` 为基线。开发前先阅读[项目设计](PROJECT_DESIGN.md)，用 Unity Hub 以 **Unity 6000.3.16f1** 打开仓库根目录。

## 四个运行时程序集

下表列出每个 `.asmdef` 可以直接引用的项目内运行时程序集。依赖保持单向，禁止反向引用和循环引用。

| 程序集 | 所属模块 | 允许引用 |
| --- | --- | --- |
| `Lumina.OpticsCore` | 激光路径与反射算法 | 无 |
| `Lumina.GameplayLogic` | 镜面交互与游戏逻辑 | `Lumina.OpticsCore` |
| `Lumina.RenderingVFX` | 光束渲染与场景美术 | `Lumina.OpticsCore`、`Lumina.GameplayLogic` |
| `Lumina.LevelsUI` | 关卡、界面与集成 | `Lumina.OpticsCore`、`Lumina.GameplayLogic`、`Lumina.RenderingVFX` |

## 场景与资源生成

禁止手写 `.unity` 或 `.prefab` YAML。需要调整图层、材质、预制体、场景或 Build Settings 时，修改[编辑器构建器](Assets/Editor/LuminaProjectSetup.cs)或其调用的生成逻辑，再通过 Unity 编辑器菜单重新生成。

## 提交前回归清单

- [ ] 退出播放模式，运行 `Tools → LuminaReflect → 1. Setup Layers, Assets & Build All Scenes`（`BuildAllScenes`）。确认 MainMenu、Gameplay、AlgorithmLab 三个场景均已生成并列入 Build Settings，Console 无构建错误。
- [ ] 在 `Window → General → Test Runner` 的 **EditMode** 页签清除筛选，点击 **Run All**，记录通过数与总数。
- [ ] 在同一窗口的 **PlayMode** 页签清除筛选，点击 **Run All**，确认场景交互及基础战役 12 关可解性回归全部通过。
- [ ] 若修改基础关卡，再运行 `Tools → LuminaReflect → 2. Validate All 12 Levels (Math & Constraints)`，确认初始布局未通关、参考解命中目标。

在 PR 中注明目标分支、受影响的模式或关卡、构建结果和两组测试计数，方便课程团队按相同步骤复核。
