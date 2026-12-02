// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>游戏内可视化星穹关卡编辑器：自由拖放所有光学元件、实时试玩验证与自定义 JSON 导出/导入。</summary>
    [DisallowMultipleComponent]
    public sealed class LevelEditorController : MonoBehaviour
    {
        private LevelLoader loader;
        private LaserSimulationManager simulation;
        private RectTransform toolbar;
        private Text statusText;
        private Button modeButton;
        private int nextSpawnId = 500;
        private int nextPortalLink = 10;
        private bool playTestMode;

        /// <summary>当前是否处于试玩结算态；编辑态下光路连通不会弹出遮挡弹窗。</summary>
        public bool IsPlayTestMode => playTestMode;

        public static LevelData CreateBlankStarter() => new LevelData {
            id = 900, parMoves = 3, chapter = "星穹工坊", title = "自定义光学台",
            tutorial = "从左侧自由添加并摆放元件，完成后点击「试玩验证」测试光路或导出关卡。",
            emitters = new[] {
                new EmitterData { id = 1, position = new Vector2(-6.2f, 0f), direction = Vector2.right, color = "White", energy = 1f }
            },
            optics = new[] {
                new OpticData {
                    id = 10, type = "PlaneMirror", color = "White", interactive = true,
                    size = new Vector2(1.3f, .14f), initialPos = new Vector2(0f, 0f), solutionPos = new Vector2(0f, 0f),
                    initialAngleDeg = 15f, solutionAngleDeg = 45f,
                    constraints = FullBenchConstraints()
                }
            },
            obstacles = Array.Empty<ObstacleData>(), switches = Array.Empty<SwitchData>(),
            gates = Array.Empty<GateData>(), hazards = Array.Empty<HazardData>(),
            receivers = new[] {
                new ReceiverData { id = 80, position = new Vector2(0f, 2.8f), size = new Vector2(.62f, .62f), requiredColor = "None", blocksLaser = true }
            }
        };

        private static MovementData FullBenchConstraints(bool canRotate = true) => new MovementData {
            moveMode = "Area", areaMin = new Vector2(-7.2f, -3.5f), areaMax = new Vector2(7.2f, 3.5f),
            canRotate = canRotate
        };

        public void Attach(RectTransform hudFrame, LevelLoader levelLoader)
        {
            loader = levelLoader;
            simulation = levelLoader.Simulation;
            playTestMode = false;
            EnsureBenchEditable();
            if (toolbar) Remove(toolbar.gameObject);

            toolbar = GlassPanel(hudFrame, "Editor Palette", 36, 240, 252, 728, new Color32(10, 17, 34, 240), new Color(Gold.r, Gold.g, Gold.b, 0.45f));
            Box(toolbar, "Accent", 0, 14, 4, 40, Gold, false);
            Label(toolbar, "✦ 光学元件库", 18, 12, 216, 32, 20, Gold, TextAnchor.MiddleLeft, true);
            Box(toolbar, "HeadRule", 14, 48, 224, 1, new Color(Gold.r, Gold.g, Gold.b, 0.25f), false);

            float y = 58f;
            void HalfRow(string c1, UnityEngine.Events.UnityAction a1, string c2, UnityEngine.Events.UnityAction a2)
            {
                var b1 = ActionButton(toolbar, "Ed_" + c1, 14, y, 108, 36, a1, false, c1);
                b1.GetComponentInChildren<Text>().fontSize = 15;
                var b2 = ActionButton(toolbar, "Ed_" + c2, 130, y, 108, 36, a2, false, c2);
                b2.GetComponentInChildren<Text>().fontSize = 15;
                y += 42f;
            }
            void FullRow(string caption, UnityEngine.Events.UnityAction act, bool primary = false)
            {
                var btn = ActionButton(toolbar, "Ed_" + caption, 14, y, 224, 36, act, primary, caption);
                btn.GetComponentInChildren<Text>().fontSize = 16;
                y += 42f;
            }

            HalfRow("+ 平面镜", () => SpawnOptic("PlaneMirror", "White", new Vector2(1.3f, .14f), 15f),
                    "+ 凹面镜", () => SpawnOptic("CurvedMirror", "White", new Vector2(2.1f, .16f), 90f));
            HalfRow("+ 分光镜", () => SpawnOptic("BeamSplitter", "White", new Vector2(1.3f, .12f), 45f),
                    "+ 色散棱镜", SpawnDispersivePrism);
            HalfRow("+ 红滤片", () => SpawnOptic("ColorFilter", "Red", new Vector2(1.25f, .12f), 0f),
                    "+ 蓝滤片", () => SpawnOptic("ColorFilter", "Blue", new Vector2(1.25f, .12f), 0f));
            HalfRow("+ 虫洞对", SpawnPortalPair,
                    "+ 黑洞引力", SpawnGravityWell);
            HalfRow("+ 放大晶体", () => SpawnOptic("EnergyAmplifier", "White", new Vector2(.72f, .72f), 0f, false),
                    "+ 危险核", SpawnHazard);
            HalfRow("+ 黑曜墙", SpawnObstacle,
                    "+ 目标星靶", SpawnReceiver);

            Box(toolbar, "MidRule", 14, y + 2f, 224, 1, new Color(Line.r, Line.g, Line.b, 0.55f), false);
            y += 10f;
            HalfRow("发射器换色", CycleEmitterColor,
                    "发射器+15°", RotateEmitter);
            FullRow("✕ 删除选中元件", DeleteSelected);

            Box(toolbar, "ActRule", 14, y + 2f, 224, 1, new Color(Gold.r, Gold.g, Gold.b, 0.28f), false);
            y += 12f;
            modeButton = ActionButton(toolbar, "Ed_Mode", 14, y, 224, 42, TogglePlayTest, false, "▶ 试玩验证");
            var modeLabel = modeButton.GetComponentInChildren<Text>();
            modeLabel.fontSize = 18;
            modeLabel.color = Gold;
            modeLabel.fontStyle = FontStyle.Bold;
            y += 48f;
            HalfRow("导出 JSON", ExportJson, "载入 JSON", ImportJson);
            statusText = Label(toolbar, "选中元件拖动或滚轮调角，自由创作。", 16, y + 4f, 220, 74, 15, Muted, TextAnchor.UpperLeft);
            statusText.lineSpacing = 1.2f;
        }

        private void EnsureBenchEditable()
        {
            if (!simulation) return;
            foreach (var s in simulation.Surfaces)
            {
                if (!s || s.GetComponent<InteractableOptic>() != null) continue;
                bool canRot = s.SurfaceType == OpticalSurfaceType.Absorber || s.SurfaceType == OpticalSurfaceType.PlaneMirror ||
                              s.SurfaceType == OpticalSurfaceType.BeamSplitter || s.SurfaceType == OpticalSurfaceType.Portal ||
                              s.SurfaceType == OpticalSurfaceType.ColorFilter || s.SurfaceType == OpticalSurfaceType.RefractiveBlock;
                LuminaPhysicsLayers.Assign(s.gameObject, s.SurfaceType, true);
                var optic = s.gameObject.AddComponent<InteractableOptic>();
                Vector2 p = s.transform.position;
                float a = s.transform.eulerAngles.z;
                optic.Configure(s.SurfaceId, new OpticPose(p, a), new OpticPose(p, a), FullBenchConstraints(canRot).ToConstraints());
            }
        }

        public void NotifyBeamConnected()
        {
            SetStatus("✓ 光路已连通，点击「试玩验证」测试结算。");
        }

        public void ReturnToEditMode()
        {
            playTestMode = false;
            simulation.Rules.ResetState();
            if (modeButton)
            {
                ReplaceCaption(modeButton, "▶ 试玩验证");
                modeButton.GetComponentInChildren<Text>().color = Gold;
            }
            SetStatus("已返回编辑模式，继续调整光学台。");
        }

        public void Detach()
        {
            if (toolbar) Remove(toolbar.gameObject);
            toolbar = null;
        }

        private Transform LevelRoot()
        {
            if (simulation.Parts.Count > 0) return simulation.Parts[0].transform.parent;
            return loader.transform;
        }

        private Vector2 FreePosition()
        {
            for (int k = 0; k < 20; k++)
            {
                float a = k * 47f * Mathf.Deg2Rad;
                Vector2 p = k == 0 ? Vector2.zero : new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.9f + k * 0.22f);
                p = new Vector2(Mathf.Clamp(p.x, -5.5f, 5.5f), Mathf.Clamp(p.y, -2.8f, 2.8f));
                if (!Physics2D.OverlapCircle(p, 0.45f)) return p;
            }
            return new Vector2(1.5f, -1.2f);
        }

        private void SpawnOptic(string type, string color, Vector2 size, float angle, bool canRotate = true)
        {
            var pos = FreePosition();
            var spec = new OpticData {
                id = nextSpawnId++, type = type, color = color, interactive = true,
                size = size, initialPos = pos, solutionPos = pos,
                initialAngleDeg = angle, solutionAngleDeg = angle,
                constraints = FullBenchConstraints(canRotate)
            };
            var optic = LevelLoader.BuildOptic(LevelRoot(), spec, pos);
            Physics2D.SyncTransforms();
            simulation.Select(optic);
            simulation.MarkDirty();
            SetStatus("已添加 " + type);
        }

        private void SpawnDispersivePrism()
        {
            var pos = FreePosition();
            var spec = new OpticData {
                id = nextSpawnId++, type = "RefractiveBlock", color = "White", interactive = true,
                polygon = new[] { new Vector2(-1.4f, -.8f), new Vector2(1.4f, -.8f), new Vector2(0f, 1.62f) },
                initialPos = pos, solutionPos = pos, refractiveIndex = 1.54f,
                isDispersive = true, dispersionStrength = .09f,
                constraints = FullBenchConstraints(true)
            };
            var optic = LevelLoader.BuildOptic(LevelRoot(), spec, pos);
            Physics2D.SyncTransforms();
            simulation.Select(optic);
            simulation.MarkDirty();
            SetStatus("已添加色散三棱镜");
        }

        private void SpawnPortalPair()
        {
            int link = nextPortalLink++;
            Vector2 p1 = FreePosition();
            Vector2 p2 = new Vector2(Mathf.Clamp(-p1.x + 2.2f, -5.5f, 5.5f), Mathf.Clamp(-p1.y, -2.5f, 2.5f));
            var s1 = new OpticData {
                id = nextSpawnId++, type = "Portal", color = "White", interactive = true, linkId = link,
                size = new Vector2(1.3f, .18f), initialPos = p1, solutionPos = p1,
                initialAngleDeg = 180f, solutionAngleDeg = 180f, constraints = FullBenchConstraints(true)
            };
            var s2 = new OpticData {
                id = nextSpawnId++, type = "Portal", color = "White", interactive = true, linkId = link,
                size = new Vector2(1.3f, .18f), initialPos = p2, solutionPos = p2,
                initialAngleDeg = 0f, solutionAngleDeg = 0f, constraints = FullBenchConstraints(true)
            };
            LevelLoader.BuildOptic(LevelRoot(), s1, p1);
            var o2 = LevelLoader.BuildOptic(LevelRoot(), s2, p2);
            Physics2D.SyncTransforms();
            simulation.Select(o2);
            simulation.MarkDirty();
            SetStatus("已添加虫洞对 #" + link);
        }

        private void SpawnGravityWell()
        {
            var pos = FreePosition();
            var spec = new OpticData {
                id = nextSpawnId++, type = "GravityWell", color = "White", interactive = true,
                size = new Vector2(4.3f, 4.3f), initialPos = pos, solutionPos = pos,
                gravityStrength = 0.60f, eventHorizonRadius = .42f, influenceRadius = 2.15f,
                constraints = FullBenchConstraints(false)
            };
            var optic = LevelLoader.BuildOptic(LevelRoot(), spec, pos);
            Physics2D.SyncTransforms();
            simulation.Select(optic);
            simulation.MarkDirty();
            SetStatus("已添加黑洞引力透镜");
        }

        private void SpawnHazard()
        {
            var pos = FreePosition();
            var s = LevelLoader.Surface(LevelRoot(), nextSpawnId++, OpticalSurfaceType.Hazard, pos, 0f, new Vector2(.58f, .58f), null, true);
            s.gameObject.AddComponent<HazardNode>();
            var optic = s.gameObject.AddComponent<InteractableOptic>();
            optic.Configure(s.SurfaceId, new OpticPose(pos, 0f), new OpticPose(pos, 0f), FullBenchConstraints(false).ToConstraints());
            Physics2D.SyncTransforms();
            simulation.Select(optic);
            simulation.MarkDirty();
            SetStatus("已添加可移动危险核");
        }

        private void SpawnObstacle()
        {
            var pos = FreePosition();
            var s = LevelLoader.Surface(LevelRoot(), nextSpawnId++, OpticalSurfaceType.Absorber, pos, 0f, new Vector2(.36f, 2.2f), null, true);
            var optic = s.gameObject.AddComponent<InteractableOptic>();
            optic.Configure(s.SurfaceId, new OpticPose(pos, 0f), new OpticPose(pos, 0f), FullBenchConstraints(true).ToConstraints());
            Physics2D.SyncTransforms();
            simulation.Select(optic);
            simulation.MarkDirty();
            SetStatus("已添加可调黑曜墙");
        }

        private void SpawnReceiver()
        {
            var pos = FreePosition();
            var s = LevelLoader.Surface(LevelRoot(), nextSpawnId++, OpticalSurfaceType.Receiver, pos, 0f, new Vector2(.62f, .62f), null, true);
            var r = s.gameObject.AddComponent<TargetReceiver>();
            r.RequiredColor = LaserColor.None;
            var optic = s.gameObject.AddComponent<InteractableOptic>();
            optic.Configure(s.SurfaceId, new OpticPose(pos, 0f), new OpticPose(pos, 0f), FullBenchConstraints(false).ToConstraints());
            Physics2D.SyncTransforms();
            simulation.Select(optic);
            simulation.MarkDirty();
            SetStatus("已添加可拖动星靶");
        }

        private void CycleEmitterColor()
        {
            if (simulation.Emitters.Count == 0) return;
            LaserColor[] order = { LaserColor.White, LaserColor.Red, LaserColor.Green, LaserColor.Blue, LaserColor.Cyan, LaserColor.Yellow, LaserColor.Magenta };
            var em = simulation.Emitters[0];
            int idx = Array.IndexOf(order, em.Color);
            em.Color = order[(idx + 1) % order.Length];
            simulation.MarkDirty();
            SetStatus("发射器颜色 → " + em.Color.ToChineseName());
        }

        private void RotateEmitter()
        {
            if (simulation.Emitters.Count == 0) return;
            var em = simulation.Emitters[0];
            float a = Mathf.Atan2(em.LocalDirection.y, em.LocalDirection.x) * Mathf.Rad2Deg + 15f;
            em.LocalDirection = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            simulation.MarkDirty();
            SetStatus("发射器角度 → " + Mathf.RoundToInt(Mathf.Repeat(a + 180f, 360f) - 180f) + "°");
        }

        private void DeleteSelected()
        {
            var sel = simulation.Selected;
            if (!sel) { SetStatus("请先选中要删除的元件"); return; }
            simulation.Select(null);
            sel.gameObject.SetActive(false);
            Destroy(sel.gameObject);
            simulation.MarkDirty();
            SetStatus("已删除选中元件");
        }

        private void TogglePlayTest()
        {
            playTestMode = !playTestMode;
            simulation.Rules.ResetState();
            foreach (var r in simulation.Receivers) r.ResetState();
            ReplaceCaption(modeButton, playTestMode ? "✎ 返回编辑" : "▶ 试玩验证");
            modeButton.GetComponentInChildren<Text>().color = playTestMode ? Emerald : Gold;
            SetStatus(playTestMode ? "试玩验证中：点亮星靶即可触发结算。" : "已返回编辑模式，自由增删调整元件。");
        }

        private static string CustomPath() => Path.Combine(Application.persistentDataPath, "CustomLevels", "custom_level.json");

        private void ExportJson()
        {
            var data = SnapshotCurrentLevel();
            string path = CustomPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(data, true));
            GameFlowManager.Instance.CustomEditorLevel = data;
            SetStatus("已导出至 CustomLevels/custom_level.json");
        }

        private void ImportJson()
        {
            string path = CustomPath();
            if (!File.Exists(path)) { SetStatus("未找到已导出的自定义关卡"); return; }
            var data = JsonUtility.FromJson<LevelData>(File.ReadAllText(path));
            if (data == null) { SetStatus("JSON 解析失败"); return; }
            GameFlowManager.Instance.CustomEditorLevel = data;
            loader.LoadLevelData(data);
            SetStatus("已载入自定义关卡！");
        }

        private LevelData SnapshotCurrentLevel()
        {
            var emitters = new List<EmitterData>();
            int eid = 1;
            foreach (var e in simulation.Emitters)
                emitters.Add(new EmitterData {
                    id = eid++, position = e.transform.position, direction = e.LocalDirection,
                    color = e.Color.ToString(), energy = e.InitialEnergy
                });

            var optics = new List<OpticData>();
            var walls = new List<ObstacleData>();
            var hazards = new List<HazardData>();
            var receivers = new List<ReceiverData>();
            int idx = 10;
            foreach (var s in simulation.Surfaces)
            {
                if (!s || !s.isActiveAndEnabled) continue;
                Vector2 sz = s.Shape is BoxCollider2D box ? box.size : new Vector2(1.2f, 1.2f);
                Vector2[] poly = s.Shape is PolygonCollider2D p && p.pathCount > 0 ? p.GetPath(0) : null;
                Vector2 pos = s.transform.position;
                float ang = s.transform.eulerAngles.z;
                if (s.SurfaceType == OpticalSurfaceType.Receiver && s.TryGetComponent<TargetReceiver>(out var r))
                {
                    receivers.Add(new ReceiverData {
                        id = idx++, position = pos, size = sz, angleDeg = ang,
                        requiredColor = r.RequiredColor.ToString(), exactColor = r.ExactColor,
                        minRequiredEnergy = r.MinRequiredEnergy, blocksLaser = s.BlocksLaserOnHit
                    });
                }
                else if (s.SurfaceType == OpticalSurfaceType.Hazard)
                {
                    hazards.Add(new HazardData { id = idx++, position = pos, size = sz, angleDeg = ang, blocksLaser = s.BlocksLaserOnHit });
                }
                else if (s.SurfaceType == OpticalSurfaceType.Absorber)
                {
                    walls.Add(new ObstacleData { id = idx++, position = pos, size = sz, angleDeg = ang });
                }
                else if (s.SurfaceType != OpticalSurfaceType.OpticalSwitch)
                {
                    optics.Add(new OpticData {
                        id = idx++, type = s.SurfaceType.ToString(), color = s.SurfaceColor.ToString(),
                        interactive = s.GetComponent<InteractableOptic>() != null,
                        size = sz, polygon = poly, initialPos = pos, solutionPos = pos,
                        initialAngleDeg = ang, solutionAngleDeg = ang,
                        refractiveIndex = s.RefractiveIndex, isDispersive = s.IsDispersive,
                        dispersionStrength = s.DispersionStrength, linkId = s.LinkId,
                        gravityStrength = s.GravityStrength, eventHorizonRadius = s.EventHorizonRadius,
                        influenceRadius = s.InfluenceRadius, curvatureRadius = s.CurvatureRadius,
                        isConcave = s.IsConcave, amplificationFactor = s.AmplificationFactor,
                        constraints = FullBenchConstraints(true)
                    });
                }
            }
            return new LevelData {
                id = 900, parMoves = Mathf.Max(1, optics.Count), chapter = "星穹编辑器", title = "自定义光学台",
                tutorial = "自定义导出的星穹关卡", emitters = emitters.ToArray(), optics = optics.ToArray(),
                obstacles = walls.ToArray(), switches = Array.Empty<SwitchData>(), gates = Array.Empty<GateData>(),
                hazards = hazards.ToArray(), receivers = receivers.ToArray()
            };
        }

        private void SetStatus(string msg) { if (statusText) statusText.text = msg; }
    }
}
