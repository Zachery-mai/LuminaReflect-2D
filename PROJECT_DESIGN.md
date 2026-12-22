# 《光迹解谜（LuminaReflect 2D）》——基于 Unity LineRenderer 与向量反射算法的二维激光解谜游戏设计与实现

> **课程背景**：计算机图形学课程设计（4人团队项目）  
> **技术栈**：Unity 2022.3 LTS / Unity 6（完美兼容 **URP 2D** 与 **Built-in 2D**）+ C# + 自定义流光 Shader + Unity Test Framework  
> **核心理念**：四模块严格解耦（4 个独立 `.asmdef` 程序集，与 4 位同学分工 1:1 映射）+ 图形学深度拉满 + 零外部素材依赖 + Code-First 编辑器一键构建（专为 Codex 高可靠落地优化）

---

> 当前版本的关卡结构与原始设计分开记录。基础模式共 12 个双布局关位，星穹试炼 6 关，星穹远征 8 关。任一有效路线即可通关，复苏按关位首次完成计数。详见[玩法与运行说明](README.md)和[远征实测](Reports/Voyage.md)。

> 新手训练营九课、八轮一组的无尽挑战、十二项算法实验与六份工坊蓝图都复用实际光学规则，单独管理练习成绩和作品。主菜单、游戏和实验室继续使用原有三个场景。见[四个模式的验证记录](Reports/Modes.md)。

## 1. 为什么这是“最优解”：六大技术含金量与避坑设计

如果只写几十行 `Physics2D.Raycast` + `Vector2.Reflect` 画折线，既撑不起四个人的工作量，也拿不到计算机图形学高分。同时，常规 2D 激光解谜项目在 Unity 实现中极易踩坑（**掠射角法线抖动、折射进出体自相交、Shader 跨管线变粉红、关卡坐标手算偏差导致无解、AI 手改 `.unity` YAML 报错**）。

本方案逐一给出了最优工程与图形学解决方案：

1. **双引擎光学核心 + 解析折射棱镜（彻底解决 2D 物理射线两大经典痛点）**
   - **痛点 1（碰撞体边角法线跳变）**：光线打到镜面边缘时 `BoxCollider2D` 法线易歪斜。**解法**：对反射面实施“语义法线对齐”，命中有效镀膜面时自动锁定精确理论法线，击中镜背或薄边则干净吸光。
   - **痛点 2（折射玻璃块内部射线自相交）**：`Physics2D.Raycast` 极难处理“从碰撞体内部射向出口面”。**解法**：对凸多边形折射块/三角棱镜实现**纯解析几何进出面追踪**，自然支持**斯涅尔折射 + 玻璃内部多次全内反射（TIR）**，零物理引擎 Bug。
   - **图形学杀手锏（双引擎实时对照）**：内置**引擎 A（`Physics2D.Raycast`）**与**引擎 B（纯解析几何 2D 射线-线段求交器）**，算法实验室可实时切换并展示两者的位置误差 $\Delta p$、角度误差 $\Delta \theta$ 与微秒级耗时对比，直接成为课程报告的核心实验数据。
2. **从“单折线”升级为“有向光学树（BFS Ray Graph）”**
   - 支持 **平面镜、半透分光镜（1分2分支树）、滤色片、折射玻璃块/棱镜、激光开关、动态激光门、吸光障碍物、RGB 混色充能接收器**。
   - 使用广度优先队列（BFS）替代深递归，配合 **$\varepsilon$ 偏移防自相交 + 单路最大反射次数 + 总段数上限 + 能量衰减剪枝 + 闭环回路防过曝检测**，彻底杜绝死循环与栈溢出。
3. **实时“图形学原理透视模式”（按 `Tab` 一键开关）**
   - 实时绘制每处碰撞点的**表面法向量 $\vec{N}$、入射/反射角扇形弧线与精确度数（$\theta_i = \theta_r$）、折射法线、反射序号与能量百分比**，答辩时一键展示图形学数学原理。
4. **跨管线零报错的三层叠光 Shader + 程序化视听系统**
   - 自定义激光 Shader 采用跨管线兼容写法（**Built-in 2D 与 URP 2D 均零报错、绝不粉红**），配合 **外光晕 + 主光束 + 高光白芯** 三层 `LineRenderer` 加法混合，不开 Bloom 也有强烈霓虹高能感，开启 URP Bloom 后更加惊艳。
   - 内置**程序化矢量纹理生成器**与**程序化音频合成器**（旋转滴答声、充能上升和弦、激光门液压声、通关晶体音效），**0 外部美术/音频资产依赖**。
5. **数学反推生成 + 自动验证 12 关全部 100% 可解**
   - 杜绝人工“拍脑袋凑坐标”导致关卡无解的问题！12 关均通过**正向光路向量推导**确定参考解，再将镜面在合法轨道/限角范围内打乱作为初始态，并通过 **EditMode/PlayMode 自动化测试**逐关验证：**初始态不误通关 + 参考解 100% 通关**。
