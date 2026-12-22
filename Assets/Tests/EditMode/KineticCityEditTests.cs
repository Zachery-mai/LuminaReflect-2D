// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Lumina.OpticsCore;
using Lumina.OpticsCore.KineticCity;
using Lumina.GameplayLogic.KineticCity;
using Lumina.LevelsUI.KineticCity;

namespace Lumina.Tests.EditMode
{
    /// <summary>以实际解析追踪器验证热力学实验，不依赖场景、渲染或墙钟。</summary>
    public sealed class KineticCityEditTests
    {
        [TestCase(1),TestCase(2),TestCase(3),TestCase(4),TestCase(5)]
        [TestCase(6),TestCase(7),TestCase(8),TestCase(9)]
        public void ReferencePreviewUsesEveryAdjustablePoseWithoutAdvancingTime(int stage)
        {
            var live=KineticCityStageCatalog.Create(stage);
            var before=live.Snapshot();
            var reference=KineticCityStageCatalog.Create(stage);
            reference.Reference();
            var adjustable=reference.Devices.Where(d=>d.Adjustable).ToArray();
            Assert.IsNotEmpty(adjustable);
            foreach (var d in adjustable)
            {
                Assert.AreEqual(d.Home,d.Position); Assert.AreEqual(d.SolutionAngle,d.Angle);
                Assert.IsTrue(reference.Trace.Segments.Any(s=>s.DidHit && s.HitSurfaceId==d.Faces[0].SurfaceId),d.Name);
            }
            Assert.Zero(reference.Tick); CollectionAssert.AreEqual(before,live.Snapshot());
        }

        [Test]
        public void RadiationPressureAndSignedTorque()
        {
            var n=Vector2.left;
            var normal=KineticOptics.Pressure(Vector2.right,n,.8f,1);
            Assert.That(normal.x,Is.EqualTo(1.6f).Within(1e-6f));
            Assert.That(normal.y,Is.Zero);
            Assert.That(KineticOptics.Pressure(KineticOptics.Unit(60),n,.8f,1).x,
                Is.EqualTo(normal.x*.5f).Within(1e-6f));
            Assert.That(KineticOptics.Pressure(Vector2.right,n,.8f,0).x,Is.EqualTo(normal.x*.5f));
            Assert.AreEqual(Vector2.zero,KineticOptics.Pressure(Vector2.left,n,.8f,1));
            Assert.AreEqual(-normal.x,KineticOptics.Torque(Vector2.up,Vector2.zero,normal));
            Assert.AreEqual(normal.x,KineticOptics.Torque(Vector2.down,Vector2.zero,normal));
            Assert.AreEqual(0,KineticOptics.EffectiveReflection(OpticalSurfaceType.Absorber,1));
            Assert.AreEqual(.55f,KineticOptics.EffectiveReflection(OpticalSurfaceType.BeamSplitter,1));
        }

        [Test]
        public void PistonHasRepeatedPeaksAndTroughsAndOrderedPulses()
        {
            var w=KineticCityStageCatalog.Create(3); w.Reference();
            var car=w.Devices.OfType<SailCart>().Single();
            var peaks=new List<float>(); var troughs=new List<float>();
            int sign=0, lastPulse=0;
            for (int i=0;i<400;i++)
            {
                float old=car.Distance; w.Step();
                int movement=Math.Sign(car.Distance-old);
                if (movement!=0)
                {
                    if (movement!=sign && sign>0) peaks.Add(old);
                    if (movement!=sign && sign<0) troughs.Add(old);
                    sign=movement;
                }
                if (w.Pulses!=lastPulse)
                {
                    Assert.That(w.Receivers.Single(r=>r.Lit).PulseSide,Is.EqualTo(lastPulse%2));
                    lastPulse=w.Pulses;
                }
            }
            Assert.That(peaks.Count,Is.GreaterThanOrEqualTo(3)); Assert.That(peaks.Min(),Is.GreaterThan(.58f));
            Assert.That(troughs.Count,Is.GreaterThanOrEqualTo(3)); Assert.That(troughs.Max(),Is.LessThan(.12f));
            Assert.That(w.Pulses,Is.GreaterThanOrEqualTo(5)); Assert.That(w.ClearTick,Is.Positive);
            w.Reset(); car.Mobility=0; w.Preview();
            for (int i=0;i<400;i++) w.Step();
            Assert.AreEqual(1,w.Pulses); Assert.AreEqual(0,w.ClearTick);
        }

