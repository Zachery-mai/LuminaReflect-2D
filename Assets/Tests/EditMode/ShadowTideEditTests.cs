// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections.Generic;
using System.Linq;
using Lumina.GameplayLogic.ShadowTide;
using Lumina.OpticsCore;
using Lumina.OpticsCore.ShadowTide;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>以真实光源、可移动图元与固定步进验证照明、反射、光谱、引力及分支预算。</summary>
    public sealed class ShadowTideEditTests
    {
        [Test]
        public void TacticalRecommendationReadsLiveThreatAndReflectsTowardIt()
        {
            var sim=new ShadowTideCampaign(1);
            var guard=sim.Field.Spawn(AnomalyKind.SilverShieldGuard,new Vector2(5,0));
            Assert.AreSame(guard,sim.GuideThreat());
            var ghost=sim.Field.Spawn(AnomalyKind.SpectralPhaseGhost,new Vector2(-3,1),LaserColor.Blue);
            Assert.AreSame(ghost,sim.GuideThreat());
            var well=sim.Field.Spawn(AnomalyKind.GravityDevourer,new Vector2(-1,6));
            Assert.AreSame(well,sim.GuideThreat());
            sim.Field.Anomalies.Remove(well); Assert.AreSame(ghost,sim.GuideThreat());
            var original=sim.Field.Relics[0].Position;
            sim.GuidePose(0,0,out var p,out float angle);
            var outgoing=Vector2.Reflect(p.normalized,ShadowSpatialGridTracer.Unit(angle));
            Assert.Greater(Vector2.Dot(outgoing,(ghost.Position-p).normalized),.999f);
            sim.GuidePose(1,0,out var prism,out _);
            Assert.AreNotEqual(p,prism);
            Assert.Greater(Vector2.Dot(ShadowSpatialGridTracer.Rotate(prism.normalized,18),
                (ghost.Position-prism).normalized),.999f);
            Assert.AreEqual(original,sim.Field.Relics[0].Position);
            Assert.Zero(sim.Time); Assert.AreEqual(3,sim.Stars);
        }

        static TideRay[] Beam(Vector2 p,Vector2 d,LaserColor c=LaserColor.White,float e=1.55f) =>
            new[]{new TideRay(p,d,c,e)};
        static bool Hit(ShadowTideBattlefield f,TideOptic kind) =>
            f.Tracer.Segments.Any(b=>b.Surface>=0 && f.Surfaces[b.Surface].Kind==kind);

        [Test]
        public void MirrorCorridorLightsTheShadowBehindAnOpaqueWall()
        {
            var surfaces=new[]{
                TideSurface.Face(TideOptic.Pillar,0,Vector2.right,Vector2.left,.85f,true),
                TideSurface.Face(TideOptic.SpinningBeaconMirror,1,new Vector2(3,2),new Vector2(-1,-1),.65f,true)};
            var tracer=new ShadowSpatialGridTracer(); var visibility=new ShadowVisibility2DSolver();
            var p=new Vector2(3,0);
            visibility.Solve(surfaces,tracer.Segments,new TidePulse[0]);
            Assert.That(visibility.Polygon.Count,Is.GreaterThan(64));
            Assert.That(visibility.IsPointIlluminated(p),Is.False);
            tracer.Trace(surfaces,Beam(new Vector2(-2,2),Vector2.right));
            Assert.That(tracer.Segments[1].Ray.Direction.y,Is.EqualTo(-1).Within(.0001f));
            visibility.Solve(surfaces,tracer.Segments,new TidePulse[0]);
            Assert.That(visibility.SampleLightIntensity(p),Is.GreaterThan(.95f));
            Assert.That(visibility.IsPointIlluminated(new Vector2(1.6f,0)),Is.False);
        }

        [Test]
        public void GargoyleMovesInDarknessBecomesASpecularFaceAndShattersUnderFocus()
        {
            var f=new ShadowTideBattlefield(); var g=f.Spawn(AnomalyKind.StatueGargoyle,new Vector2(5,0));
            var beam=Beam(Vector2.zero,Vector2.right);
            f.Step(new TideRay[0],.02f); Assert.That(g.Position.x,Is.LessThan(5));
            f.Step(beam,.02f); Assert.IsTrue(g.IsPetrified);
            var pos=g.Position;
            Vector2 reflected=OpticalMath.Reflect(Vector2.right,g.CrystalNormal);
            Assert.That(Mathf.Abs(reflected.y),Is.GreaterThan(.5f));
            var side=f.Spawn(AnomalyKind.SpectralPhaseGhost,pos+reflected*2,LaserColor.Red);
            beam=Beam(Vector2.zero,Vector2.right,LaserColor.Red);
            f.Step(beam,.02f);
            Assert.That(g.Position,Is.EqualTo(pos));
            Assert.IsTrue(Hit(f,TideOptic.PetrifiedGargoyleMirror));
            Assert.That(Vector2.Distance(reflected,f.Tracer.Segments[1].Ray.Direction),Is.LessThan(.0001f));
            Assert.That(side.Health,Is.LessThan(1));
            for(int i=0;i<25;i++) f.Step(beam,.02f);
            Assert.IsFalse(f.Anomalies.Contains(g)); Assert.That(f.Score,Is.GreaterThanOrEqualTo(160));
        }

        [Test]
        public void GuardReflectsFrontIntoCoreButFlankingMirrorHitsRearBody()
        {
            var f=new ShadowTideBattlefield(); var guard=f.Spawn(AnomalyKind.SilverShieldGuard,new Vector2(4,0));
            f.Step(Beam(Vector2.zero,Vector2.right),.1f);
            Assert.That(guard.Health,Is.EqualTo(1)); Assert.That(f.Shield,Is.LessThan(100));
            Assert.IsTrue(f.Tracer.Segments.Any(b=>b.Ray.ReflectedByEnemyShield && b.Ray.Direction.x<-.999f));
            Assert.IsTrue(Hit(f,TideOptic.CorePort));
            f.Place(TideOptic.ConcaveCannonMirror,new Vector2(6,0),225);
            f.Step(Beam(new Vector2(6,-2),Vector2.up),.02f);
            Assert.IsTrue(Hit(f,TideOptic.AnomalyBody)); Assert.That(guard.Health,Is.LessThan(1));
        }

        [TestCase(LaserColor.Red,TideOptic.RedshiftScorchFilter)]
        [TestCase(LaserColor.Green,TideOptic.EmeraldPhaseFilter)]
        [TestCase(LaserColor.Blue,TideOptic.DeepBluePierceFilter)]
        public void GhostTransmitsUnmatchedSpectraAndDissolvesInPurifiedPrimary(LaserColor phase,TideOptic filter)
        {
            var f=new ShadowTideBattlefield(); var ghost=f.Spawn(AnomalyKind.SpectralPhaseGhost,new Vector2(5,0),phase);
            LaserColor wrong=phase==LaserColor.Red?LaserColor.Blue:LaserColor.Red;
            foreach(var c in new[]{LaserColor.White,LaserColor.Cyan,wrong})
            {
                f.Step(Beam(Vector2.zero,Vector2.right,c),.02f);
                Assert.That(ghost.Health,Is.EqualTo(1)); Assert.IsFalse(Hit(f,TideOptic.PhaseBody));
                Assert.That(f.Tracer.Segments[0].End.x,Is.EqualTo(14).Within(.001f));
            }
            f.Place(filter,new Vector2(2,0),180); var source=Beam(Vector2.zero,Vector2.right,wrong);
            f.Step(source,.02f);
            Assert.IsTrue(ghost.Manifest); Assert.That(ghost.Health,Is.LessThan(1));
            Assert.That(f.Tracer.Segments[1].Ray.Color,Is.EqualTo(phase));
            Assert.That(f.Tracer.Segments[1].Ray.Energy,Is.EqualTo(1.55f*.65f).Within(.0001f));
            for(int i=0;i<20;i++) f.Step(source,.02f);
            Assert.IsFalse(f.Anomalies.Contains(ghost));
        }

        [Test]
        public void GravityBendsGrazingLightAndSwallowedLightOverloadsTheHorizon()
        {
            var f=new ShadowTideBattlefield(); var well=f.Spawn(AnomalyKind.GravityDevourer,new Vector2(5,0));
            f.Step(Beam(new Vector2(0,.92f),Vector2.right),.02f);
            Assert.IsTrue(f.Tracer.Segments.Any(b=>b.Curved && b.Ray.Direction.y<-.04f));
            Assert.That(well.Overload,Is.GreaterThan(0));
            for(int i=0;i<20;i++) f.Step(Beam(Vector2.zero,Vector2.right),.02f);
            Assert.IsFalse(f.Anomalies.Contains(well));
        }

        [Test]
        public void AllTwelveRelicsAndAnomaliesShareOneBoundedFiniteTree()
        {
            var f=new ShadowTideBattlefield(); var sources=new List<TideRay>();
            for(int i=0;i<12;i++)
            {
                Vector2 p=new Vector2(-11+2*i,3);
                f.Place((TideOptic)i,p,90);
                sources.Add(new TideRay(p+Vector2.up,Vector2.down,LaserColor.White,3));
            }
            for(int i=0;i<4;i++) f.Spawn((AnomalyKind)i,new Vector2(-6+3*i,-3));
            for(int i=0;i<24;i++) sources.Add(new TideRay(new Vector2(9,4),Vector2.down,LaserColor.White,3));
            f.Preview(sources);
            Assert.That(f.Relics.Select(r=>r.Kind).Distinct().Count(),Is.EqualTo(12));
            for(int i=0;i<12;i++) Assert.IsTrue(Hit(f,(TideOptic)i),((TideOptic)i).ToString());
            Assert.That(f.Tracer.Segments.Count,Is.EqualTo(ShadowSpatialGridTracer.MaxTotalSegments));
            foreach(var s in f.Tracer.Segments)
            {
                Assert.That(s.Ray.Energy,Is.InRange(.06f,4f));
                Assert.That(s.End.x,Is.InRange(-14.001f,14.001f));
                Assert.That(s.End.y,Is.InRange(-8.201f,8.201f));
            }
        }

        [Test]
        public void ParallelMirrorCycleStopsBeforeDepthLimitAndWeakSourcesArePruned()
        {
            var tracer=new ShadowSpatialGridTracer();
            var mirrors=new[]{TideSurface.Face(TideOptic.SpinningBeaconMirror,0,Vector2.left,Vector2.right,1),
                TideSurface.Face(TideOptic.SpinningBeaconMirror,1,Vector2.right,Vector2.left,1)};
            tracer.Trace(mirrors,Beam(Vector2.zero,Vector2.right));
            Assert.IsTrue(tracer.LoopDetected); Assert.That(tracer.Segments.Count,Is.LessThan(14));
            tracer.Trace(mirrors,Beam(Vector2.zero,Vector2.right,LaserColor.Blue,.059f)); Assert.IsEmpty(tracer.Segments);
        }

        [Test]
        public void CapacitorStoresLightAndRechargeRequiresAnUnblockedReturnPath()
        {
            var f=new ShadowTideBattlefield(); f.Spawn(AnomalyKind.SilverShieldGuard,new Vector2(4,0));
            f.Step(Beam(Vector2.zero,Vector2.right),.3f); float hp=f.Shield;
            f.Place(TideOptic.ShieldRechargePrism,new Vector2(-2,0),0);
            f.Step(Beam(Vector2.zero,Vector2.left),.02f); Assert.That(f.Shield,Is.GreaterThan(hp));
            hp=f.Shield;
            // 光从棱柱外侧射入，新增镜面只截断返程，不能在棱柱受照时直接加盾。
            f.Place(TideOptic.ConcaveCannonMirror,new Vector2(-1,0),45);
            f.Step(Beam(new Vector2(-4,0),Vector2.right),.02f);
            Assert.IsTrue(Hit(f,TideOptic.ShieldRechargePrism)); Assert.IsFalse(Hit(f,TideOptic.CorePort));
            Assert.That(f.Shield,Is.EqualTo(hp));
            f.Place(TideOptic.PulseCapacitorTower,new Vector2(0,3),90);
            f.Step(Beam(Vector2.zero,Vector2.up),.02f); Assert.That(f.Relics[2].Charge,Is.GreaterThan(0));
            for(int i=0;i<151;i++) f.Step(Beam(Vector2.zero,Vector2.up),.02f);
            Assert.That(f.Pulses.Count,Is.EqualTo(1));
            Assert.IsTrue(f.Visibility.IsPointIlluminated(f.Pulses[0].Center+Vector2.up*f.Pulses[0].Radius));
        }

        [Test]
        public void PrismSplitterAndAmplifierPreserveTheirBranchLaws()
        {
            var tracer=new ShadowSpatialGridTracer();
            var surfaces=new List<TideSurface>();
            var source=Beam(Vector2.zero,Vector2.right);
            TideSurface Face(TideOptic kind,float x) => TideSurface.Face(kind,0,new Vector2(x,0),Vector2.left,1);
            surfaces.Add(Face(TideOptic.NewtonDispersionPrism,2)); tracer.Trace(surfaces,source);
            Assert.AreEqual(4,tracer.Segments.Count);
            for(int i=0;i<3;i++)
            {
                var child=tracer.Segments[i+1].Ray;
                Assert.AreEqual((LaserColor)(1<<i),child.Color);
                Assert.That(Vector2.SignedAngle(Vector2.right,child.Direction),Is.EqualTo((i-1)*18).Within(.001f));
            }
            surfaces[0]=Face(TideOptic.HalfSilveredSplitter,2); tracer.Trace(surfaces,source);
            Assert.AreEqual(3,tracer.Segments.Count);
            Assert.That(tracer.Segments[1].Ray.Direction.x,Is.EqualTo(-1).Within(.0001f));
            Assert.That(tracer.Segments[2].Ray.Direction.x,Is.EqualTo(1).Within(.0001f));
            foreach(var child in tracer.Segments.Skip(1))
                Assert.That(child.Ray.Energy,Is.EqualTo(1.55f*.62f).Within(.0001f));
            surfaces[0]=Face(TideOptic.ResonanceAmplifier,2); surfaces.Add(Face(TideOptic.SpinningBeaconMirror,4));
            tracer.Trace(surfaces,source);
            Assert.That(tracer.Segments[1].Ray.Energy,Is.EqualTo(1.55f*1.75f).Within(.0001f));
            Assert.AreEqual(tracer.Segments[2].Ray.Energy,tracer.Segments[3].Ray.Energy);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DefaultDraftClearsEveryWaveWithRealKills(int archetype)
        {
            var campaign=new ShadowTideCampaign(archetype);
            int callbacks=0;
            campaign.Cleared+=(wave,stars,score)=>{
                Assert.AreEqual(++callbacks,wave); Assert.That(stars,Is.InRange(1,3)); Assert.That(score,Is.GreaterThan(0));
            };
            for(int wave=1;wave<=12;wave++)
            {
                int enemies=campaign.Field.Anomalies.Count,previousKills=campaign.Field.Kills;
                for(int tick=0;tick<8000 && !campaign.Victory && !campaign.Choosing && !campaign.Defeated;tick++)
                    campaign.Tick(.02f);
                Assert.AreEqual(enemies,campaign.Field.Kills-previousKills,"光学击杀数，第 "+wave+" 波");
                Assert.That(campaign.Field.Shield,Is.GreaterThan(0));
                if(wave<12) { Assert.IsTrue(campaign.Choosing); campaign.Choose(0); }
            }
            Assert.AreEqual(12,callbacks); Assert.IsTrue(campaign.Victory); Assert.IsFalse(campaign.Choosing);
            campaign.ContinueEndless(); Assert.AreEqual(13,campaign.Wave); Assert.IsNotEmpty(campaign.Field.Anomalies);
        }
    }
}