6. **Code-First + Editor 一键构建（完美适配 Codex 落地）**
   - 严禁手写易碎的 `.unity` / `.prefab` YAML 文件！全部场景、Prefab、Layer、Sorting Layer、材质与 Build Settings 由 `Assets/Editor/LuminaProjectSetup.cs` 一键自动生成，Codex 输出后在 Unity 中点一下菜单即可直接运行。

---

## 2. 总体系统架构与四人分工 1:1 映射

### 2.1 团队分工与程序集映射表

| 序号 | 姓名 | 学号 | 分工方向 | 专属代码目录 | 独立程序集（`.asmdef`） | 核心技术产出（可独立答辩展示） |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | **陈嘉一** | 12602091005 | 激光路径计算与反射算法 | `Assets/Scripts/01_OpticsCore/` | `Lumina.OpticsCore` | 向量反射/斯涅尔折射/全反射数学库、RGB 位掩码色彩模型、BFS 分光树射线追踪器、$\varepsilon$ 偏移与闭环/上限防护、纯解析几何 2D 求交对照引擎 |
| 2 | **袁张杰** | 126020910044 | 镜面交互与游戏逻辑 | `Assets/Scripts/02_GameplayLogic/` | `Lumina.GameplayLogic` | 屏幕-世界坐标转换、拖拽平移+可视化旋转手柄+滚轮/键盘双精度微调、轨道/区域/限角/防重叠约束、脏标记仿真调度器、Command 撤销重做、接收器防抖充能、光学开关与延迟防抖激光门、三星评价 |
| 3 | **翟子璇** | 126020910009 | 光束渲染与场景美术 | `Assets/Scripts/03_RenderingVFX/`<br>`Assets/Shaders/` | `Lumina.RenderingVFX` | 多分支链式合并 `LineRenderer` 对象池、三层叠光跨管线流光 Shader、发射/反射/灼烧/充能粒子系统池、`Tab` 图形学法线角度可视化层、程序化矢量美术库、10 层 Sorting Layers 渲染管线、程序化反馈音效 |
| 4 | **郝欣康** | 126020910110 | 关卡设计、界面与集成测试 | `Assets/Scripts/04_LevelsUI/`<br>`Assets/Resources/Levels/`<br>`Assets/Tests/` | `Lumina.LevelsUI`<br>`Lumina.Tests.EditMode`<br>`Lumina.Tests.PlayMode` | JSON 关卡 Schema 与加载器、数学验证的 12 关递进谜题、幽灵参考提示系统、主菜单/选关/HUD/通关结算/存档 UI、图形学算法实验室（双引擎对照台）、EditMode + PlayMode 全套自动化测试与回归报告 |

> **共享工程工具**：`Assets/Editor/`（`Lumina.Editor.asmdef`），包含一键场景/Prefab/层级构建器 `LuminaProjectSetup.cs` 与编辑器关卡可解性校验器 `LevelSolvabilityValidator.cs`。

### 2.2 架构依赖图（严格无环 DAG）

```mermaid
flowchart TB
    subgraph M1["模块1：陈嘉一 (Lumina.OpticsCore) — 零游戏逻辑依赖"]
        OM["OpticalMath & LaserColor<br/>(反射/折射/TIR/RGB混色)"]
        IS["IOpticalSurface & Models<br/>(光学表面接口与光路树结构)"]
        LC["LaserPathCalculator<br/>(Physics2D BFS 追踪引擎)"]
        AV["AnalyticalRayTracer2D<br/>(纯解析几何 2D 对照引擎)"]
    end

    subgraph M2["模块2：袁张杰 (Lumina.GameplayLogic)"]
        IC["OpticalInputController<br/>(拖拽/旋转手柄/吸附与精调)"]
        CS["OpticConstraints & AntiOverlap<br/>(轨道/区域/限角/防穿透)"]
        SM["LaserSimulationManager<br/>(脏标记调度 & 性能统计)"]
        GL["TargetReceiver / OpticalSwitch / LaserGate<br/>(充能/开关/门控/三星判定)"]
        UH["CommandHistory<br/>(Undo / Redo 命令栈)"]
    end

    subgraph M3["模块3：翟子璇 (Lumina.RenderingVFX)"]
        LR["LaserBeamRenderer + Pool<br/>(三层叠光链式 LineRenderer)"]
        SH["LaserBeam2D.shader<br/>(跨管线流光/边缘柔化/HDR)"]
        VX["OpticalVFXManager + Audio<br/>(反射/灼烧/充能粒子与音效)"]
        MO["CGMathOverlayRenderer<br/>(法向量/入射反射角可视化)"]
        PS["ProceduralSpriteFactory<br/>(程序化光学实验室矢量精灵)"]
    end

    subgraph M4["模块4：郝欣康 (Lumina.LevelsUI & Tests)"]
        LD["LevelData (JSON) & LevelLoader<br/>(12关加载与幽灵提示)"]
        UI["RuntimeUI / MainMenu / HUD / Save<br/>(全流程界面与 JSON 存档)"]
        LB["AlgorithmLabController<br/>(图形学实验室 & 双引擎误差对比)"]
        TS["EditMode & PlayMode Tests<br/>(数学/边界/机关/12关可解性回归)"]
    end

    IC --> CS --> SM
    IC --> UH
    SM -->|调用追踪| LC
    SM -.->|实验模式对照| AV
    LC --> OM
    AV --> OM
    LC -.->|读取表面属性| IS
    GL -.->|实现接口| IS
    SM -->|OnRayTraceUpdated| GL
    SM -->|OnRayTraceUpdated| LR
    SM -->|OnRayTraceUpdated| VX
    SM -->|OnRayTraceUpdated| MO
    LR --> SH
    LD -->|实例化关卡| SM
    GL -->|OnLevelCleared| UI
    LB --> SM
    TS --> LC
    TS --> AV
    TS --> LD
```