        [Test]
        public void IceHasStrictlyConvexBoundaryContinuousSnellSweepAndConservesWater()
        {
            var w=KineticCityStageCatalog.Create(4); w.Reference();
            var ice=w.Devices.OfType<MeltingIce>().Single();
            var tank=ice.Drain;
            float first=0,last=0; int samples=0;
            while (ice.CurrentMass>0 && w.Tick<400)
            {
                var face=ice.Faces[0]; var v=face.GetWorldConvexPolygon();
                Assert.AreEqual(1.31f,face.RefractiveIndex); Assert.AreEqual(4,v.Length);
                for (int j=0;j<4;j++)
                {
                    Vector2 a=v[(j+1)%4]-v[j],b=v[(j+2)%4]-v[(j+1)%4];
                    Assert.That(a.x*b.y-a.y*b.x,Is.GreaterThan(.0001f));
                }
                var exiting=w.Trace.Segments.First(s=>s.ParentSegmentId>=0 &&
                    w.Trace.Segments[s.ParentSegmentId].IsInternalRefraction && !s.IsInternalRefraction);
                float angle=Mathf.Atan2(exiting.Direction.y,exiting.Direction.x)*Mathf.Rad2Deg;
                if (samples==0) first=angle;
                else Assert.That(Mathf.Abs(angle-last),Is.LessThan(.4f));
                samples++; last=angle;
                w.Step();
                Assert.That(tank.LeftVolume+tank.RightVolume,
                    Is.EqualTo((ice.InitialMass-ice.CurrentMass)*MeltingIce.WaterPerMass).Within(2e-6));
            }
            Assert.That(samples,Is.GreaterThan(30)); Assert.That(Math.Abs(last-first),Is.GreaterThan(6));
            Assert.That(ice.CurrentMass,Is.Zero); Assert.IsEmpty(ice.Faces[0].GetWorldConvexPolygon());
            Assert.IsFalse(w.Trace.Segments.Any(s=>s.HitSurfaceId==ice.Faces[0].SurfaceId));
        }

        [Test]
        public void FocusMustCombineBeamsAndCoolingReturnsMirrorToPlane()
        {
            var w=KineticCityStageCatalog.Create(6); w.Reference();
            var m=w.Devices.OfType<ThermalMirror>().Single(); var fuse=w.Devices.OfType<FusePrism>().Single();
            Assert.AreEqual(OpticalSurfaceType.PlaneMirror,m.Faces[0].SurfaceType);
            Assert.Less(fuse.Load().Energy,FusePrism.Threshold);
            bool focus=false;
            float radius=24;
            for (int i=0;i<180;i++)
            {
                w.Step();
                Assert.LessOrEqual(m.Faces[0].CurvatureRadius,radius); radius=m.Faces[0].CurvatureRadius;
                if (fuse.Load().Energy<FusePrism.Threshold) continue;
                focus=true;
                var hits=w.Trace.Segments.Where(s=>s.HitSurfaceId==fuse.Faces[0].SurfaceId).ToArray();
                Assert.AreEqual(2,hits.Select(s=>s.EmitterIndex).Distinct().Count());
                Assert.IsTrue(hits.All(s=>s.Energy<FusePrism.Threshold));
                Assert.AreEqual(OpticalSurfaceType.CurvedMirror,m.Faces[0].SurfaceType);
            }
            Assert.IsTrue(focus && fuse.Broken); Assert.AreEqual(fuse.LandedPosition,fuse.PrismPosition);
            w.Emitters.Clear(); w.Preview();
            for (int i=0;i<400;i++) w.Step();
            Assert.AreEqual(OpticalSurfaceType.PlaneMirror,m.Faces[0].SurfaceType);
            Assert.AreEqual(24f,m.Faces[0].CurvatureRadius);
            w=KineticCityStageCatalog.Create(6); w.Reference(); w.Emitters.RemoveAt(0); w.Preview();
            for (int i=0;i<400;i++) w.Step();
            Assert.IsFalse(w.Devices.OfType<FusePrism>().Single().Broken);
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)]
        public void TenIndependentRunsHaveIdenticalStateBytes(int stage)
        {
            byte[] baseline=null;
            for (int run=0;run<10;run++)
            {
                var w=KineticCityStageCatalog.Create(stage); w.Reference(); byte[] cold=w.Snapshot();
                for (int i=0;i<400;i++) w.Step();
                Assert.That(w.ClearTick,Is.InRange(stage==9?250:1,stage==9?350:360));
                if (run==0) baseline=w.Snapshot(); else CollectionAssert.AreEqual(baseline,w.Snapshot());
                w.Reset(); CollectionAssert.AreEqual(cold,w.Snapshot());
            }
        }

