// Module 2: 镜面交互与游戏逻辑 (袁张杰) — 使用真实 2D 场景组件的系统回归
using System.Collections;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    public sealed class GameplayIntegrationTests
    {
        private GameObject root;
        private LaserSimulationManager sim;

        [SetUp]
        public void Setup()
        {
            root = new GameObject("Gameplay test");
            sim = root.AddComponent<LaserSimulationManager>();
        }
        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        private GameObject Part(string name,Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform,false);
            go.transform.position = position;
            return go;
        }
        private GameObject Box(string name,Vector2 p,Vector2 size)
        {
            var go = Part(name,p);
            go.AddComponent<BoxCollider2D>().size = size;
            return go;
        }
        private LaserEmitter Emitter(Vector2 position,LaserColor color) 
        {
            var e = Part("Emitter",position).AddComponent<LaserEmitter>();
            e.Color = color;
            return e;
        }
        private InteractableOptic Optic()
        {
            var go = Box("Mirror",Vector2.zero,new Vector2(.8f,.2f));
            var o = go.AddComponent<InteractableOptic>();
            o.Configure(5,new OpticPose(Vector2.zero,0),new OpticPose(Vector2.one,45),
                new OpticConstraints { MoveMode = MoveConstraintMode.Area });
            return o;
        }

        [Test]
        public void DragKeepsAnchorSlidesAndCannotTunnelAcrossThinWall()
        {
            var optic = Optic();
            Box("Thin wall",new Vector2(2,0),new Vector2(.01f,12));
            var input = root.AddComponent<OpticalInputController>();
            input.BeginGesture(new Vector2(.2f,0));
            Assert.AreSame(optic,sim.Selected);
            input.DragTo(new Vector2(.7f,.5f));
            Assert.That(Vector2.Distance(optic.Pose.Position,new Vector2(.5f,.5f)),Is.LessThan(.001f));
            input.DragTo(new Vector2(7,1.5f));
            Assert.Less(optic.Pose.Position.x,1.6f);
            input.DragTo(new Vector2(7,2));
            Assert.Greater(optic.Pose.Position.y,.5f);
            input.EndGesture(true);
            Assert.AreEqual(1,sim.History.MoveCount);
            var after = optic.Pose;
            Assert.IsTrue(sim.History.Undo());
            Assert.IsTrue(optic.InitialPose.Near(optic.Pose));
            Assert.IsTrue(sim.History.Redo());
            Assert.IsTrue(after.Near(optic.Pose));
            sim.History.Undo();
            input.RotateSelection(1,true);
            Assert.That(optic.Pose.AngleDeg,Is.EqualTo(.5f).Within(.001f));
            Assert.IsFalse(sim.History.CanRedo);
        }

        [Test]
        public void RotationGestureAndResetDoNotLeaveCommandsOrSelection()
        {
            var optic = Optic();
            var input = root.AddComponent<OpticalInputController>();
            sim.Select(optic);
            var gizmo = input.GetComponent<RotationHandleGizmo>();
            input.BeginGesture(gizmo.HandlePosition(optic));
            input.DragTo(Vector2.up * gizmo.Radius(optic));
            input.EndGesture(true);
            Assert.AreEqual(1,sim.History.MoveCount);
            Assert.That(optic.Pose.AngleDeg,Is.EqualTo(90).Within(.01f));
            sim.ApplySolutionForValidation();
            Assert.IsTrue(optic.SolutionPose.Near(optic.Pose));
            sim.ResetAllOpticsToInitial();
            Assert.IsTrue(optic.InitialPose.Near(optic.Pose));
            Assert.IsNull(sim.Selected);
            Assert.IsFalse(sim.History.CanRedo || sim.History.CanUndo);
        }

        [Test]
        public void RotationRespectsSweptObstaclesAndWrappedLimits()
        {
            var optic = Optic();
            ((BoxCollider2D)optic.Shape).size = new Vector2(3,.08f);
            // 0°、90° 终点都不碰障碍，但中间 45° 会撞到它。
            var wall = Box("Corner",new Vector2(.9f,.9f),Vector2.one*.08f);
            optic.TryRotateTo(90f);
            Assert.That(optic.Pose.AngleDeg,Is.InRange(1f,45f));
            Assert.GreaterOrEqual(optic.Shape.Distance(wall.GetComponent<Collider2D>()).distance,-.00001f);
            wall.SetActive(false);
            optic.Configure(5,new OpticPose(Vector2.zero,170),new OpticPose(Vector2.zero,-170),
                new OpticConstraints { UseAngleLimit = true, MinAngleDeg = 170, MaxAngleDeg = -170 });
            Assert.IsTrue(optic.TryRotateTo(-175));
            Assert.That(Mathf.DeltaAngle(optic.Pose.AngleDeg,-175),Is.EqualTo(0).Within(.001f));
        }

        [Test]
        public void ScreenPickingIntersectsWorldPlaneWithTiltedCamera()
        {
            var input = root.AddComponent<OpticalInputController>();
            var cam = Part("Camera",Vector2.zero).AddComponent<Camera>();
            cam.transform.position = new Vector3(1,2,-8);
            cam.transform.LookAt(Vector3.zero);
            input.WorldCamera = cam;
            foreach (bool orthographic in new[] {true,false})
            {
                cam.orthographic = orthographic;
                Vector3 p = new Vector3(1,-.7f,0);
                Assert.IsTrue(input.TryScreenToWorld(cam.WorldToScreenPoint(p),out Vector2 result));
                Assert.That(Vector2.Distance(result,p),Is.LessThan(.001f));
            }
        }

        [Test]
        public void PolygonNormalIncludesNonuniformScaleAndColliderOffset()
        {
            var go = Part("Prism",new Vector2(1,2));
            go.transform.localScale = new Vector3(-2,3,1);
            go.transform.rotation = Quaternion.Euler(0,0,27);
            var c = go.AddComponent<PolygonCollider2D>();
            c.points = new[] {Vector2.zero,Vector2.right,Vector2.up};
            c.offset = new Vector2(.3f,.2f);
            var s = go.AddComponent<OpticalSurfaceBehaviour>();
            s.LocalReflectiveNormal = Vector2.one.normalized;
            var points = s.GetWorldConvexPolygon();
            Assert.Less(Vector2.Distance(points[0],go.transform.TransformPoint(c.offset)),.0001f);
            Assert.That(Vector2.Dot(points[2] - points[1],s.ReflectiveNormal),Is.EqualTo(0).Within(.0001));
            s.ReflectiveEdgeIndex = 1;
            Assert.That(Vector2.Dot(points[2] - points[1],s.ReflectiveNormal),Is.EqualTo(0).Within(.0001));
            Assert.Less(Vector2.Dot(points[0] - points[1],s.ReflectiveNormal),0f);
            s.SetCollisionEnabled(false);
            Assert.IsEmpty(s.GetWorldConvexPolygon());
        }

        [TestCase(TraceBackend.Physics2D),TestCase(TraceBackend.Analytical2D)]
        public void CacheStillTicksRgbChargeDropAndOneShotVictory(TraceBackend backend)
        {
            sim.Backend = backend;
            var green = Emitter(Vector2.left * 3,LaserColor.Green);
            Emitter(Vector2.left * 2,LaserColor.Red);
            var receiver = Box("Target",Vector2.right,Vector2.one).AddComponent<TargetReceiver>();
            receiver.RequiredColor = LaserColor.Yellow;
            int victories = 0;
            sim.OnLevelCleared += stats => { victories++; Assert.AreEqual(3,stats.Stars); };
            sim.Tick(.2f); sim.Tick(.1f);
            Assert.AreEqual(1,sim.RecomputedFrames);
            Assert.Greater(receiver.ChargeProgress,.5f);
            green.IsOn = false;
            sim.Tick(.1f);
            Assert.Less(receiver.ChargeProgress,.3f);
            Assert.AreEqual(0,victories);
            green.IsOn = true;
            sim.Tick(.55f); sim.Tick(.55f);
            Assert.AreEqual(1,victories);
            Assert.IsTrue(receiver.IsCharged);
            Assert.Greater(sim.CacheHitRate,0f);
            sim.ResetAllOpticsToInitial();
            Assert.IsFalse(receiver.IsCharged || sim.Rules.IsCleared);
        }

        [Test]
        public void GateTracksAnyAllDebounceAndEveryMovingFrame()
        {
            var beam = Emitter(new Vector2(-4,2),LaserColor.Red);
            Emitter(new Vector2(-4,0),LaserColor.Blue);
            var sw = Box("Switch",new Vector2(0,2),Vector2.one * .2f).AddComponent<OpticalSwitch>();
            var gate = Box("Gate",Vector2.zero,new Vector2(.3f,.8f)).AddComponent<LaserGate>();
            gate.ConfigureTravel(Vector2.zero,Vector2.down);
            gate.SwitchIds = new[] {sw.SwitchId,999999}; gate.Speed = 2f;
            var receiver = Box("Target",Vector2.right * 2,Vector2.one * .3f).AddComponent<TargetReceiver>();
            sim.Tick(.1f);
            Assert.IsTrue(sw.IsActive);
            Assert.IsFalse(receiver.IsLit);
            gate.Logic = GateLogic.All;
            sim.Tick(.1f); Assert.IsFalse(gate.RequestedOpen);
            gate.Logic = GateLogic.Any;
            for (int i = 0; i < 5; i++)
            {
                int before = sim.RecomputedFrames;
                sim.Tick(.1f);
                Assert.AreEqual(before + 1,sim.RecomputedFrames);
            }
            Assert.IsTrue(receiver.IsLit);
            beam.IsOn = false;
            sim.Tick(.1f); Assert.IsTrue(sw.IsActive);
            sim.Tick(.06f); Assert.IsFalse(sw.IsActive);
            beam.IsOn = true; sw.Mode = SwitchMode.Latch;
            sim.Tick(.1f); beam.IsOn = false; sim.Tick(1f);
            Assert.IsTrue(sw.IsActive);
            sim.ResetAllOpticsToInitial();
            Assert.IsFalse(sw.IsActive);
            Assert.AreEqual(gate.ClosedPosition,(Vector2)gate.transform.position);
        }

        [Test]
        public void ExternalChangesAndBackendsInvalidateExactlyOnce()
        {
            Emitter(Vector2.left * 3,LaserColor.White);
            var surface = Box("Wall",Vector2.right,Vector2.one).AddComponent<OpticalSurfaceBehaviour>();
            surface.Configure(12,OpticalSurfaceType.Absorber);
            sim.Tick(0f); sim.Tick(0f);
            Assert.AreEqual(1,sim.RecomputedFrames);
            surface.transform.position += Vector3.right;
            sim.Tick(0f);
            var box = (BoxCollider2D)surface.Shape;
            box.size = new Vector2(1.5f,.5f);
            sim.Tick(0f);
            sim.Settings.MaxRayDistance = 20;
            sim.Tick(0f);
            var report = sim.CompareEngines();
            Assert.IsTrue(report.TopologyMatches);
            Assert.Less(report.MaxPositionError,.02f);
            sim.Backend = TraceBackend.Analytical2D;
            sim.Tick(0f);
            surface.SetCollisionEnabled(false);
            sim.Tick(0f); sim.Tick(0f);
            Assert.AreEqual(6,sim.RecomputedFrames);
            Assert.IsFalse(sim.LastResult.Segments[0].DidHit);
        }

        [UnityTest]
        public IEnumerator NormalUpdateLoopAndSubscriptionsSurviveReenable()
        {
            var optic = Optic();
            var input = root.AddComponent<OpticalInputController>();
            int changes = 0;
            sim.OnMoveCountChanged += count => changes++;
            for (int i = 0; i < 2; i++) { sim.enabled = false; sim.enabled = true; }
            sim.Select(optic);
            input.RotateSelection(1);
            yield return null;
            yield return null;
            Assert.AreEqual(1,changes);
            Assert.Greater(sim.TotalFrames,0);
            Assert.IsNotNull(sim.LastResult);
            optic.enabled = false;
            Assert.IsNull(sim.Selected);
            Assert.AreEqual(0,sim.History.MoveCount);
        }

        [Test]
        public void RegistrationListenerMayImmediatelyDisableTheNewPart()
        {
            bool fieldWasBound = false;
            int added = 0, removed = 0;
            var notifications = new List<bool>();
            sim.PartRegistrationChanged += Observe;
            sim.PartRegistrationChanged += RecordOrder;
            var source = Emitter(Vector2.left,LaserColor.Red);
            sim.PartRegistrationChanged -= Observe;
            sim.PartRegistrationChanged -= RecordOrder;
            Assert.IsTrue(fieldWasBound);
            Assert.AreEqual(1,added);
            Assert.AreEqual(1,removed);
            CollectionAssert.AreEqual(new[] { true,false },notifications);
            Assert.IsNull(source.Simulation);
            Assert.IsEmpty(sim.Emitters);
            sim.Tick(0);
            Assert.IsEmpty(sim.LastResult.Segments);
            source.enabled = true;
            Assert.AreSame(sim,source.Simulation);
            Assert.AreEqual(1,sim.Emitters.Count);
            void Observe(LevelPart part, bool registering)
            {
                if (!registering) { removed++; return; }
                added++;
                fieldWasBound = part.Simulation == sim;
                part.enabled = false;
            }
            void RecordOrder(LevelPart _,bool registering) => notifications.Add(registering);
        }

        [Test]
        public void CacheInvalidationPublishesOneEmptyResultOnResetAndOnDisable()
        {
            Emitter(Vector2.left,LaserColor.Red);
            sim.Tick(0);
            int clears = 0;
            sim.OnRayTraceUpdated += Observe;
            sim.ResetAllOpticsToInitial();
            sim.ResetAllOpticsToInitial();
            Assert.AreEqual(1,clears);
            sim.Tick(0);
            sim.enabled = false;
            Assert.AreEqual(2,clears);
            Assert.IsNull(sim.LastResult);
            sim.OnRayTraceUpdated -= Observe;
            int frames = sim.TotalFrames;
            sim.Tick(0);
            Assert.AreEqual(frames,sim.TotalFrames,"显式调用停用的管理器也不能恢复缓存");
            sim.enabled = true;
            var order = new List<bool>();
            sim.OnRayTraceUpdated += ResetInTrace;
            sim.OnRayTraceUpdated += RecordOrder;
            sim.Tick(0);
            sim.OnRayTraceUpdated -= ResetInTrace;
            sim.OnRayTraceUpdated -= RecordOrder;
            CollectionAssert.AreEqual(new[] { true,false },order);
            void Observe(RayTraceResult r)
            {
                if (r != null) return;
                clears++;
                Assert.IsNull(sim.LastResult);
            }
            void ResetInTrace(RayTraceResult r) { if (r != null) sim.ResetAllOpticsToInitial(); }
            void RecordOrder(RayTraceResult r) => order.Add(r != null);
        }

        [TestCase(false),TestCase(true)]
        public void DeviceCallbacksCanInvalidateTraceBeforePublication(bool useSwitch)
        {
            Emitter(Vector2.left * 3,LaserColor.Red);
            var detector = Box("Detector",Vector2.zero,Vector2.one);
            if (useSwitch) detector.AddComponent<OpticalSwitch>().ActiveChanged += ResetOnActivation;
            else detector.AddComponent<TargetReceiver>().ChargeStateChanged += ResetOnActivation;
            var published = new List<RayTraceResult>();
            sim.OnRayTraceUpdated += published.Add;
            sim.Tick(1f);
            sim.OnRayTraceUpdated -= published.Add;
            Assert.AreEqual(1,published.Count);
            Assert.IsNull(published[0],"元件回调重置后不能再发出旧光路");
            Assert.IsNull(sim.LastResult);
            Assert.IsFalse(sim.Rules.IsCleared);
            void ResetOnActivation(bool active) { if (active) sim.ResetAllOpticsToInitial(); }
        }
    }
}