---

## 3. 四人模块深度技术设计

### 模块一：激光路径计算与反射算法（陈嘉一 — `Lumina.OpticsCore`）

#### 3.1 数学模型与光学物理核心（`OpticalMath.cs`、`LaserColor.cs`）
1. **显式二维向量反射**（禁止只写一行 `Vector2.Reflect` 敷衍，必须展示完整数学推导与边界校验）：
   $$\vec{R} = \vec{D} - 2(\vec{D}\cdot\vec{N})\vec{N}$$
   - 输入要求：$\|\vec{D}\| = 1,\ \|\vec{N}\| = 1$；先校验 $\vec{D}\cdot\vec{N} < 0$（确保射线射向表面正面），计算后重新归一化。
   - 同时精确计算入射角 $\theta_i = \arccos(\text{clamp}(-\vec{D}\cdot\vec{N}, -1, 1))$ 与反射角 $\theta_r = \arccos(\text{clamp}(\vec{R}\cdot\vec{N}, -1, 1))$，写入 `RaySegment` 供图形学视图显示与单元测试校验。
2. **单面镜语义法线校准（抗边角抖动）**：
   - 对于 `PlaneMirror`，比较 `Vector2.Dot(hit.normal, surface.ReflectiveNormal)`：
     - 若 $> 0.7$：命中有效反光镀膜面，使用精确的 `surface.ReflectiveNormal` 参与反射计算（消除 2D 碰撞盒边角误差）；
     - 否则：视为命中镜背/边框，作为 `Absorber` 吸收终止。
3. **斯涅尔折射与凸多边形内部全反射（`RefractiveBlock`）**：
   - 记 $\eta = n_1 / n_2$，$\cos\theta_i = -\vec{D}\cdot\vec{N}$，判别式 $k = 1 - \eta^2(1 - \cos^2\theta_i)$：
     - $k < 0$：**全内反射（TIR）**，光线留在玻璃介质内部按反射公式继续前行；
     - $k \ge 0$：折射出射方向 $\vec{T} = \eta\vec{D} + (\eta\cos\theta_i - \sqrt{k})\vec{N}$。
   - **关键最优解**：当激光击中折射玻璃块外表面并成功折射进入介质时，调用 `OpticalMath.TraceInsideConvexPolygon(...)`，利用玻璃块的世界空间 4 顶点（OBB）或 3 顶点（三角棱镜）解析求交，直接在介质内部完成“前进→命中内壁→若全反射则继续弹射、否则折射穿出玻璃”的全过程，生成全部内部 `RaySegment` 后再把出射射线交回主射线队列。彻底根除 Unity 物理引擎“射线起点在碰撞体内部”的顽疾！
4. **RGB 加法混色与滤光模型（`LaserColor` 位掩码）**：
   - `[Flags] public enum LaserColor { None = 0, Red = 1, Green = 2, Blue = 4, Yellow = 3, Cyan = 6, Magenta = 5, White = 7 }`
   - 滤色片支持两种模式：`FilterMask`（`incoming & filterColor`，如白光过红滤片得红光，绿光过红滤片被阻断）与 `TintReplace`（可选染色模式），默认采用符合物理直觉的 `FilterMask`。
   - 接收器混色：同帧被多束光命中时按位或叠加 `combined |= ray.Color`（红+绿=黄，红+蓝=品红，绿+蓝=青，红+绿+蓝=白）。

#### 3.2 光路树数据结构与防无限反射机制（`LaserPathCalculator.cs`）
- **数据结构**：
  - `RaySegment`：包含 `SegmentId`, `ParentSegmentId`, `ChainId`（用于模块三合并连续折线）, `BounceIndex`, `StartPoint`, `EndPoint`, `Direction`, `HitNormal`, `IncidentAngleDeg`, `ReflectedAngleDeg`, `Energy`, `Color`, `DidHit`, `HitSurfaceType`, `HitSurfaceId`, `IsInternalRefraction`, `IsTotalInternalReflection`。
  - `RayTraceResult`：包含 `List<RaySegment> Segments`、`Dictionary<int, SurfaceHitSummary> HitSummaries`、`RayTraceStats Stats`（总段数、最大反射深度、查询次数、耗时微秒数、是否触发上限截断、是否检测到闭环回路）。
