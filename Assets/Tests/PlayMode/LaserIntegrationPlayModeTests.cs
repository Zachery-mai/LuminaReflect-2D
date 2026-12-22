// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>在真实 Collider2D、关卡组件和固定步长仿真上验证光学、交互和全关通关条件。</summary>
    public sealed class LaserIntegrationPlayModeTests
    {
        private GameObject root;
        private LaserSimulationManager sim;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Optical integration fixture");
            sim = root.AddComponent<LaserSimulationManager>();
            sim.Backend = TraceBackend.Physics2D;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        private GameObject Part(string name, Vector2 p)
        {
            var part = new GameObject(name);
            part.transform.SetParent(root.transform,false);
            part.transform.position = p;
            return part;
        }

        private OpticalSurfaceBehaviour Box(int id, OpticalSurfaceType type, Vector2 center, Vector2 size, float angle = 0f)
        {
            var obj = Part(type.ToString(),center);
            obj.transform.rotation = Quaternion.Euler(0,0,angle);
            obj.AddComponent<BoxCollider2D>().size = size;
            var surface = obj.AddComponent<OpticalSurfaceBehaviour>();
            surface.Configure(id,type);
            return surface;
        }

        private LaserEmitter Source(Vector2 p, Vector2 direction, LaserColor color)
        {
            var e = Part("Source",p).AddComponent<LaserEmitter>();
            e.LocalDirection = direction.normalized;
            e.Color = color;
            return e;
        }

        private void Advance(int frames, float step = .04f)
        {
            for (int i = 0; i < frames; i++) sim.Tick(step);
        }

        private static void Near(Vector2 expected, Vector2 actual, float tolerance, string context) =>
            Assert.Less(Vector2.Distance(expected,actual),tolerance,context);

        [Test]
        public void TestSingleBouncePhysicsRaycastAccuracy()
        {
            // 45° 镀膜穿过原点。盒中心向镀膜反侧移动半个厚度，避免把盒中心误当交点。
            Vector2 normal = new Vector2(-1,1).normalized;
            Box(10,OpticalSurfaceType.PlaneMirror,-normal * .05f,new Vector2(2,.1f),45);
            Box(80,OpticalSurfaceType.Receiver,new Vector2(0,3),new Vector2(.4f,.4f));
            Source(new Vector2(-3,0),Vector2.right,LaserColor.Red);
            sim.Tick(0f);

            var trace = sim.LastResult;
            Assert.AreEqual(2,trace.Segments.Count);
            var incident = trace.Segments[0];
            var reflected = trace.Segments[1];
            Assert.AreEqual(10,incident.HitSurfaceId);
            Near(Vector2.zero,incident.EndPoint,.0001f,"首个命中在镀膜原点");
            Near(normal,incident.HitNormal,.0001f,"语义法线");
            Assert.That(incident.IncidentAngleDeg,Is.EqualTo(45f).Within(.001f));
            Assert.That(incident.ReflectedAngleDeg,Is.EqualTo(45f).Within(.001f));
            Assert.AreEqual(incident.SegmentId,reflected.ParentSegmentId);
            Near(Vector2.up,reflected.Direction,.0001f,"水平入射后竖直向上");
            Near(new Vector2(0,2.8f),reflected.EndPoint,.0001f,"接收器迎光面");
            Assert.AreEqual(80,reflected.HitSurfaceId);
            Assert.AreEqual(LaserColor.Red,trace.HitSummaries[80].CombinedColor);
        }

        private void FacingPlates(OpticalSurfaceType kind)
        {
            // 镀膜边在 y=±1，横向分量让相邻往返击中不同位置，以便观察预算而非闭环判重。
            Box(10,kind,new Vector2(0,1.05f),new Vector2(34,.1f),180);
            Box(11,kind,new Vector2(0,-1.05f),new Vector2(34,.1f));
            Source(new Vector2(-6,0),new Vector2(.16f,1),LaserColor.Green);
        }

        [Test]
        public void TestParallelMirrorsMaxBounceTruncation()
        {
            FacingPlates(OpticalSurfaceType.PlaneMirror);
            sim.Settings.MaxBounces = 20;
            sim.Settings.MaxTotalSegments = 96;
            sim.Settings.MinEnergyThreshold = 0;
            sim.Tick(0);
            var trace = sim.LastResult;
            Assert.IsTrue(trace.Stats.BounceLimitReached);
            Assert.IsFalse(trace.Stats.SegmentLimitReached || trace.Stats.LoopDetected);
            Assert.AreEqual(0,trace.Stats.EnergyPrunedCount);
            Assert.AreEqual(20,trace.Stats.ReflectionCount);
            Assert.AreEqual(20,trace.Stats.MaxBounceDepth);
            Assert.AreEqual(21,trace.Segments.Count,"入射段加上 20 段反射光");
            for (int i = 0; i < trace.Segments.Count; i++)
            {
                var s = trace.Segments[i];
                Assert.AreEqual(i,s.BounceIndex);
                Assert.AreEqual(i % 2 == 0 ? 10 : 11,s.HitSurfaceId);
                Assert.Greater(Vector2.Distance(s.StartPoint,s.EndPoint),.99f,"相邻射线不得自击");
            }
        }

        [Test]
        public void TestDoubleBeamSplitterSegmentCap()
        {
            FacingPlates(OpticalSurfaceType.BeamSplitter);
            Box(20,OpticalSurfaceType.Absorber,new Vector2(0,2),new Vector2(34,.1f));
            Box(21,OpticalSurfaceType.Absorber,new Vector2(0,-2),new Vector2(34,.1f));
            sim.Settings.MaxBounces = 100;
            sim.Settings.MinEnergyThreshold = 0;
            foreach (int budget in new[] { 64,65 })
            {
                sim.Settings.MaxTotalSegments = budget;
                sim.Tick(0);
                var trace = sim.LastResult;
                Assert.AreEqual(budget,trace.Segments.Count);
                Assert.AreEqual(budget,trace.Stats.TotalSegments);
                Assert.IsTrue(trace.Stats.SegmentLimitReached);
                Assert.IsFalse(trace.Stats.LoopDetected || trace.Stats.BounceLimitReached);
                Assert.AreEqual(0,trace.Stats.EnergyPrunedCount);
                Assert.IsTrue(new[] { 10,11,20,21 }.All(id => trace.HitSummaries.ContainsKey(id)));
                var firstFork = trace.Segments.Where(s => s.ParentSegmentId == 0).ToArray();
                Assert.AreEqual(2,firstFork.Length);
                CollectionAssert.AreEquivalent(new[] { 11,20 },firstFork.Select(s => s.HitSurfaceId).ToArray());
                Assert.AreNotEqual(firstFork[0].ChainId,firstFork[1].ChainId);
            }
        }

        [Test]
        public void TestObstacleOcclusionAndDynamicLaserGate()
        {
            Source(new Vector2(-4,0),Vector2.right,LaserColor.Blue);
            var target = Box(80,OpticalSurfaceType.Receiver,new Vector2(4,0),Vector2.one * .4f)
                .gameObject.AddComponent<TargetReceiver>();
            target.RequiredColor = LaserColor.Blue;
            sim.Tick(.25f);
            Assert.IsTrue(target.IsLit);
            Assert.That(target.ChargeProgress,Is.InRange(.4f,.5f));

            var wall = Box(30,OpticalSurfaceType.Absorber,new Vector2(-1,0),new Vector2(.2f,1));
            sim.Tick(.25f);
            Assert.AreEqual(30,sim.LastResult.Segments[0].HitSurfaceId);
            Assert.IsFalse(sim.LastResult.HitSummaries.ContainsKey(80));
            Assert.IsFalse(target.IsLit);
            Assert.AreEqual(0f,target.ChargeProgress);

            var sw = Box(60,OpticalSurfaceType.OpticalSwitch,new Vector2(1,3),Vector2.one * .3f)
                .gameObject.AddComponent<OpticalSwitch>();
            sw.RequiredColor = LaserColor.Red;
            var gate = Box(70,OpticalSurfaceType.Absorber,Vector2.zero,new Vector2(.2f,1))
                .gameObject.AddComponent<LaserGate>();
            gate.ConfigureTravel(Vector2.zero,Vector2.up * 1.5f);
            gate.SwitchIds = new[] { sw.SwitchId };
            gate.Speed = 1f;
            wall.SetCollisionEnabled(false);
            sim.Tick(.1f);
            Assert.AreEqual(70,sim.LastResult.Segments[0].HitSurfaceId);
            Assert.IsFalse(sw.IsActive || gate.RequestedOpen || target.IsLit);

            var control = Source(new Vector2(-4,3),Vector2.right,LaserColor.Red);
            sim.Tick(.1f);
            Assert.IsTrue(sw.IsActive);
            Assert.AreEqual(LaserColor.Red,sim.LastResult.HitSummaries[60].CombinedColor);
            bool sawPartialCharge = false;
            int movingFrames = 0;
            for (int i = 0; i < 25; i++)
            {
                Vector2 before = gate.transform.position;
                int recomputes = sim.RecomputedFrames;
                sim.Tick(.1f);
                if (before != (Vector2)gate.transform.position)
                {
                    movingFrames++;
                    Assert.AreEqual(recomputes + 1,sim.RecomputedFrames,"每帧门体位移都应重算");
                }
                sawPartialCharge |= target.IsLit && !target.IsCharged;
            }
            Assert.Greater(movingFrames,1);
            Assert.IsTrue(sawPartialCharge && target.IsCharged);
            Assert.AreEqual(LaserColor.Blue,sim.LastResult.HitSummaries[80].CombinedColor);
            Near(gate.OpenPosition,gate.transform.position,.0001f,"门已完全打开");

            control.IsOn = false;
            sim.Tick(.1f);
            Assert.IsTrue(sw.IsActive,"失光防抖期");
            Advance(27,.1f);
            Near(gate.ClosedPosition,gate.transform.position,.0001f,"失光后关门");
            Assert.IsFalse(sw.IsActive || target.IsLit || target.IsCharged);
        }

        [Test]
        public void TestUndoRedoAndLevelResetCleanliness()
        {
            var loader = root.AddComponent<LevelLoader>();
            loader.LoadLevel(3);
            var input = root.GetComponent<OpticalInputController>();
            var optic = sim.Optics.Single(o => o.Constraints.MoveMode == MoveConstraintMode.Area);
            var initial = optic.Pose;
            input.BeginGesture(initial.Position);
            input.DragTo(optic.SolutionPose.Position);
            input.EndGesture(true);
            var moved = optic.Pose;
            Near(optic.SolutionPose.Position,moved.Position,.001f,"拖动");
            input.RotateSelection(4);
            Assert.IsTrue(optic.SolutionPose.Near(optic.Pose));
            Assert.AreEqual(2,sim.History.MoveCount);
            Assert.IsTrue(sim.History.Undo() && moved.Near(optic.Pose));
            Assert.IsTrue(sim.History.Undo() && initial.Near(optic.Pose));
            Assert.IsTrue(sim.History.Redo() && moved.Near(optic.Pose));
            Assert.IsTrue(sim.History.Redo() && optic.SolutionPose.Near(optic.Pose));
            loader.ResetLevel();
            Assert.IsTrue(initial.Near(optic.Pose));
            Assert.IsFalse(sim.History.CanUndo || sim.History.CanRedo);

            loader.LoadLevel(7);
            foreach (var mirror in sim.Optics)
            {
                if (Vector2.Distance(mirror.Pose.Position, mirror.SolutionPose.Position) > .001f)
                {
                    input.BeginGesture(mirror.Pose.Position);
                    input.DragTo(mirror.SolutionPose.Position);
                    input.EndGesture(true);
                }
                sim.Select(mirror);
                int steps = Mathf.RoundToInt(Mathf.DeltaAngle(mirror.Pose.AngleDeg,mirror.SolutionPose.AngleDeg) / 5);
                if (steps != 0) input.RotateSelection(steps);
            }
            Advance(70);
            var gate = root.GetComponentInChildren<LaserGate>();
            var sw = root.GetComponentInChildren<OpticalSwitch>();
            var target = sim.Receivers.Single();
            Assert.IsTrue(gate.RequestedOpen && sw.IsActive && target.IsCharged && sim.Rules.IsCleared);
            Near(gate.OpenPosition,gate.transform.position,.001f,"正式关卡已开门");
            input.RotateSelection(1);
            Assert.IsTrue(sim.History.Undo());
            Assert.IsTrue(sim.History.CanUndo && sim.History.CanRedo);
            loader.ResetLevel();
            Assert.AreEqual(0,sim.History.MoveCount);
            Assert.IsFalse(sim.History.CanUndo || sim.History.CanRedo);
            Assert.IsNull(sim.Selected);
            Assert.IsNull(sim.LastResult);
            Assert.IsTrue(sim.Optics.All(o => o.InitialPose.Near(o.Pose)));
            Assert.IsFalse(sw.IsActive || gate.RequestedOpen || target.IsLit || sim.Rules.IsCleared);
            Assert.AreEqual(0f,target.ChargeProgress);
            Near(gate.ClosedPosition,gate.transform.position,.001f,"正式关卡已复位");
            Advance(45);
            Assert.IsFalse(sim.Rules.IsCleared || target.IsCharged);
        }

        [Test]
        public void TestPhysicsVsAnalyticalEngineConsistency()
        {
            var loader = root.AddComponent<LevelLoader>();
            loader.LoadLevel(10);
            sim.ApplySolutionForValidation();
            sim.Tick(0);
            var physics = sim.LastResult;
            sim.Backend = TraceBackend.Analytical2D;
            sim.Tick(0);
            var analytical = sim.LastResult;
            var report = AnalyticalRayTracer2D.CompareResults(physics,analytical);
            Assert.AreEqual(6,physics.Stats.ReflectionCount);
            Assert.AreEqual(6,analytical.Stats.ReflectionCount);
            Assert.AreEqual(7,report.ComparedHitCount,"六面镜和一个接收器");
            Assert.IsTrue(report.TopologyMatches);
            float maximum = 0f;
            for (int i = 0; i < physics.Segments.Count; i++)
            {
                var a = physics.Segments[i];
                var b = analytical.Segments[i];
                Assert.AreEqual(a.HitSurfaceId,b.HitSurfaceId);
                maximum = Mathf.Max(maximum,Vector2.Distance(a.EndPoint,b.EndPoint));
            }
            Assert.Less(maximum,.02f);
            Assert.That(report.MaxPositionError,Is.EqualTo(maximum).Within(.000001f));
            Assert.Less(report.MaxAngleErrorDeg,.05f);
        }

        /// <summary>双锁关两条支路可任意先后点亮。单锁不放行，第二把锁生效后两扇门一起开启。</summary>
        [TestCase(true), TestCase(false)]
        public void CampaignRoutesBothLockOrders(bool topFirst)
        {
            var loader = root.AddComponent<LevelLoader>();
            loader.LoadLevel(9);
            void SetBranch(bool top)
            {
                foreach (var o in sim.Optics.Where(o=>top ? o.OpticId==10 || o.OpticId==11 : o.OpticId==12 || o.OpticId==13))
                    CampaignUIScreenTests.DragPose(o,o.SolutionPose);
                Advance(60);
            }
            SetBranch(topFirst);
            Assert.AreEqual(topFirst,sim.IsSwitchActive(60));
            Assert.AreEqual(!topFirst,sim.IsSwitchActive(61));
            Assert.IsTrue(sim.Gates.All(g=>!g.RequestedOpen));
            Assert.IsFalse(sim.Rules.IsCleared);
            SetBranch(!topFirst);
            Assert.IsTrue(sim.Gates.All(g=>g.RequestedOpen));
            foreach (var o in sim.Optics.Where(o=>!o.Pose.Near(o.SolutionPose)))
                CampaignUIScreenTests.DragPose(o,o.SolutionPose);
            Advance(60);
            Assert.IsTrue(sim.Rules.IsCleared);
        }

        [Test]
        public void TestAll12LevelsSolvabilityRegression()
        {
            var loader = root.AddComponent<LevelLoader>();
            int victories = 0;
            int expected = 0;
            var previousMode = Physics2D.simulationMode;
            sim.OnLevelCleared += CountVictory;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.Script;
                Assert.AreEqual(12,LevelCatalog.Count);
                foreach (var backend in new[] { TraceBackend.Physics2D,TraceBackend.Analytical2D })
                {
                    sim.Backend = backend;
                    for (int id = 1; id <= 12; id++)
                    {
                        loader.LoadLevel(id);
                        var data = loader.Current;
                        var coated = new HashSet<int>();
                        int count = data.routes?.Length ?? 0;
                        expected += Math.Max(1,count);
                        for (int index = 0; index < Math.Max(1,count); index++)
                        {
                            var route = count == 0 ? null : data.routes[index];
                            string label = $"L{id:00} {backend} {route?.name}";
                            int before = victories;
                            AdvanceCampaign(label);
                            Assert.IsFalse(sim.Rules.IsCleared,label + " 初始态");
                            Assert.AreEqual(before,victories,label + " 初始态发出通关事件");
                            Assert.IsTrue(sim.Receivers.Any(r => !r.IsCharged),label);
                            if (route != null) loader.SelectHintRoute(index);
                            Assert.IsNotNull(loader.ShowHint(),label + " 应显示参考姿态");
                            loader.ResetLevel();
                            if (route == null) sim.ApplySolutionForValidation();
                            else
                            {
                                foreach (var o in sim.Optics)
                                {
                                    var goal = route.Pose(o.OpticId,o.SolutionPose);
                                    if (!o.Pose.Near(goal)) CampaignUIScreenTests.DragPose(o,goal);
                                }
                            }
                            AdvanceCampaign(label);
                            Assert.IsTrue(sim.Rules.IsCleared,label + " 参考解");
                            Assert.AreEqual(before + 1,victories,label + " 通关事件次数");
                            Assert.IsFalse(sim.AnyHazardTriggered || sim.LastResult.Stats.WasTruncated,label);
                            if (route != null)
                            {
                                Assert.AreEqual(index,RouteResult.Measure(data,sim.LastResult).Index,label);
                                Assert.AreEqual(3,sim.Rules.LastClear.Value.Stars,label);
                            }
                            ValidateTargets(data,sim.LastResult,label);
                            ValidateCoatings(data,sim.LastResult,label,coated);
                            var report = sim.CompareEngines();
                            Assert.IsTrue(report.TopologyMatches,label);
                            Assert.Less(report.MaxPositionError,.02f,label);
                            Assert.Less(report.MaxAngleErrorDeg,.05f,label);
                            TestContext.WriteLine($"{label}：反射 {sim.LastResult.Stats.ReflectionCount}，段 {sim.LastResult.Segments.Count}，目标 {sim.Receivers.Count}，最大交点误差 {report.MaxPositionError:G4}，最大角度误差 {report.MaxAngleErrorDeg:G4}°");
                            loader.ResetLevel();
                            Assert.IsFalse(sim.Rules.LastClear.HasValue,label + " 历史结算快照");
                            Assert.IsFalse(sim.Rules.IsCleared || sim.Rules.UsedHint,label);
                            Assert.IsTrue(sim.Receivers.All(r => r.ChargeProgress == 0),label);
                            Assert.AreEqual(before + 1,victories,label + " 重置不应重复结算");
                        }
                        foreach (var mirror in data.optics.Where(o=>o.type=="PlaneMirror" || o.type=="BeamSplitter"))
                            Assert.IsTrue(coated.Contains(mirror.id),$"L{id:00} {backend} 所有路线均未验证镜 {mirror.id} 的设计入射面");
                    }
                }
                Assert.AreEqual(expected,victories);
            }
            finally
            {
                sim.OnLevelCleared -= CountVictory;
                Physics2D.simulationMode = previousMode;
            }

            void AdvanceCampaign(string label)
            {
                const float step = .04f;
                for (int i = 0; i < 120; i++)
                {
                    Assert.IsTrue(Physics2D.Simulate(step),label + " 2D 物理步进失败");
                    sim.Tick(step);
                }
            }

            void CountVictory(LevelClearStats stats)
            {
                Assert.AreEqual(stats,sim.Rules.LastClear.Value,"事件触发时应已有对应的结算快照");
                victories++;
            }
        }

        private void ValidateTargets(LevelData level, RayTraceResult trace, string label)
        {
            Assert.AreEqual(level.receivers.Length,sim.Receivers.Count,label);
            foreach (var spec in level.receivers)
            {
                var receiver = sim.Receivers.Single(r => r.Surface.SurfaceId == spec.id);
                var required = (LaserColor)Enum.Parse(typeof(LaserColor),spec.requiredColor);
                Assert.IsTrue(receiver.IsLit && receiver.IsCharged,label + " 接收器 " + spec.id);
                Assert.AreEqual(required,receiver.RequiredColor,label);
                Assert.IsTrue(trace.HitSummaries.TryGetValue(spec.id,out var hit),label + " 缺少命中 " + spec.id);
                var colors = trace.Segments.Where(s => s.DidHit && s.HitSurfaceId == spec.id).Select(s => s.Color).ToArray();
                Assert.AreEqual(colors.Length,hit.HitCount,label);
                Assert.AreEqual(colors.Aggregate(LaserColor.None,(a,b) => a | b),hit.CombinedColor,label);
                Assert.IsTrue(hit.CombinedColor.MatchesRequirement(required),label + $" 目标 {spec.id} 实际 {hit.CombinedColor}，要求 {required}");
                if ((level.id == 8 || level.id == 11 || level.id == 12) &&
                    (required == LaserColor.Yellow || required == LaserColor.Magenta || required == LaserColor.Cyan))
                    Assert.GreaterOrEqual(colors.Distinct().Count(),2,label + " 混色靶应收到多个不同颜色的分支");
            }
        }

        private void ValidateCoatings(LevelData level, RayTraceResult trace, string label, HashSet<int> coated)
        {
            foreach (var mirror in level.optics.Where(o => o.type == "PlaneMirror" || o.type == "BeamSplitter"))
            {
                var surface = sim.Surfaces.First(s => s.SurfaceId == mirror.id);
                // 同一面可调镜在不同路线有不同镀膜方向。分别验算当次所有反射，跨路线累计覆盖设计姿态。
                foreach (var incident in trace.Segments.Where(s=>s.DidHit && s.HitSurfaceId==mirror.id && s.HitSurfaceType==surface.SurfaceType))
                {
                    var expected = OpticalMath.Reflect(incident.Direction,incident.HitNormal);
                    Assert.IsTrue(trace.Segments.Any(s=>s.ParentSegmentId==incident.SegmentId &&
                        s.BounceIndex>incident.BounceIndex && Vector2.Dot(s.Direction,expected)>.99999f),
                        label + " 实际反射支方向错误 " + mirror.id);
                }
                var hit = trace.Segments.FirstOrDefault(s => s.DidHit && s.HitSurfaceId == mirror.id &&
                    s.HitSurfaceType == surface.SurfaceType && Vector2.Dot(s.Direction,mirror.referenceIn) > .99999f);
                if (!hit.DidHit || Mathf.Abs(Mathf.DeltaAngle(surface.transform.eulerAngles.z,mirror.solutionAngleDeg))>.01f) continue;
                coated.Add(mirror.id);
                Assert.Less(Vector2.Dot(hit.Direction,surface.ReflectiveNormal),0,label + " 击中镜背");
                Near((mirror.referenceOut-mirror.referenceIn).normalized,surface.ReflectiveNormal,.00002f,label + " 镀膜方向");
                Assert.IsTrue(trace.Segments.Any(s => s.ParentSegmentId == hit.SegmentId &&
                    Vector2.Dot(s.Direction,mirror.referenceOut) > .99999f),label + " 缺少设计反射支 " + mirror.id);
                if (level.id == 1) Assert.Less(hit.EndPoint.magnitude,.0001f,label + " 镀膜应位于原点");
            }
        }
    }
}