        [Test]
        public void BothDifferentialWindowsAndBothFloatingReflectionsAreNecessary()
        {
            for (int n=0;n<2;n++)
            {
                var w=KineticCityStageCatalog.Create(2);
                var mirrors=w.Devices.Where(d=>d.Adjustable).ToArray();
                mirrors[n].Angle=mirrors[n].SolutionAngle; w.Preview();
                for (int i=0;i<400;i++) w.Step();
                Assert.AreEqual(0,w.ClearTick,"单侧窗口 "+n);
            }
            var tankWorld=KineticCityStageCatalog.Create(5); tankWorld.Reference();
            for (int i=0;i<400;i++) tankWorld.Step();
            var water=tankWorld.Devices.OfType<WaterTank>().Single();
            int receiver=tankWorld.Receivers.Single().Faces[0].SurfaceId;
            var path=tankWorld.Trace.Segments;
            var hit=path.Single(s=>s.HitSurfaceId==receiver);
            var floating=path[hit.ParentSegmentId];
            Assert.AreEqual(water.Faces[2].SurfaceId,floating.HitSurfaceId);
            Assert.AreEqual(water.Faces[0].SurfaceId,path[floating.ParentSegmentId].HitSurfaceId);
            Assert.That(water.LeftVolume,Is.EqualTo(water.RightVolume).Within(1e-6));
        }

        [Test]
        public void RelayStagesRespectMechanicalOrderAndKeepClearAfterDarkness()
        {
            foreach (int stage in new[]{8,9})
            {
                var w=KineticCityStageCatalog.Create(stage); w.Reference();
                var fuse=w.Devices.OfType<FusePrism>().Single();
                var ice=w.Devices.OfType<MeltingIce>().Single();
                var car=w.Devices.OfType<SailCart>().SingleOrDefault();
                bool sawHeating=false, sawFocus=false;
                for (int i=0;i<400;i++)
                {
                    w.Step();
                    if (ice.CurrentMass<ice.InitialMass)
                    {
                        sawHeating=true;
                        if (stage==8) Assert.AreEqual(fuse.LandedPosition,fuse.PrismPosition);
                        else Assert.AreEqual(car.Travel,car.Distance);
                    }
                    if (fuse.Load().Energy>=FusePrism.Threshold)
                    {
                        sawFocus=true;
                        if (stage==9)
                        {
                            Assert.That(ice.Drain.FloatHeight,Is.GreaterThan(.5f));
                            Assert.IsTrue(w.Receivers[0].Lit);
                        }
                    }
                }
                Assert.IsTrue(sawHeating && sawFocus); int clear=w.ClearTick;
                Assert.That(clear,Is.Positive); w.Emitters.Clear(); w.Preview();
                for (int i=0;i<30;i++) w.Step();
                Assert.AreEqual(clear,w.ClearTick);
                Assert.IsFalse(w.Receivers.Last().Illuminated);
            }
        }

        [Test]
        public void FinalCascadeRequiresEachUpstreamOpticalLink()
        {
            for (int missing=0;missing<6;missing++)
            {
                var w=KineticCityStageCatalog.Create(9); w.Reference();
                switch (missing)
                {
                    case 0: w.Emitters.RemoveAt(0); break;
                    case 1: w.Devices.OfType<SailCart>().Single().Mobility=0; break;
                    case 2: w.Devices.OfType<MeltingIce>().Single().MeltRate=0; break;
                    case 3: w.Devices.OfType<MeltingIce>().Single().Drain=null; break;
                    case 4: w.Devices.OfType<ThermalMirror>().Single().HeatCapacityFactor=0; break;
                    case 5: w.Emitters.RemoveAt(w.Emitters.Count-1); break;
                }
                w.Preview(); for (int i=0;i<400;i++) w.Step();
                Assert.AreEqual(0,w.ClearTick,"断开环节 "+missing);
            }
        }
    }
}