- **BFS 光路队列与四重安全护栏**：
  1. **$\varepsilon$ 起点偏移防自相交**：反射沿法线偏移 `hitPoint + normal * 0.0025f`；穿透/滤色沿前进方向偏移 `hitPoint + dir * 0.0025f`。
  2. **单路最大反射次数**：`MaxBounces = 20`。
  3. **全图最大总段数**：`MaxTotalSegments = 64`（防止双分光镜互照呈 $2^n$ 指数爆炸）。
  4. **能量衰减阈值与闭环检测**：反射保留 `0.96f`，分光每路 `0.55f`，低于 `0.05f` 剪枝；利用 `(HitSurfaceId, QuantizedHitPoint, QuantizedDir)` 哈希集合检测闭合循环回路，若重复经过同一光学状态立即标记 `LoopDetected` 并温和终止，防止加法光束无限叠加导致画面过曝。

#### 3.3 纯解析几何 2D 对照引擎（`AnalyticalRayTracer2D.cs`）
- 提取当前场景所有光学组件与障碍物的世界空间 2D 线段集合（OBB 4 条边或平面镜反射面线段），用纯二维叉积参数方程求最近交点 $t_{\min} > \varepsilon$：
  $$t = \frac{(\vec{A} - \vec{O}) \times \vec{S}}{\vec{D} \times \vec{S}},\quad u = \frac{(\vec{A} - \vec{O}) \times \vec{D}}{\vec{D} \times \vec{S}},\quad (t > \varepsilon,\ 0 \le u \le 1)$$
- 输出与 `Physics2D.Raycast` 的逐段比对报告 `EngineComparisonReport`：`MaxPositionError`、`MeanPositionError`、`MaxAngleErrorDeg`、`PhysicsTimeUs`、`AnalyticalTimeUs`，可直接在算法实验室 UI 与测试日志中输出。

---

### 模块二：镜面交互与游戏逻辑（袁张杰 — `Lumina.GameplayLogic`）

#### 3.1 精准交互与防挫折手感（`OpticalInputController.cs` & `RotationHandleGizmo.cs`）
- **坐标映射**：使用正交相机 `ScreenToWorldPoint` 并强制 `z = 0`，避免相机深度偏移误差。
- **直观的双操作模式**：
  - **选中元件**：点击任意可交互元件，周围浮现科技感**旋转操作环（Rotation Ring）**与可拖拽圆点手柄，同时展示其轨道线/移动边界框/合法旋转扇区。
  - **平滑拖拽平移**：记录按下瞬间的 `dragOffset = opticPos - mouseWorldPos`，避免点击瞬间镜面跳变；移动时依次经过**约束钳制 → 防重叠物理检查（`Physics2D.OverlapBox` 剔除自身，若发生碰撞则分别尝试 X 轴/Y 轴单轴滑动，最后回退上一次合法位置）**，彻底禁止把镜面拖进墙体或其他镜面内部。
  - **三合一高精度旋转**：
    1. 拖拽外围旋转手柄直接指向目标方向；
    2. 选中后滚动鼠标滚轮（默认 `5°` 吸附，按住 `Shift` 变为 `0.5°` 精细微调）；
    3. 键盘 `Q/E` 或 `←/→` 旋转（同样支持 `Shift` 精细模式）。
- **撤销/重做命令栈（`CommandHistory.cs`）**：
  - 每次拖拽/旋转结束（或离散按键调整后）压入 `OpticTransformCommand`，记录 `(opticId, beforePos, beforeAngle, afterPos, afterAngle)`；支持 `Ctrl+Z` / `Ctrl+Y` 与 HUD 按钮，步数统计与命令历史严格同步。

#### 3.2 四维约束体系（`OpticConstraints.cs`）
- `MoveConstraintMode`：`Locked`（定点）、`Rail`（沿线段 `RailStart`–`RailEnd` 正交投影滑动）、`Area`（钳制在 `AreaMin`–`AreaMax` 矩形内）。
- `RotationConstraint`：`CanRotate` 开关 + `UseAngleLimit` + `[MinAngleDeg, MaxAngleDeg]`（规范化角度差比较，正确处理跨越 $\pm 180^\circ$ 的扇区边界！）。

#### 3.3 脏标记实时调度与引擎切换（`LaserSimulationManager.cs`）
- 管理关卡全部发射器、光学表面、接收器、开关与激光门；支持在运行时切换 `Physics2D` / `Analytical2D` 两种追踪后端（用于算法实验室对照）。
- **脏标记优化**：仅当有元件位移/旋转、门体在移动、开关状态改变或关卡重置时置 `isDirty = true`，在 `LateUpdate` 执行一次光路重算，并统计 `RecomputedFrames / TotalFrames` 供性能面板展示。

