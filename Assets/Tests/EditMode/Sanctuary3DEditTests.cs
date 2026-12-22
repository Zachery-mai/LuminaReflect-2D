// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Linq;
using Lumina.GameplayLogic.Sanctuary3D;
using Lumina.LevelsUI.Sanctuary3D;
using Lumina.OpticsCore.Sanctuary3D;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>解析边界、方向约定、折射、取景矩阵与八殿的实际光学回归。</summary>
    public sealed class Sanctuary3DEditTests
    {
        private static void Near(Vector3 actual,Vector3 expected,float tol=.00015f) =>
            Assert.That(Vector3.Distance(actual,expected),Is.LessThan(tol));

        [Test] public void DirectionsAndReflectionRespectWorldAxes()
        {
            Near(Optics3D.DirectionFromYawPitch(90,0),Vector3.right);
            Near(Optics3D.DirectionFromYawPitch(0,30),new Vector3(0,.5f,Mathf.Sqrt(.75f)));
            Vector3 n=new Vector3(1,2,-3).normalized,d=new Vector3(-2,1,3).normalized;
            Vector3 r=Optics3D.Reflect(d,-n);
            Near(r,d-2*Vector3.Dot(d,n)*n);
            Assert.That(Vector3.Angle(-d,n),Is.EqualTo(Vector3.Angle(r,n)).Within(.001f));
        }
        [Test] public void SnellAndCriticalAngle()
        {
            var d=new Vector3(.3f,.4f,Mathf.Sqrt(.75f));
            Assert.IsTrue(Optics3D.Refract(d,Vector3.back,1,1.5f,out var t));
            Near(t,new Vector3(.2f,.4f/1.5f,Mathf.Sqrt(1-1f/9)));
            float critical=Mathf.Asin(1/1.5f)*Mathf.Rad2Deg;
            foreach(float offset in new[]{-.1f,.1f})
            {
                d=Optics3D.DirectionFromYawPitch(critical+offset,0);
                bool exits=Optics3D.Refract(d,Vector3.forward,1.5f,1,out t);
                Assert.AreEqual(offset<0,exits);
                if(!exits) Near(t,Optics3D.Reflect(d,Vector3.back));
            }
        }
        [TestCase(0f,1f)] [TestCase(30f,.75f)] [TestCase(45f,.5f)] [TestCase(90f,0f)]
        public void MalusAndSplitterConserveExpectedBranches(float axis,float expected)
        {
            Assert.That(Optics3D.Malus(0,axis),Is.EqualTo(expected).Within(.00001f));
            var sim=new SanctuarySimulation(SanctuaryStages.Create(3)); SanctuaryStages.Reference(3,sim);
            Assert.That(sim.Trace.At(sim.Layout.Receivers[0].Id),Is.EqualTo(1.2f*.55f*.75f*.97f).Within(.001f));
            Assert.That(sim.Trace.Segments.Any(s=>s.Hit==sim.Layout.Receivers[0] && s.Polarization==30));
            Assert.That(sim.BarrierTransmission,Is.LessThan(.08f));
        }
        [Test] public void AllFourAnalyticBoundariesAndInsideExit()
        {
            var s=new Surface3D {Center=new Vector3(3,2,-1),Half=new Vector3(1,.8f,.5f),Rotation=Quaternion.Euler(20,45,12)};
            var d=s.Normal;
            Assert.IsTrue(Intersections3D.Hit(s,s.Center,d,out var t,out var n));
            Assert.That(t,Is.EqualTo(.5f).Within(.0001f)); Near(n,d);
            s.Shape=Shape3D.DiskQuad;
            Assert.IsFalse(Intersections3D.Hit(s,s.Center-d+s.Rotation*Vector3.right*1.1f,d,out _,out _));
            Assert.IsTrue(Intersections3D.Hit(s,s.Center-d*2,d,out t,out _)); Assert.That(t,Is.EqualTo(2).Within(.0001f));
            s.Shape=Shape3D.VerticalCapsule; s.Rotation=Quaternion.identity;s.Half=new Vector3(.35f,.575f,.35f);
            Assert.IsTrue(Intersections3D.Hit(s,s.Center+Vector3.up,Vector3.down,out t,out n));
            Assert.That(t,Is.EqualTo(.425f).Within(.0001f));Near(n,Vector3.up);
            s.Shape=Shape3D.Octahedron;s.Half=Vector3.one;
            Assert.IsTrue(Intersections3D.Hit(s,s.Center+Vector3.forward*3,Vector3.back,out t,out n));
            Assert.That(t,Is.EqualTo(3).Within(.0001f));Near(n,Vector3.forward);
        }
        [Test] public void PerspectiveRequiresPositiveDepthAlignmentAndClearSight()
        {
            var s=new SanctuarySimulation(SanctuaryStages.Create(4)); var l=s.Layout;
            s.SetPose(new Vector3(-3,2,-6.5f),26.56505f,-12.60438f);
            Matrix4x4 v=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(s.OpticalEyePos,s.ViewRotation,Vector3.one).inverse;
            var proj=Matrix4x4.Perspective(68,1.6f,.08f,180);
            Assert.IsTrue(Optics3D.Aligned(v,proj,s.OpticalEyePos,s.Forward,l.NearRing.Center,l.FarRing,out var a,out var b,out var angle));
            Assert.That((a-b).magnitude,Is.LessThan(.0001f));Assert.That(angle,Is.LessThan(.1f));
            Assert.IsFalse(Optics3D.Aligned(v,proj,s.OpticalEyePos,s.Forward,l.NearRing.Center,s.OpticalEyePos-s.Forward,out _,out _,out _));
            var wall=new Surface3D { Center=(s.OpticalEyePos+l.NearRing.Center)/2,Half=Vector3.one*.25f,Kind=Response3D.Wall,Id=999 };
            l.Surfaces.Add(wall); Assert.IsFalse(s.TryLockPerspectiveBridge()); l.Surfaces.Remove(wall);
            s.Look(2.2f,0);Assert.IsFalse(s.TryLockPerspectiveBridge());s.Look(-2.2f,0);
            Assert.IsTrue(s.TryLockPerspectiveBridge()); Assert.IsTrue(s.Trace.Segments.Any(seg=>seg.IsPerspectiveBridge));
            l.Sources.Clear();s.Refresh();Assert.IsFalse(s.Trace.Segments.Any(seg=>seg.IsPerspectiveBridge));
        }
        [Test] public void SnapshotTransformsPointAndDirectionAndPreservesBeam()
        {
            var a=new Vector3(-4,1.5f,-2);var b=new Vector3(3.8f,1.5f,-1.2f);
            var m=Optics3D.SnapshotTransform(a,Quaternion.identity,b,Quaternion.Euler(0,90,0));
            Near(m.MultiplyPoint3x4(a),b);Near(m.MultiplyVector(Vector3.right),Vector3.back);
            var s=new SanctuarySimulation(SanctuaryStages.Create(5));
            Assert.IsFalse(s.DeploySpatialSnapshot());s.SetPose(a-Vector3.up*1.5f,180,0);Assert.IsFalse(s.CaptureSpatialSnapshot());
            var beam=s.Layout.Sources[0]; beam.Polarization=37;beam.Energy=.63f;s.Layout.Sources[0]=beam;
            SanctuaryStages.Reference(5,s);Near(s.Portal.Origin,b);Near(s.Portal.Direction,Vector3.back);
            Assert.AreEqual(beam.Polarization,s.Portal.Polarization);Assert.AreEqual(beam.Color,s.Portal.Color);
            Assert.AreEqual(beam.Energy,s.Portal.Energy);Assert.IsTrue(s.Trace.Segments.Any(seg=>seg.IsSnapshotEmission && seg.Hit==s.Layout.Receivers[0]));
        }
        [Test] public void MonolithHasEntryInternalReflectionAndExit()
        {
            var s=new SanctuarySimulation(SanctuaryStages.Create(7));SanctuaryStages.Reference(7,s);
            var glass=s.Trace.Segments.Where(g=>g.Hit?.Kind==Response3D.RefractiveMonolith3D).ToArray();
            Assert.AreEqual(3,glass.Length); Near(glass[0].Outgoing,new Vector3(.4f,0,.916515f));
            Assert.IsTrue(glass[1].IsTotalInternalReflection);Assert.That(glass[1].End.x,Is.EqualTo(.4f).Within(.0002f));
            Near(glass[2].Outgoing,new Vector3(-.6f,0,.8f));Assert.Greater(s.Trace.At(s.Layout.Receivers[0].Id),.25f);
        }
        [Test] public void PortalBornInsideGlassUsesGlassToAirRatio()
        {
            var l=new TempleLayout3D();
            l.Surfaces.Add(new Surface3D { Id=1,Kind=Response3D.RefractiveMonolith3D,Half=new Vector3(5,5,1) });
            var incident=new Vector3(.3f,0,Mathf.Sqrt(.91f));
            l.Sources.Add(new Beam3D(Vector3.zero,incident){Snapshot=true});
            var trace=new RayTracer3D().Trace(l.Surfaces,l.Sources,default);
            Near(trace.Segments[0].Outgoing,new Vector3(.45f,0,Mathf.Sqrt(1-.45f*.45f)));
            Assert.IsTrue(trace.Segments.All(segment=>segment.IsSnapshotEmission));
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void EveryTempleRequiresRealEnergyAndDwell(int stage)
        {
            var s=new SanctuarySimulation(SanctuaryStages.Create(stage));s.Step(2.5f,Vector2.zero); Assert.IsFalse(s.Charged);
            SanctuaryStages.Reference(stage,s);s.Step(.20f,Vector2.zero);Assert.IsFalse(s.Charged);
            s.Step(.16f,Vector2.zero);Assert.IsTrue(s.Charged);
            foreach(var r in s.Layout.Receivers) Assert.That(s.Trace.At(r.Id),Is.GreaterThanOrEqualTo(.25f));
        }
        [Test] public void GeometryShaderImportsWithoutErrors()
        {
            var shader=Shader.Find("Lumina/Sanctuary3DGeometry");
            Assert.IsNotNull(shader);Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)] [TestCase(8)]
        public void HintPosesMatchSolvedTemple(int stage)
        {
            var layout=SanctuaryStages.Create(stage);
            var s=new SanctuarySimulation(layout);
            Assert.IsNotEmpty(layout.Idea); Assert.AreNotEqual(layout.Task,layout.Idea);
            SanctuaryStages.Reference(stage,s);
            var mirrors=layout.Route.Where(step=>step.Action==TempleAction.Tripod).ToArray();
            Assert.AreEqual(s.Tripods.Count,mirrors.Length);
            for(int i=0;i<mirrors.Length;i++)
            {
                var hint=mirrors[i]; var tripod=s.Tripods[i];
                Near(hint.Feet+Vector3.up*1.5f,tripod.Center);
                var hit=s.Trace.Segments.First(seg=>seg.Hit==tripod);
                Near(Optics3D.Reflect(hint.Incoming,hint.Rotation*Vector3.forward),hit.Outgoing);
            }
            Assert.AreEqual(s.Linked,layout.Route.Any(step=>step.Action==TempleAction.Observe));
            Assert.AreEqual(s.Captured,layout.Route.Any(step=>step.Action==TempleAction.Capture));
            if(s.HasPortal)
            {
                var deploy=layout.Route.Single(step=>step.Action==TempleAction.Deploy);
                Near(s.Portal.Origin,deploy.Feet+Vector3.up*1.5f+deploy.Rotation*Vector3.forward*.8f);
            }
            if(layout.HasBarrier)
                Assert.AreEqual(s.Eyepiece,layout.Route.Single(step=>step.Action==TempleAction.Polarize).Eyepiece);
            if(layout.Star!=null)
                Near(layout.Star.Normal,layout.Route.Single(step=>step.Action==TempleAction.Star).Rotation*Vector3.forward);
        }
    }
}
