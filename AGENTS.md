你正在开发一个面向计算机图形学课程的 Unity 2D 激光解谜游戏《LuminaReflect 2D》。
请先完整阅读根目录的 `PROJECT_DESIGN.md`，并严格遵守以下不可违反的工程约束：

## 硬性架构约束
1. **四人分工 1:1 严格解耦（4 个独立 Assembly Definition）**：
   - `Assets/Scripts/01_OpticsCore/` -> `Lumina.OpticsCore.asmdef`（陈嘉一，**禁止引用任何 Gameplay/UI/Rendering 程序集**）
   - `Assets/Scripts/02_GameplayLogic/` -> `Lumina.GameplayLogic.asmdef`（袁张杰，仅引用 `Lumina.OpticsCore`）
   - `Assets/Scripts/03_RenderingVFX/` -> `Lumina.RenderingVFX.asmdef`（翟子璇，引用 `Lumina.OpticsCore`、`Lumina.GameplayLogic`）
   - `Assets/Scripts/04_LevelsUI/` -> `Lumina.LevelsUI.asmdef`（郝欣康，引用前三个程序集）
   - `Assets/Editor/` -> `Lumina.Editor.asmdef`（`"includePlatforms": ["Editor"]`，引用上述四个程序集）
   - `Assets/Tests/EditMode/` -> `Lumina.Tests.EditMode.asmdef`（配置 `TestAssemblies`、`UNITY_INCLUDE_TESTS`、`nunit.framework.dll`、`Editor` 平台）
   - `Assets/Tests/PlayMode/` -> `Lumina.Tests.PlayMode.asmdef`（配置 `TestAssemblies`、`UNITY_INCLUDE_TESTS`、`nunit.framework.dll`）
2. **禁止手写 `.unity` 场景 YAML 与 `.prefab` YAML**：
   - 所有 Layer、Sorting Layer、材质、Prefab、3 个场景（`MainMenu.unity`、`Gameplay.unity`、`AlgorithmLab.unity`）与 Build Settings 必须通过 `Assets/Editor/LuminaProjectSetup.cs` 使用 Unity Editor API 自动构建！
3. **跨管线 & 跨版本零报错兼容（Unity 2022.3 LTS / Unity 6，Built-in 2D / URP 2D）**：
   - `Assets/Shaders/LaserBeam2D.shader` 必须使用标准 `CGPROGRAM` 加法透明 Unlit Shader，禁止依赖 URP 专有 `.hlsl` include 路径，确保任何渲染管线均绝不出现粉红报错材质。
   - 运行时 UI 统一使用 `UnityEngine.UI`（不要强依赖未导入 Essentials 的 TextMeshPro），字体获取封装 `GetDefaultFont()`，按顺序尝试 `LegacyRuntime.ttf` -> `Arial.ttf` -> `Font.CreateDynamicFontFromOSFont("Arial", 24)`。
   - 输入读取封装轻量 `InputAdapter`：兼容 Legacy Input Manager，并在 `#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER` 下兼容新版 Input System，禁止直接裸写不兼容代码导致运行时崩溃。
4. **禁止偷工减料与占位符**：
   - 禁止 `// TODO`、`NotImplementedException`、空方法或虚假关卡数据。
   - 向量反射公式 `R = D - 2 * dot(D, N) * N`、斯涅尔折射与全内反射、解析几何 2D 射线-线段求交必须显式手写实现并带清晰中文注释。
   - 12 个 JSON 关卡的坐标与角度必须经过数学推导验证，确保参考解 100% 命中目标、初始态绝不误通关。
5. **代码风格与注释**：
   - 每个核心脚本文件顶部注明所属模块与作者分工标识（如 `// Module 1: 激光路径计算与反射算法 (陈嘉一)`），类与核心数学函数附带规范 XML 中文注释，方便课程答辩审阅。