#### 3.4 接收器防抖充能、动态机关门与三星通关（`TargetReceiver.cs`、`OpticalSwitch.cs`、`LaserGate.cs`、`LevelRuleEvaluator.cs`）
- **`TargetReceiver`（目标接收器）**：
  - 接收本帧 `SurfaceHitSummary`，检查颜色匹配（`RequiredColor == LaserColor.None` 表示任意色，否则要求 `(hitColor & RequiredColor) == RequiredColor`）。
  - 命中时 `ChargeProgress` 以 `1 / ChargeDuration`（默认 `0.55s`）增长，未命中时以 `1.8x` 速率回落；充满时锁定视觉高光并广播状态变化。
- **`OpticalSwitch` & `LaserGate`（光学开关与动态激光门）**：
  - `OpticalSwitch` 命中且满足颜色要求即激活；配备 `0.15s` 失光防抖延迟（Hysteresis），防止微调角度时门体抖动；支持 `Hold`（持续照射保持开启）与 `Latch`（一旦触发永久保持开启）两种模式。
  - `LaserGate` 绑定一个或多个开关 ID（支持 `Any` 或 `All` 组合逻辑），在开启位置与关闭位置之间 `MoveTowards` 平滑滑动；**门体位移超过 `0.001f` 的每一帧自动调用 `simulationManager.MarkDirty()`**，实现“激光开启闸门 → 第二束光实时穿过门洞”的连贯物理效果。
- **`LevelRuleEvaluator`（通关与星级判定）**：
  - 所有必需接收器均满足 `IsCharged == true` 时触发 `OnLevelCleared(LevelClearStats)`：
    - 3 星：`Moves <= ParMoves` 且未使用提示；
    - 2 星：`Moves <= ParMoves * 1.5f`；
    - 1 星：完成通关。

---

### 模块三：光束渲染与场景美术（翟子璇 — `Lumina.RenderingVFX`）

#### 3.1 链式合并 + 三层叠光 `LineRenderer` 对象池（`LaserBeamRenderer.cs`、`BeamSegmentPool.cs`）
- **链式合并策略**：将连续无分叉、同颜色的 `RaySegment` 序列合并为一条多顶点 `LineRenderer`（`numCornerVertices = 4`, `numCapVertices = 4`），使每次镜面反射拐点光滑无缺口；遇分光镜分支、滤色片变色或玻璃块内部折射时平滑切分新链。
- **三层叠光视觉结构（每条链 3 层叠加，零 GC 对象池复用）**：
  1. **Outer Glow（外光晕）**：宽度 `0.36f`，低 Alpha 柔和扩散，渲染在 `LaserGlow` 层；
  2. **Main Beam（主光束）**：宽度 `0.12f`，高饱和 HDR 颜色 + 流光 Shader，渲染在 `LaserCore` 层；
  3. **Hot Core（高光白芯）**：宽度 `0.045f`，高亮度近白色，赋予激光高能核心质感。
- **能量驱动视觉反馈**：线宽与透明度随 `segment.Energy` 柔和缩放（最低不低于 `0.55x` 保证清晰可见）。

#### 3.2 跨管线自定义流光激光 Shader（`Assets/Shaders/LaserBeam2D.shader`）
- 采用标准 `CGPROGRAM` 透明加法混合（`Blend SrcAlpha One`、`ZWrite Off`、`Cull Off`），**在 Built-in 2D、URP 2D (Unity 2022.3 LTS / Unity 6) 下均可直接编译通过，彻底规避跨管线粉红 Shader 风险**。
- 片元着色器特性：
  - 基于 `uv.y` 的高斯/幂次径向衰减（中心极亮，边缘柔和消失）；
  - 基于 `uv.x - _Time.y * _FlowSpeed` 的行波能量脉冲；
  - 支持 `LineRenderer` 顶点色与 `_HDRMultiplier` 驱动后处理 Bloom。

#### 3.3 全链路粒子特效与程序化反馈音效（`OpticalVFXManager.cs`、`ProceduralAudioManager.cs`）
- **对象池化粒子特效**：
  - **镜面反射火花**：在每个反射点沿反射角/法线喷射细微光点 + 高亮十字星芒；
  - **障碍物吸收灼烧**：命中墙体/镜背时生成反溅火星与灼烧光晕；
  - **接收器充能环与完成爆发**：世界空间径向进度环随 `ChargeProgress` 填充，充满瞬间爆发脉冲光环；
  - **发射器充能光晕**：炮口呼吸脉动效果。
- **程序化音频合成器（零外部音频文件）**：使用 `AudioClip.Create` 在启动时合成清脆的旋转吸附滴答声、激光开关激活音、充能完成和谐和弦、通关胜利音效，支持在设置中一键静音或调节音量。

#### 3.4 图形学原理可视化图层（`CGMathOverlayRenderer.cs` — `Tab` 键切换）
- 为每处碰撞点实时渲染：
  1. **法向量 $\vec{N}$**：醒目亮绿色带箭头线段；
  2. **入射角 $\theta_i$ 与反射角 $\theta_r$ 扇形圆弧**：分别以青色/金色弧线画出角度区间，并标注文字（如 `θi=45.0° / θr=45.0°`，全内反射标注 `TIR!`）；
  3. **每段射线中点方向箭头、反射编号 `#0, #1...` 与能量值**；
  4. **坐标参考网格与世界坐标原点轴**，呈现原汁原味的“计算几何工作台”质感。

