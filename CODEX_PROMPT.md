# Codex 工程实现提示词手册（《光迹解谜 LuminaReflect 2D》）

> **使用方式**：
> 1. 先在 Unity Hub 中创建一个空白 **2D (URP)** 或 **2D (Built-in)** 工程（推荐 Unity 2022.3 LTS 或 Unity 6），确保已安装 `com.unity.ugui` 与 `com.unity.test-framework`。
> 2. 将 [PROJECT_DESIGN.md](file:///e:/project/cg/PROJECT_DESIGN.md) 复制到 Unity 工程根目录，并将下方 **第 1 节** 的内容保存为工程根目录的 `AGENTS.md`（Codex 会自动读取它作为全局硬性规则）。
> 3. **强烈推荐使用第 2 节的“6 阶段分步提示词”**逐阶段交给 Codex 实现，质量最高、零偷工减料；如需一次性跑完，也可直接使用 **第 3 节的“全量单次提示词”**。

---

## 1. 全局工程规范（建议直接保存为 Unity 工程根目录 `AGENTS.md`）

```markdown
# AGENTS.md — LuminaReflect 2D (Unity 计算机图形学 4 人课程项目)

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
```

---

## 2. 推荐方案：分 6 阶段 Codex 提示词（逐阶段执行，质量最稳）

### Phase 1：程序集骨架 + 模块一（陈嘉一：光学数学与双引擎射线追踪核心）

```text
请先阅读根目录的 `PROJECT_DESIGN.md` 和 `AGENTS.md`，然后执行 Phase 1：搭建全部 `.asmdef` 程序集骨架，并完整实现【模块一：陈嘉一 — 激光路径计算与反射算法 (`Assets/Scripts/01_OpticsCore/`)】。

具体交付要求：
1. 创建目录与 `.asmdef` 文件：`Lumina.OpticsCore`、`Lumina.GameplayLogic`、`Lumina.RenderingVFX`、`Lumina.LevelsUI`、`Lumina.Editor`、`Lumina.Tests.EditMode`、`Lumina.Tests.PlayMode`，确保依赖为严格无环 DAG，且测试程序集配置正确的 `TestAssemblies` 与 `nunit.framework.dll`。
2. 在 `Assets/Scripts/01_OpticsCore/` 下完整实现以下脚本：
   - `LaserColor.cs`：`[Flags]` RGB 位掩码枚举（None/Red/Green/Blue/Yellow/Cyan/Magenta/White），提供 `ToUnityColor()`、`Filter(incoming, filter)`、`Combine(a, b)`、`MatchesRequirement(hitColor, requiredColor)` 及中文颜色名转换方法。
   - `OpticalMath.cs`：
     * 显式手写二维向量反射 `Reflect(Vector2 incidentDir, Vector2 normal)`（`R = D - 2 * dot(D, N) * N` 并归一化），同时返回入射角与反射角（度）；
     * 实现单面镜有效法线校准 `TryResolveMirrorNormal(...)`（命中正面锁定精确语义法线，背面/薄边判吸收）；
     * 实现斯涅尔折射与全内反射 `TryRefract(Vector2 dir, Vector2 normal, float n1, float n2, out Vector2 refractedDir, out bool isTIR)`；
     * 实现凸多边形内部解析光路追踪 `TraceInsideConvexPolygon(...)`，支持光线在折射玻璃块/棱镜内部发生折射穿出或多次全内反射（TIR），彻底规避 Physics2D 射线起点在碰撞体内部的自相交问题；
     * 实现纯二维射线-线段解析求交 `IntersectRaySegment(...)`（2D 叉积参数方程）。
   - `RayTraceModels.cs`：定义 `OpticalSurfaceType`、`EmitterSpec`、`RayTraceSettings`（含 `RayOriginEpsilon = 0.0025f`、`MaxBounces = 20`、`MaxTotalSegments = 64`、`MaxRayDistance = 40f`、`MinEnergyThreshold = 0.05f`）、`RaySegment`、`SurfaceHitSummary`、`RayTraceStats`、`RayTraceResult`、`EngineComparisonReport`。
   - `IOpticalSurface.cs` & `ILaserPathCalculator.cs`：严格按 `PROJECT_DESIGN.md` 第 5 节接口契约定义。
   - `LaserPathCalculator.cs`：基于 `Physics2D.Raycast` + 广度优先队列（BFS）实现多发射器、多分支光学树（支持 PlaneMirror、BeamSplitter、ColorFilter、RefractiveBlock、Absorber、Receiver、OpticalSwitch），内置：
     * ε 起点偏移防自相交；
     * 单路最大反射次数截断 + 全图总段数上限 + 能量衰减剪枝；
     * 闭合循环回路检测（量化位置与方向哈希判重，标记 `LoopDetected` 并安全终止）；
     * 为每条连续无分叉同色路径分配连续 `ChainId`，供渲染模块链式合并。
   - `AnalyticalRayTracer2D.cs`：不依赖 `Physics2D` 的纯解析几何 2D 射线追踪引擎（直接读取场景中各 `IOpticalSurface.GetWorldConvexPolygon()` 线段集合进行 BFS 追踪），并提供 `CompareResults(RayTraceResult physicsRes, RayTraceResult analyticalRes)` 计算最大/平均交点位置误差与角度误差。

完成后请自检所有 `01_OpticsCore` 文件的命名空间、using 引用与 C# 语法，确保零编译错误、零外部模块依赖。
```

---

### Phase 2：模块二（袁张杰：镜面交互、约束、撤销重做、机关与充能逻辑）

```text
请继续执行 Phase 2：完整实现【模块二：袁张杰 — 镜面交互与游戏逻辑 (`Assets/Scripts/02_GameplayLogic/`)】。

具体交付要求（严格引用 `Lumina.OpticsCore`，不依赖 Rendering 或 UI 模块）：
1. `InputAdapter.cs`：统一封装鼠标位置、左/右键按下抬起、滚轮、键盘按键（Q/E/R/Tab/Esc/Left/Right/Shift/Ctrl+Z/Ctrl+Y），同时兼容 Legacy Input Manager 与新版 Input System（使用条件编译 `#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER`）。
2. `OpticalSurfaceBehaviour.cs`：挂载在所有光学物体与障碍物上的基础组件，实现 `IOpticalSurface`，根据 `BoxCollider2D` 或 `PolygonCollider2D` 实时计算世界空间 `ReflectiveNormal` 与 `GetWorldConvexPolygon()`，并支持动态开关碰撞状态。
3. `LaserEmitter.cs`：激光发射器组件，提供方向、出射口偏移、颜色、初始能量与开关状态，转换为 `EmitterSpec`。
4. `OpticConstraints.cs`：
   - 支持 `MoveConstraintMode`（`Locked`、`Rail` 线段投影滑动、`Area` 矩形区域钳制）；
   - 支持 `CanRotate` + `UseAngleLimit` + `[MinAngleDeg, MaxAngleDeg]`（正确处理跨越 ±180° 边界的规范化角度钳制）。
5. `InteractableOptic.cs` & `RotationHandleGizmo.cs`：
   - 维护唯一 `OpticId`、初始姿态、参考解姿态、约束配置、选中/悬停状态；
   - `RotationHandleGizmo` 在元件被选中时动态显示外围旋转操控环与可拖拽圆点手柄，支持直接拖动手柄旋转。
6. `CommandHistory.cs`：基于命令模式的 Undo / Redo 历史栈，记录每次拖拽/旋转前后的位置与角度，暴露 `CanUndo`、`CanRedo`、`MoveCount` 及变化事件。
7. `OpticalInputController.cs`：
   - 精确屏幕坐标转 2D 世界坐标（`z = 0`）；
   - 点击选中元件；按住主体平滑拖拽（带按下偏移锚点，经约束钳制 + `Physics2D.OverlapBox` 防重叠碰撞与单轴贴墙滑动回退，禁止穿墙或重叠）；
   - 支持外围旋转手柄拖拽旋转、鼠标滚轮调角、键盘 `Q/E` 与方向键调角（默认 `5°` 吸附，按住 `Shift` 为 `0.5°` 精细微调）；
   - 操作结束自动压入 `CommandHistory` 并触发仿真重算。
8. `TargetReceiver.cs`、`OpticalSwitch.cs`、`LaserGate.cs`、`LevelRuleEvaluator.cs`：
   - `TargetReceiver`：检测本帧命中颜色是否满足 `RequiredColor`（含 RGB 叠加），支持 `ChargeDuration = 0.55f` 平滑充能与失光回落，防止拖拽扫过瞬间误判通关；
   - `OpticalSwitch`：支持颜色要求、`Hold / Latch` 两种触发模式以及 `0.15s` 失光防抖延迟；
   - `LaserGate`：绑定开关 ID 列表（支持 `Any / All` 逻辑），平滑滑动开关门，**门体移动期间每帧通知仿真管理器 MarkDirty()**；
   - `LevelRuleEvaluator`：检测所有必需接收器充满后触发 `OnLevelCleared(LevelClearStats)`，按步数/提示使用情况计算 1~3 星评价。
9. `LaserSimulationManager.cs`：
   - 实现 `ILaserSimulationEvents`，统一注册管理关卡内所有发射器、表面、接收器、开关、门与交互元件；
   - 实现**脏标记优化**（仅在物体变换、门体移动、设置变更或强制刷新时重算，统计缓存命中率与耗时）；
   - 支持运行时在 `Physics2D` 与 `Analytical2D` 两种追踪后端之间切换，并能一键运行双引擎误差对照（供算法实验室使用）；
   - 提供 `ApplySolutionForValidation()` 与 `ResetAllOpticsToInitial()` 方法，便于测试与重置。

完成后自检 `Lumina.GameplayLogic` 全部代码，确保零编译错误、事件解绑干净无内存泄漏。
```

---

### Phase 3：模块三（翟子璇：跨管线激光 Shader、三层叠光对象池、粒子与图形学可视化层）

```text
请继续执行 Phase 3：完整实现【模块三：翟子璇 — 光束渲染与场景美术 (`Assets/Shaders/` 与 `Assets/Scripts/03_RenderingVFX/`)】。

具体交付要求：
1. `Assets/Shaders/LaserBeam2D.shader`：
   - 编写标准 `CGPROGRAM` 透明加法混合 Unlit Shader（`Queue=Transparent`, `Blend SrcAlpha One`, `ZWrite Off`, `Cull Off`），确保同时兼容 Built-in 2D 与 URP 2D，绝不出现粉红报错；
   - 实现基于 `uv.y` 的柔和径向边缘衰减、基于 `uv.x - _Time.y * _FlowSpeed` 的行波能量脉冲、`LineRenderer` 顶点色叠加与 `_HDRMultiplier` 发光增强。
2. `ProceduralSpriteFactory.cs`：
   - 全程序化生成高清抗锯齿 `Sprite` 与 `Texture2D`（零外部美术资源依赖）：
     * 深靛蓝光学实验室网格背景纹理；
     * 柔光圆形光斑与十字星芒（用于粒子与反射点辉光）；
     * 平面镜（金属暗背板 + 高亮银青镀膜正面，一眼区分正反面）；
     * 半透分光镜（斜纹玻璃框架）、滤色片（对应颜色晶格）、折射玻璃块（冰蓝半透折光边框）；
     * 激光发射器炮口、光学开关靶标、激光门机械条纹板、充能接收器靶心、旋转手柄圆环与轨道节点。
3. `BeamSegmentPool.cs` & `LaserBeamRenderer.cs`：
   - 订阅 `ILaserSimulationEvents.OnRayTraceUpdated`；
   - 将相同 `ChainId` 的连续 `RaySegment` 合并为平滑折线（`numCornerVertices = 4`, `numCapVertices = 4`）；
   - 为每条链渲染 **三层叠光结构**（Outer Glow 宽度 0.36 / Main Beam 宽度 0.12 / Hot Core 宽度 0.045），使用零 GC 对象池复用，并严格分配至 `LaserGlow` 与 `LaserCore` Sorting Layers；
   - 根据 `segment.Energy` 动态微调宽度与透明度。
4. `OpticalVFXManager.cs`：
   - 对象池化管理发射器充能光晕、镜面反射火花粒子 + 星芒、障碍物吸收火星、以及每个 `TargetReceiver` 周围的世界空间径向充能进度环与充满爆发脉冲；
   - 所有粒子与光斑均使用程序化纹理与加法混合材质，配置在 `VFX` Sorting Layer。
5. `CGMathOverlayRenderer.cs`（计算机图形学答辩亮点，按 `Tab` 一键切换）：
   - 实时为每处碰撞点绘制：
     * 亮绿色表面法向量 $\vec{N}$ 箭头；
     * 青色入射角 $\theta_i$ 与金色反射角 $\theta_r$ 扇形圆弧；
     * 碰撞点世界空间角度标注（`θi=45.0° | θr=45.0°`，全反射标注 `TIR!`）；
     * 每段射线中点方向箭头、反射序号 `#0, #1...` 与能量百分比；
   - 渲染在 `MathOverlay` Sorting Layer，关闭时零渲染开销。
6. `SceneVisualStyler.cs` & `ProceduralAudioManager.cs`：
   - `SceneVisualStyler`：渲染实验室坐标网格背景、各光学元件的合法轨道虚线、移动区域边框、旋转合法扇区、选中外框高亮以及“提示幽灵轮廓”；
   - `ProceduralAudioManager`：通过 `AudioClip.Create` 在内存合成 4 种轻量化程序音效（旋转吸附滴答声、开关激活提示音、充能完成和谐音、通关胜利和弦），支持静音与音量调节。

完成后自检所有 Shader 语法、Sorting Layer 名称一致性（与 `PROJECT_DESIGN.md` 第 3.5 节完全一致）及零外部资源硬引用。
```

---

### Phase 4：模块四上半部分（郝欣康：JSON 关卡加载器、12 关精确关卡数据、UI 体系与算法实验室）

```text
请继续执行 Phase 4：完整实现【模块四上半部分：郝欣康 — 关卡设计、界面与存档系统 (`Assets/Scripts/04_LevelsUI/` 与 `Assets/Resources/Levels/`)】。

具体交付要求：
1. `LevelDataModels.cs` & `LevelLoader.cs`：
   - 定义完整可序列化的 JSON 关卡数据模型（支持 `JsonUtility`）：关卡元信息、发射器、可交互/固定光学元件（含 `initialPos/initialAngleDeg` 与 `solutionPos/solutionAngleDeg`、约束参数）、障碍物、光学开关、激光门、目标接收器；
   - `LevelLoader` 从 `Resources/Levels/Level_01` ~ `Level_12` 加载 JSON，清空旧关卡对象并动态实例化完整场景元素，向 `LaserSimulationManager` 与 `SceneVisualStyler` 注册，支持热重置（`ResetLevel`）与切换关卡；
   - 实现“幽灵提示”接口：找出当前偏离参考解最远的 1 个可交互元件，将其参考位姿交给 `SceneVisualStyler` 绘制提示轮廓。
2. 生成全部 12 关 JSON 文件（`Assets/Resources/Levels/Level_01.json` ~ `Level_12.json`）：
   - 严格对应 `PROJECT_DESIGN.md` 第 4.2 节的 12 关难度递进设计（从单次反射 → 轨道双反射 → 限角三反射 → 滤色片 → 分光镜 → 折射玻璃块 → 光控激光门 → RGB 混色 → 双门互锁 → 6次反射镜廊 → 三原色分离合成 → 全机制综合终极关）；
   - **极其重要**：每一关的 `solutionPos` 与 `solutionAngleDeg` 必须经过严格二维解析几何推导（明确保证：对于发射器出射方向 D_in 和目标反射方向 D_out，平面镜法线方向为 normalize(-D_in + D_out)，角度换算与 `OpticalSurfaceBehaviour.ReflectiveNormal` 坐标系定义完全一致！），并且开局打乱态 `initialPos/initialAngleDeg` 严格落在合法约束范围内且绝不会在初始状态直接通关！
3. `SaveSystem.cs` & `GameFlowManager.cs`：
   - JSON 本地存档（`Application.persistentDataPath/lumina_save.json`）：记录每关解锁状态、最高星级、最佳步数、全局设置（音量、吸附默认开关、遥测面板开关、演示全解锁模式）；
   - `GameFlowManager` 跨场景单例调度 `MainMenu` / `Gameplay` / `AlgorithmLab` 场景切换与当前选定关卡传递。
4. 纯代码构建高颜值暗夜光学风格 UI（`RuntimeUIBuilder.cs` + 4 个界面控制器）：
   - `RuntimeUIBuilder.cs`：封装安全 `GetDefaultFont()` 与统一样式按钮/面板/卡片工厂，自动创建 1920×1080 `CanvasScaler` 与 `EventSystem`；
   - `MainMenuUI.cs`：标题画面、开始/继续、12 关选关、进入“图形学算法实验室”、设置弹窗、退出；
   - `LevelSelectUI.cs`：4 章节 × 3 关网格卡片（显示星级、最佳步数、锁定态）+ 右上角“演示模式：全解锁开关”（方便答辩演示任意关卡）；
   - `GameplayHUD.cs`：顶部状态栏（关卡名、实时反射数、光路总段数、步数、目标充能进度）、右侧/底部快捷按钮（撤销/重做/重置/提示/`Tab` 图形学原理视图/`F1` 性能遥测面板/暂停菜单）及可关闭教学提示条；
   - `VictoryPanelUI.cs`：通关弹窗（1~3 星显示、用时、步数、反射数、下一关/重玩/返回选关）；
   - `AlgorithmLabController.cs`：图形学算法实验室控制器，提供 4 个一键实验预设（单次反射角度实验、平行双镜 20 次截断实验、双分光镜 64 段保护实验、折射块与全内反射临界角实验），可实时切换 `Physics2D` / `Analytical2D` 后端并展示实时误差对比面板（最大位置误差、最大角度误差、双引擎耗时微秒数、射线总段数）。

完成后请再次人工核对 `Level_01.json` ~ `Level_12.json` 中每一关的镜面法线朝向公式（确保反射面朝向来光而不是镜背朝向来光！）。
```

---

### Phase 5：一键工程引导工具与关卡可解性校验器 (`Assets/Editor/`)

```text
请继续执行 Phase 5：实现 `Assets/Editor/` 下的一键工程自动构建工具与编辑器关卡校验工具，彻底免除手动配置 Inspector 和手写场景 YAML 的烦恼。

具体交付要求：
1. `Assets/Editor/LuminaProjectSetup.cs`：
   - 提供顶部菜单项：`Tools/LuminaReflect/1. Setup Layers, Assets & Build All Scenes`；
   - 通过 `SerializedObject` 修改 `ProjectSettings/TagManager.asset`，自动注册 3 个物理 Layer（`OpticalSurface`、`Obstacle`、`Interactable`）与全部 10 个 Sorting Layers（按 `Background` -> `WorldUI` 精确顺序）；
   - 自动生成并保存 `Assets/Materials/LaserBeamMat.mat`（绑定 `Assets/Shaders/LaserBeam2D.shader`）以及所需 Prefab 到 `Assets/Prefabs/`；
   - 使用 `EditorSceneManager.NewScene` 自动创建并保存三个完整可运行场景到 `Assets/Scenes/`：
     * `MainMenu.unity`（正交深靛蓝主相机 + `GameFlowManager` + `ProceduralAudioManager` + `MainMenuUI`）；
     * `Gameplay.unity`（正交主相机 `orthographicSize = 5.2f` + `LaserSimulationManager` + `OpticalInputController` + `LaserBeamRenderer` + `OpticalVFXManager` + `CGMathOverlayRenderer` + `SceneVisualStyler` + `LevelLoader` + `GameplayHUD` + `VictoryPanelUI`）；
     * `AlgorithmLab.unity`（正交主相机 + 完整光路仿真与渲染组件 + `AlgorithmLabController`）；
   - 自动将这三个场景按顺序写入 `EditorBuildSettings.scenes`（`MainMenu` 排第 0 位），并打印清晰的构建完成汇总日志。
2. `Assets/Editor/LevelSolvabilityValidator.cs`：
   - 提供顶部菜单项：`Tools/LuminaReflect/2. Validate All 12 Levels (Math & Constraints)`；
   - 遍历 `Resources/Levels/Level_01` ~ `Level_12`，利用 `AnalyticalRayTracer2D` 检验：
     * JSON 字段合法性、所有初始姿态与参考解姿态是否在约束范围内；
     * 初始态是否误触发通关（必须未通关）；
     * 施加参考解（并在存在开关与激光门时迭代模拟门体开启状态）后，所有目标接收器是否均被正确颜色命中！
   - 在 Console 输出逐关表格报告，若有任一关卡偏差，直接打印偏差目标坐标与实际光路终点，便于立即精修 JSON。
```

---

### Phase 6：模块四下半部分（郝欣康：EditMode & PlayMode 全套自动化测试与终审修复）

```text
请继续执行 Phase 6：完整实现【模块四下半部分：郝欣康 — 自动化集成测试套件 (`Assets/Tests/`)】，并对全工程做一次严格代码审查与静态自检。

具体交付要求：
1. `Assets/Tests/EditMode/OpticsMathAndTraceTests.cs`：
   - `TestReflectionFormula_StandardAngles`：测试 30°、45°、60°、75° 入射角，断言反射方向与理论向量误差 `< 1e-4f`，且 `|θi - θr| < 1e-3f`；
   - `TestSingleSidedMirrorBackfaceAbsorption`：验证击中单面镜背面时判为吸收而非反射；
   - `TestSnellRefractionAndTotalInternalReflection`：验证空气(1.0)→玻璃(1.5)折射满足 `n1*sin(θ1) == n2*sin(θ2)`，以及玻璃→空气超临界角(>41.81°)时触发全内反射 `isTIR == true`；
   - `TestRGBFilteringAndAdditiveMixing`：验证滤色与三原色叠加真值表；
   - `TestAnalyticalRaySegmentIntersection`：验证纯解析 2D 射线-线段求交精度；
   - `TestAll12LevelJsonSchemasAndConstraints`：加载 12 关 JSON，断言结构完整、初始姿态与参考解均满足各自轨道/区域/角度约束。
2. `Assets/Tests/PlayMode/LaserIntegrationPlayModeTests.cs`：
   - `TestSingleBouncePhysicsRaycastAccuracy`：搭建发射器+45°镜面+接收器，验证准确命中；
   - `TestParallelMirrorsMaxBounceTruncation`：搭建双平行镜互照场景，验证准确在 `MaxBounces = 20` 处截断，无自相交、无无限循环；
   - `TestDoubleBeamSplitterSegmentCap`：搭建双分光镜互照场景，验证在 `MaxTotalSegments = 64` 内安全终止；
   - `TestObstacleOcclusionAndDynamicLaserGate`：动态插入障碍物验证接收器失光；再用激光照射 `OpticalSwitch` 等待 `LaserGate` 滑开，验证下游 `TargetReceiver` 成功充能；
   - `TestUndoRedoAndLevelResetCleanliness`：移动镜面、执行 Undo/Redo 与 Reset，断言位置/角度、门状态、接收器进度、命令栈全部正确复位；
   - `TestPhysicsVsAnalyticalEngineConsistency`：在同一多反射测试场景运行双引擎，断言最大交点位置误差 `< 0.02f`；
   - `TestAll12LevelsSolvabilityRegression`：遍历加载 `Level_01` ~ `Level_12`，断言每关初始态均未通关，施加参考解并步进物理与门控后，**12/12 关全部目标接收器均被正确颜色命中并触发通关**！
3. 终审自检：
   - 核查所有 `.asmdef` 引用、命名空间、跨模块调用、Shader 语法、JSON 格式、法线朝向一致性，确保不存在任何编译报错、循环引用或空引用风险；
   - 在根目录生成一份简洁的 `README_RUN.md`，说明打开 Unity 后点击一键菜单运行游戏与测试的 3 个步骤。
```

---

## 3. 备选方案：一键全量 Codex 提示词（适合长上下文自主 Agent 模式）

如果你希望直接发一条完整指令让 Codex 自主规划并持续写完整个项目，请直接复制下方内容：

```text
请仔细阅读项目根目录的 `PROJECT_DESIGN.md`，按照其中的四模块架构与接口契约，在本 Unity 工程中从零完整实现《光迹解谜（LuminaReflect 2D）》二维激光解谜游戏。

请严格遵守以下核心规范：
1. 【四模块严格解耦】：按 `PROJECT_DESIGN.md` 第 2.1 节与第 4 节建立 4 个独立运行时 `.asmdef`（`Lumina.OpticsCore`、`Lumina.GameplayLogic`、`Lumina.RenderingVFX`、`Lumina.LevelsUI`）以及 `Lumina.Editor`、`Lumina.Tests.EditMode`、`Lumina.Tests.PlayMode`，保持无环依赖。每个核心脚本顶部写明所属模块与对应分工同学姓名，附清晰中文注释。
2. 【计算机图形学核心深度】：
   - 模块一（陈嘉一）：显式手写二维反射公式 R = D - 2(D·N)N、单面镜语义法线校准（抗边角抖动）、斯涅尔折射与凸多边形内部解析全反射（规避 Physics2D 碰撞体内部射线缺陷）、RGB 位掩码滤色混色、BFS 光路树 + ε 偏移防自相交 + MaxBounces(20)/MaxTotalSegments(64)/闭环检测，并额外实现纯解析几何 2D 射线追踪引擎 `AnalyticalRayTracer2D` 与误差对比报告。
   - 模块二（袁张杰）：封装兼容新旧 Input System 的 `InputAdapter`，实现屏幕-世界坐标转换、平滑拖拽+防重叠回退、外围旋转操控环+滚轮/键盘双精度（5°/0.5°）旋转、轨道/区域/限角约束、Command 撤销重做、脏标记仿真调度、目标防抖充能、光学开关与平滑防抖激光门联动及三星判定。
   - 模块三（翟子璇）：编写跨管线兼容（Built-in 2D & URP 2D 零报错）的 `LaserBeam2D.shader`、链式合并三层叠光 `LineRenderer` 对象池、全程序化矢量精灵工厂与程序化音效合成器、反射/灼烧/充能粒子特效、10 层 Sorting Layers 规范，以及按 `Tab` 一键开启的图形学法线/入射反射角实时可视化层 `CGMathOverlayRenderer`。
   - 模块四（郝欣康）：JSON 驱动关卡加载器与幽灵提示系统、经过严格二维几何推导确保 100% 可解的 `Level_01.json` ~ `Level_12.json`、纯代码构建暗夜光学风格 UI（主菜单/12关选关含答辩全解锁开关/局内HUD/结算/本地存档）与“图形学算法实验室”双引擎对照场景，以及完整 EditMode & PlayMode 自动化测试套件（含 12 关全自动可解性回归测试）。
3. 【零手写 YAML，一键工程构建】：严禁手写 `.unity` 或 `.prefab` YAML 文件！必须编写 `Assets/Editor/LuminaProjectSetup.cs`（菜单一键注册 Layers/Sorting Layers、生成材质/Prefab/3个场景与 BuildSettings）和 `Assets/Editor/LevelSolvabilityValidator.cs`（一键校验 12 关可解性）。UI 统一使用 `UnityEngine.UI` + 安全字体回退，不依赖外部美术、音频或未初始化的 TMP 资源。
4. 【自检与零占位符】：禁止任何 TODO 或占位实现。全部编写完成后，逐一检查所有 `.asmdef` 引用、C# 语法、Shader 语法、以及 12 关 JSON 中每面镜子的法线朝向与反射光路几何正确性，并生成 `README_RUN.md` 说明在 Unity 中的一键运行步骤。
```

---

## 4. 在 Unity 中运行与验收 Codex 产出的 4 步清单

Codex 生成完所有代码后，按以下 4 步即可在 2 分钟内验收跑通：

1. **打开 Unity 工程并确认零编译错误**：检查 Console 面板无红色编译报错（若使用 Unity 6 且弹出 Input System 相关提示，可在 `Project Settings -> Player -> Active Input Handling` 选 `Both`）。
2. **一键自动构建工程**：点击 Unity 顶部菜单：
   - `Tools -> LuminaReflect -> 1. Setup Layers, Assets & Build All Scenes`
   - `Tools -> LuminaReflect -> 2. Validate All 12 Levels (Math & Constraints)`（确认 Console 输出 **12/12 PASS**；若某关有微小坐标偏差，把 Console 报错信息直接贴回给 Codex 即可 10 秒精准修复！）
3. **运行自动化测试**：打开 `Window -> General -> Test Runner`，分别运行 **EditMode** 和 **PlayMode** 全部测试，确认全部绿条通过。
4. **实机体验与答辩预演**：打开 `Assets/Scenes/MainMenu.unity` 点击 Play，依次验证：
   - 正常拖动/旋转镜面（鼠标手柄 + 滚轮 + `Shift` 微调 + `Ctrl+Z` 撤销）；
   - 按 `Tab` 查看实时法线 $\vec{N}$ 与 $\theta_i = \theta_r$ 角度弧线；
   - 进入 `AlgorithmLab` 验证平行双镜 20 次截断与 `Physics2D vs 解析几何 2D` 误差数据；
   - 切到第 6 关（折射）、第 7 关（分光+激光门）、第 8 关（RGB 混色）体验完整机制。