#### 3.5 暗夜光学实验室美术规范与 Sorting Layers
- **程序化高清精灵工厂（`ProceduralSpriteFactory.cs`）**：用 `Texture2D` 代码抗锯齿绘制圆形柔光斑、十字星芒、精细坐标网格、带反光镀膜边与暗背板的平面镜、斜纹半透分光镜、晶格滤色片、高透明斜切折射玻璃块、靶心接收器、光学开关、机械纹理激光门与旋转操作环。
- **10 层 Sorting Layers 严格顺序（自底向上）**：
  `Background` → `Constraints` → `Obstacles` → `Optics` → `LaserGlow` → `LaserCore` → `VFX` → `MathOverlay` → `InteractionGizmos` → `WorldUI`。

---

### 模块四：关卡设计、界面与集成测试（郝欣康 — `Lumina.LevelsUI` & `Lumina.Tests`）

#### 4.1 关卡数据结构、幽灵提示与数学反推可解保障（`LevelDataModels.cs`、`LevelLoader.cs`）
- 关卡存储在 `Assets/Resources/Levels/Level_01.json` ~ `Level_12.json`，统一坐标系范围为 `x ∈ [-8, 8], y ∈ [-4.5, 4.5]`（16:9 正交相机 `orthographicSize = 5.2f` 完美居中适配）。
- 每个可交互元件同时记录：
  - `initialPos / initialAngleDeg`（开局打乱态，严格位于约束范围内且不误通关）；
  - `solutionPos / solutionAngleDeg`（数学验证通过的精确参考解）。
- **幽灵提示系统**：玩家点击 HUD“提示”按钮后，系统找出当前距离参考解偏差最大的 1 个元件，在其 `solutionPos / solutionAngleDeg` 处绘制半透明呼吸虚线幽灵轮廓，既降低卡关挫败感，又提升完整游戏质感。

#### 4.2 12 关难度递进与数学可解设计矩阵

> 多解版保留 L01–03，L04–12 已改为共 25 条可收集路线。下表保留原始设计，当前布局、路线区分方法和逐条验证结果见[基础模式多解版实测](Reports/CampaignRoutes.md)。

| 关卡 | 章节 | 关卡名 | 引入机制 | 元件与机关配置 | 最少反射/折射 | 数学布局要点（保证精确命中） |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **L01** | 入门篇 | 光之初折 | 定点单次平面镜旋转 | 1 红发射器、1 定点镜、1 隔墙、1 红接收器 | 1 次反射 | 水平入射至 `(0,0)`，镜面法线指向 `135°`（反射向上 90°）直达 `(0,3)` |
| **L02** | 入门篇 | 轨道折返 | 轨道平移 + 两次反射 | 1 红发射器、1 水平轨道镜、1 定点镜、2 错位墙、1 接收器 | 2 次反射 | Z 字形两次 90° 反射绕过上下错位障碍墙 |
| **L03** | 入门篇 | 限角迷廊 | 区域移动 + 角度区间限制 | 1 青发射器、2 限角镜 + 1 固定镜、迷宫墙、1 接收器 | 3 次反射 | 利用固定镜辅助，在 `[15°, 75°]` 限角下完成 3 折通道穿行 |
| **L04** | 光学篇 | 光谱之门 | 滤色片改变/过滤光色 | 1 白发射器、2 平面镜、1 红色滤色片、1 红接收器 | 2 反射 + 1 滤色 | 白光先经滤色片变为纯红光，再折射避开障碍击中红色目标 |
| **L05** | 光学篇 | 一分为二 | 半透分光镜（分支树） | 1 青发射器、1 分光镜、2 平面镜、2 青接收器 | 1 分光 + 2 反射 | 分光镜 45° 将水平光一分为二（直行+向上），分别经镜面导引至双目标 |
| **L06** | 光学篇 | 折射幽径 | 折射玻璃块（斯涅尔定律） | 1 蓝发射器、1 倾斜折射玻璃块、2 平面镜、错位窄缝墙、1 接收器 | 2 折射 + 2 反射 | 激光斜射入 `n=1.5` 玻璃块产生横向位移绕过中缝遮挡（开 `Tab` 可清晰观测折射角） |
| **L07** | 机关篇 | 光控闸门 | 光学开关 + 动态激光门 | 1 红发射器、1 分光镜、2 平面镜、1 开关、1 激光门、1 接收器 | 1 分光 + 3 反射 | 分光一路常照开关拉开中央激光门，另一路穿透敞开的门洞命中接收器 |
| **L08** | 机关篇 | 色彩炼金 | RGB 双光束加法混色 | 1 红发射器 + 1 绿发射器、3 平面镜、1 黄色接收器 | 3 次反射 | 红光与绿光从两侧经反射汇聚至同一目标，触发 `Red | Green = Yellow` 充能 |
| **L09** | 机关篇 | 双锁连环 | 双开关 + 双激光门联动 | 1 白发射器、1 分光镜、3 平面镜、2 开关、2 激光门、2 接收器 | 1 分光 + 5 反射 | 两支光路互相为对方开启前进闸门，需同步对齐角度 |
| **L10** | 大师篇 | 镜廊回响 | 高频连续多次反射 | 1 绿发射器、4 可调镜 + 2 固定镜、锯齿狭道、1 接收器 | 6 次反射 | 长链路连续 6 次反射，检验角度精调与微弱能量衰减表现 |
| **L11** | 大师篇 | 三原色阵 | 分光 + 滤色 + 双混色目标 | 1 白发射器、2 分光镜、R/G/B 滤色片、4 平面镜、2 混色目标（青+品红） | 2 分光 + 5 反射 | 将一束白光拆为三原色，分别合成 `Cyan (G+B)` 与 `Magenta (R+B)` |
| **L12** | 大师篇 | 终极光矩 | 全机制毕业综合挑战 | 2 发射器、2 分光镜、1 折射块、4 平面镜、1 滤色片、1 开关+门、3 接收器 | 8+ 次反射/折射 | 集分光、折射、滤色、混色、光控门于一体的终极光学解谜 |

#### 4.3 界面体系、图形学算法实验室与存档
- **纯代码自构建 UI（`RuntimeUIBuilder.cs`）**：无需在 Unity 手动拼几十个 Canvas 节点，代码构建统一暗夜赛博光学风格的 uGUI 界面（自动创建 `CanvasScaler` 1920×1080 响应式适配 + `EventSystem`）。
- **五大核心界面**：
  1. `MainMenuUI`：开始/继续、12 关选关、**图形学算法实验室（Algorithm Lab）**、设置弹窗（音量、默认吸附开关、性能遥测开关）、退出；
  2. `LevelSelectUI`：4 章节 × 3 关卡片、星级展示、最佳步数、一键解锁全部（方便答辩演示任意跳关！）；
  3. `GameplayHUD`：关卡标题、教学提示、实时反射/分段数、步数、撤销/重做/重置/提示/`Tab` 图形学视图开关/暂停；
  4. `VictoryPanelUI`：1~3 星评价、耗时/步数/反射数统计、下一关/重玩/选关；
  5. `AlgorithmLabController`（独立沙盒场景）：内置 4 个一键预设实验场景——**“单次反射角度验证”“双平行镜 20 次截断实验”“双分光镜树上限防护实验”“折射与全内反射临界角实验”**，屏幕侧栏实时显示 **Physics2D vs 解析几何 2D** 的交点最大误差、角度误差与执行耗时！

#### 4.4 完整自动化测试套件（`Assets/Tests/`）
1. **EditMode 测试（`OpticsMathAndTraceTests.cs`）**：
   - 30° / 45° / 60° / 75° 入射角向量反射精度校验（误差 `< 1e-4`）；
   - 斯涅尔折射与临界角以上全内反射（TIR）精确校验；
   - RGB 滤色与三原色混色真值表校验；
   - 纯解析几何射线-线段求交精度校验；
   - 12 关 JSON 反序列化完整性与约束合法性校验（初始态和参考解均不越界）。
2. **PlayMode 系统集成测试（`LaserIntegrationPlayModeTests.cs`）**：
   - 单次反射准确命中目标；
   - 平行镜面 20 次反射安全截断、无自相交、无无限循环；
   - 双分光镜互照 64 段上限安全终止；
   - 障碍物动态插入遮挡失光 & 开关驱动激光门开启后贯通充能；
   - 关卡重置与 Undo/Redo 状态完全清理无残留；
   - **Physics2D vs 解析几何 2D 误差一致性验证**（最大交点偏差 `< 0.02f`）；
   - **12 关全自动可解性回归测试**：逐关加载 JSON → 断言初始态未通关 → 施加参考解 → 等待门开启并运行光路 → 断言所有接收器全部命中并通关！

---

## 4. 工程目录与一键引导规范

```text
Assets/
├── Editor/
│   ├── Lumina.Editor.asmdef
│   ├── LuminaProjectSetup.cs            # 菜单一键注册 Layer/SortingLayer、生成 Prefab/材质/3个场景与 BuildSettings
│   └── LevelSolvabilityValidator.cs     # 菜单一键校验 12 关可解性并输出报告
├── Prefabs/                             # 由 LuminaProjectSetup 自动生成（不手写 YAML）
├── Resources/
│   └── Levels/
│       └── Level_01.json ~ Level_12.json
├── Scenes/                              # 由 LuminaProjectSetup 自动生成
│   ├── MainMenu.unity
│   ├── Gameplay.unity
│   └── AlgorithmLab.unity
├── Shaders/
│   └── LaserBeam2D.shader               # 跨管线兼容流光激光 Shader
├── Scripts/
│   ├── 01_OpticsCore/                   # 【陈嘉一】Lumina.OpticsCore.asmdef
│   │   ├── LaserColor.cs
│   │   ├── OpticalMath.cs
│   │   ├── RayTraceModels.cs
│   │   ├── IOpticalSurface.cs
│   │   ├── LaserPathCalculator.cs
│   │   └── AnalyticalRayTracer2D.cs
│   ├── 02_GameplayLogic/                # 【袁张杰】Lumina.GameplayLogic.asmdef
│   │   ├── OpticalSurfaceBehaviour.cs
│   │   ├── LaserEmitter.cs
│   │   ├── OpticConstraints.cs
│   │   ├── InteractableOptic.cs
│   │   ├── RotationHandleGizmo.cs
│   │   ├── OpticalInputController.cs
│   │   ├── CommandHistory.cs
│   │   ├── TargetReceiver.cs
│   │   ├── OpticalSwitch.cs
│   │   ├── LaserGate.cs
│   │   ├── LevelRuleEvaluator.cs
│   │   └── LaserSimulationManager.cs
│   ├── 03_RenderingVFX/                 # 【翟子璇】Lumina.RenderingVFX.asmdef
│   │   ├── ProceduralSpriteFactory.cs
│   │   ├── BeamSegmentPool.cs
│   │   ├── LaserBeamRenderer.cs
│   │   ├── OpticalVFXManager.cs
│   │   ├── CGMathOverlayRenderer.cs
│   │   ├── ProceduralAudioManager.cs
│   │   └── SceneVisualStyler.cs
│   └── 04_LevelsUI/                     # 【郝欣康】Lumina.LevelsUI.asmdef
│       ├── LevelDataModels.cs
│       ├── LevelLoader.cs
│       ├── SaveSystem.cs
│       ├── GameFlowManager.cs
│       ├── RuntimeUIBuilder.cs
│       ├── MainMenuUI.cs
│       ├── LevelSelectUI.cs
│       ├── GameplayHUD.cs
│       ├── VictoryPanelUI.cs
│       └── AlgorithmLabController.cs
└── Tests/                               # 【郝欣康】集成与回归测试
    ├── EditMode/
    │   ├── Lumina.Tests.EditMode.asmdef
    │   └── OpticsMathAndTraceTests.cs
    └── PlayMode/
        ├── Lumina.Tests.PlayMode.asmdef
        └── LaserIntegrationPlayModeTests.cs
```

---

## 5. 跨模块稳定接口契约

```csharp
namespace Lumina.OpticsCore
{
    public interface IOpticalSurface
    {
        int SurfaceId { get; }
        OpticalSurfaceType SurfaceType { get; }
        LaserColor SurfaceColor { get; }
        float Reflectivity { get; }           // 反射能量保留比例，默认 0.96f
        float RefractiveIndex { get; }        // 折射率，玻璃默认 1.5f
        bool IsDoubleSided { get; }           // 平面镜 false，分光镜 true
        Vector2 ReflectiveNormal { get; }     // 世界空间有效反光法线（单位向量）
        bool BlocksLaserOnHit { get; }        // 命中后是否阻挡光线
        Vector2[] GetWorldConvexPolygon();    // 供折射体与解析几何引擎获取世界顶点
    }

    public interface ILaserPathCalculator
    {
        RayTraceResult TraceAll(IReadOnlyList<EmitterSpec> emitters, RayTraceSettings settings);
    }
}

namespace Lumina.GameplayLogic
{
    public interface ILaserSimulationEvents
    {
        event Action<RayTraceResult> OnRayTraceUpdated;
        event Action<int> OnMoveCountChanged;
        event Action<LevelClearStats> OnLevelCleared;
        event Action<InteractableOptic> OnSelectionChanged;
    }
}
```

---

## 6. 课程答辩 3 分钟高光演示剧本

1. **0:00–0:30（整体观感与交互）**：打开 `MainMenu` → 进入第 1 关，演示鼠标拖拽镜面、外围旋转手柄与滚轮吸附旋转、三层流光光束与充能环通关音效。
2. **0:30–1:15（计算机图形学核心原理可视化）**：按下 **`Tab` 键开启图形学原理视图**，旋转镜面展示绿色法向量 $\vec{N}$ 与实时入射/反射角扇形标注 $\theta_i = \theta_r$；跳至第 6 关展示玻璃块内折射路径与全内反射（`TIR!`）。
3. **1:15–2:00（多分支光路与机关联动）**：在选关界面开启演示模式，直接演示第 7 关（分光镜一路点亮开关拉开激光门、另一路穿透命中目标）与第 8 关（红+绿=黄 RGB 混色充能）。
4. **2:00–2:30（算法实验室双引擎误差验证）**：打开 `AlgorithmLab`，一键加载“平行镜 20 次截断”与“双分光镜 64 段保护”，实时对比 **`Physics2D.Raycast` vs 纯解析几何 2D 引擎**的位置误差、角度误差与耗时。
5. **2:30–3:00（工程化测试收尾）**：打开 Unity Test Runner，一键执行 EditMode & PlayMode 自动化测试（含 12 关全自动可解性回归），全绿通过，完美收尾！
