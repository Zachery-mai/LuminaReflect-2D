// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Linq;
using Lumina.GameplayLogic.FluidCraft;
using Lumina.LevelsUI.FluidCraft;
using Lumina.OpticsCore;
using Lumina.OpticsCore.FluidCraft;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    /// <summary>用解析不变量、真实光功率以及移除机制的反例验证工坊数值解。</summary>
    public sealed class FluidCraftEditTests
    {
        private static FluidWorkbench Painted(int stage)
        {
            var b=FluidCraftStages.Create(stage);
            FluidCraftStages.Paint(stage,b); b.Step(2);
            return b;
        }

        [Test]
        public void GentleFiberHasOnlyTirAndAcuteWallSplitsAccordingToSnell()
        {
            var gentle=Painted(1).World;
            Assert.That(QuartzFiber.CriticalAngle,Is.EqualTo(41.14f).Within(.03f));
            Assert.IsTrue(gentle.Beams.Any(s=>s.IsTIR));
            Assert.IsFalse(gentle.Beams.Any(s=>s.IsCriticalLeak));
            Assert.That(gentle.Receivers[0].Power,Is.EqualTo(1).Within(.0001f));
            var sharp=Painted(3).World;
            var split=sharp.Beams.First(s=>s.IsCriticalLeak);
            var outer=sharp.Beams.First(s=>(s.Path & LightPath.CriticalLeak)!=0);
            var inner=sharp.Beams.First(s=>(s.Path & LightPath.Retained)!=0);
            Assert.Less(split.Angle,QuartzFiber.CriticalAngle);
            Assert.AreEqual(-1,outer.FiberId); Assert.AreEqual(split.FiberId,inner.FiberId);
            Assert.That(inner.Energy/split.Energy,Is.InRange(.38f,.65f));
            Assert.That(inner.Energy+outer.Energy,Is.EqualTo(.98f*split.Energy).Within(.0001f));
            float sinOut=Mathf.Abs(Vector2.Dot((outer.B-outer.A).normalized,CraftGeometry.Left(split.Normal)));
            Assert.That(sinOut,Is.EqualTo(QuartzFiber.Index*Mathf.Sin(split.Angle*Mathf.Deg2Rad)).Within(.0005f));
            Assert.IsTrue(sharp.GateOpen && sharp.AllLit);
            // 移走漏光开关后，保留分支仍存在，但门挡住主靶。
            sharp.Receivers.RemoveAll(t=>t.Switch); sharp.Trace();
            Assert.IsFalse(sharp.GateOpen); Assert.IsFalse(sharp.AllLit);
        }

        [Test]
        public void SilverAtTheAcuteFiberWallReplacesTheLeakWithOneReflection()
        {
            var b=Painted(3);
            var split=b.World.Beams.First(s=>s.IsCriticalLeak);
            Assert.IsTrue(b.Draw(CraftTool.Silver,new[]{split.B},.18f));b.Step(0);
            Assert.IsFalse(b.World.GateOpen);
            Assert.IsFalse(b.World.Beams.Any(s=>(s.Path & LightPath.CriticalLeak)!=0));
            var reflected=b.World.Beams.First(s=>(s.Path & LightPath.Silver)!=0);
            Assert.AreEqual(split.FiberId,reflected.FiberId);
            Assert.AreEqual(split.Energy*.97f,reflected.Energy,.0001f);
        }

        [Test]
        public void AReceiverOrBarrierSmallerThanOneFogStepIsStillHit()
        {
            var w=new FluidOptics();
            w.Fog.Add(new MirageFog(Vector2.zero,2,.6f));
            w.Sources.Add(new CraftSource(Vector2.zero,Vector2.right,LaserColor.Red));
            w.Receivers.Add(new CraftReceiver(new Vector2(.045f,0),.005f,LaserColor.Red,.9f));
            w.Trace(); Assert.IsTrue(w.AllLit);
            w.Barriers.Add(new CraftBarrier(new Vector2(.02f,0),.003f));
            w.Trace();Assert.IsFalse(w.AllLit);
            Assert.That(w.Beams.Last().B.x,Is.EqualTo(.017f).Within(.0001f));
        }

        [Test]
        public void CrossingFibersKeepTheIdentityOfEachColor()
        {
            var w=Painted(2).World;
            foreach (var source in w.Sources)
            {
                var ids=w.Beams.Where(s=>s.Color==source.Color && s.FiberId>=0).Select(s=>s.FiberId).Distinct().ToArray();
                CollectionAssert.AreEqual(new[]{w.Fibers[source.Color==LaserColor.Red?0:1].Id},ids);
            }
            Assert.IsTrue(w.AllLit);
        }

        [Test]
        public void FusedIsosurfaceIsClosedAndNeededForHighPowerFocus()
        {
            var w=Painted(4).World; var field=w.Water;
            Assert.IsTrue(field.IsFused(Vector2.right));
            var loops=field.Contours(); Assert.AreEqual(1,loops.Count); Assert.Greater(loops[0].Count,24);
            foreach(var p in loops[0])
            {
                Assert.That(field.Field(p),Is.EqualTo(1).Within(.001f));
                var outward=-field.Gradient(p).normalized;
                Assert.Less(field.Field(p+.005f*outward),1);
            }
            Assert.IsTrue(field.Intersect(new Vector2(-3,.25f),Vector2.right,8,out float distance,out var normal));
            Assert.Less(normal.x,0);
            Assert.That(field.Field(new Vector2(-3+distance,.25f)),Is.EqualTo(1).Within(.0001f));
            Assert.GreaterOrEqual(w.Receivers[0].Power,.71f);
            field.Drops.RemoveAt(0);w.Trace();Assert.IsFalse(w.AllLit);
            field.Drops.Add(new WaterDroplet(new Vector2(4,2),.45f));
            Assert.AreEqual(2,field.Contours().Count);Assert.IsFalse(field.IsFused(Vector2.right));
        }

        [Test]
        public void WaterSpectrumUsesThreePhysicalIndicesAndDistinctEmergentDirections()
        {
            Assert.AreEqual(1.331f,WaterDroplet.Index(LaserColor.Red,1),.000001f);
            Assert.AreEqual(1.335f,WaterDroplet.Index(LaserColor.Green,1),.000001f);
            Assert.AreEqual(1.340f,WaterDroplet.Index(LaserColor.Blue,1),.000001f);
            var w=Painted(6).World;
            foreach(var t in w.Receivers)Assert.That(t.Power,Is.EqualTo(1f/3).Within(.0001f));
            w.Water.DispersionScale=1; w.Receivers.Clear();w.Trace();
            float Slope(LaserColor c)
            {
                var s=w.Beams.Last(v=>v.Color==c);
                Assert.That((s.Path & LightPath.Spectrum)!=0);
                return (s.B.y-s.A.y)/(s.B.x-s.A.x);
            }
            Assert.Greater(Slope(LaserColor.Red),Slope(LaserColor.Green)+.0001f);
            Assert.Greater(Slope(LaserColor.Green),Slope(LaserColor.Blue)+.0001f);
        }

        [Test]
        public void SilverReflectsOnEitherSideAndFollowsItsWaterSurface()
        {
            var w=Painted(5).World;
            Assert.IsTrue(w.Beams.Any(s=>(s.Path & LightPath.Silver)!=0));
            w.Silver.Clear(); w.Trace(); Assert.IsFalse(w.AllLit);
            var b=new FluidWorkbench(10);
            b.Draw(CraftTool.Water,new[]{Vector2.zero},1);
            Assert.IsFalse(b.Draw(CraftTool.Silver,new[]{new Vector2(3,3)},.2f));
            Assert.IsTrue(b.Draw(CraftTool.Silver,new[]{Vector2.left},.2f));
            var d=b.World.Water.Drops[0];d.Center=Vector2.up;
            b.World.Sources.Add(new CraftSource(new Vector2(-3,1),Vector2.right,LaserColor.Red)); b.World.Trace();
            var reflected=b.World.Beams.Last();
            Assert.That(reflected.Energy,Is.EqualTo(.97f).Within(.00001f));
            Assert.That(reflected.B.x,Is.LessThan(reflected.A.x));
            Assert.AreEqual(LightPath.Silver,reflected.Path);
        }

        [Test]
        public void Rk4MatchesFieldDerivativeAndConvergesAroundTheHazard()
        {
            var w=Painted(7).World; var p=new Vector2(-1,0); float h=.001f;
            MirageFog.Sample(w.Fog,p,out var g);
            float finite=(MirageFog.Sample(w.Fog,p+Vector2.up*h,out _)-MirageFog.Sample(w.Fog,p-Vector2.up*h,out _))/(2*h);
            Assert.That(g.y,Is.EqualTo(finite).Within(.001f));
            Vector2 Integrate(float step,int count)
            {
                Vector2 pt=new Vector2(-2,0),d=Vector2.right;
                for(int i=0;i<count;i++)MirageFog.Step(w.Fog,pt,d,step,out pt,out d);
                Assert.That(d.magnitude,Is.EqualTo(1).Within(.00001f));return pt;
            }
            var coarse=Integrate(.1f,30);
            Assert.Greater(coarse.y,.5f);
            Assert.That((coarse-Integrate(.05f,60)).magnitude,Is.LessThan(.0003f));
            Assert.Greater(w.Beams.Count(s=>(s.Path & LightPath.Mirage)!=0),30);
            w.Fog.Clear();w.Trace();Assert.IsFalse(w.AllLit);
        }

        [Test]
        public void LocalEraseRefundsOnlyWhatWasTouchedAndReplaysTheLedger()
        {
            var b=new FluidWorkbench(6);
            Assert.IsTrue(b.Draw(CraftTool.Water,new[]{Vector2.zero,Vector2.right*2},.4f));
            float water=b.Spent;int count=b.World.Water.Drops.Count;Assert.Greater(count,1);
            Assert.IsTrue(b.Draw(CraftTool.Quartz,new[]{Vector2.up*2,new Vector2(2,2)},.2f));
            float both=b.Spent;
            Assert.IsFalse(b.Draw(CraftTool.Quartz,new[]{Vector2.zero,Vector2.right*30},.3f));
            Assert.IsTrue(b.Draw(CraftTool.Eraser,new[]{Vector2.zero},.1f));
            Assert.AreEqual(count-1,b.World.Water.Drops.Count);
            Assert.AreEqual(both-water/count,b.Spent,.00001f);
            Assert.AreEqual(1,b.World.Fibers.Count); b.Undo();
            Assert.AreEqual(count,b.World.Water.Drops.Count); Assert.AreEqual(both,b.Spent,.00001f);
            b.Redo();Assert.AreEqual(count-1,b.World.Water.Drops.Count);
            Assert.IsTrue(b.Draw(CraftTool.Eraser,new[]{new Vector2(1,2)},.1f));
            Assert.AreEqual(0,b.World.Fibers.Count);
            Assert.AreEqual(water-water/count,b.Spent,.00001f);
            b.Undo();b.Undo();b.Undo();b.Undo();
            Assert.AreEqual(1,b.RemainingInkRatio); Assert.AreEqual(0,b.StrokeCount);
            Assert.IsTrue(b.Draw(CraftTool.Fog,new[]{Vector2.one},1));b.Redo();
            Assert.AreEqual(1,b.Strokes.Count);
        }

        [Test]
        public void SandboxExhibitRoundTripsWaterMotionLightsAndEarlierEdits()
        {
            var b=FluidCraftStages.Create(0);
            var defaults=FluidCraftStages.Create(0);
            var startLights=defaults.World.Sources.Select(s=>s.Position).ToArray();
            Assert.IsTrue(b.Draw(CraftTool.Water,new[]{Vector2.up,Vector2.up+2*Vector2.right},.4f));
            int fullDropCount=b.World.Water.Drops.Count;
            Assert.IsTrue(b.Draw(CraftTool.Eraser,new[]{Vector2.up},.1f));
            Assert.IsTrue(b.Draw(CraftTool.Fog,new[]{Vector2.up},1));
            for (int i=0;i<b.World.Sources.Count;i++) b.World.Sources[i].Position+=new Vector2(i+1,1);
            b.Gravity=true;
            b.Step(3*FluidWorkbench.Tick);
            var strokes=b.Strokes.ToArray();
            var positions=b.World.Sources.Select(s=>s.Position).ToArray();
            var drops=b.World.Water.Drops.ToArray();
            var centers=drops.Select(d=>d.Center).ToArray();
            var velocities=drops.Select(d=>d.Velocity).ToArray();
            int history=b.StrokeCount;
            b.ReplaceSandboxArt(board=>{
                board.World.Sources.AddRange(defaults.World.Sources);
                FluidCraftStages.Paint(0,board);
            });
            var exhibit=b.Strokes.ToArray();
            b.Step(2);
            Assert.AreEqual(history+1,b.StrokeCount);
            Assert.IsFalse(b.Gravity || b.Cleared);
            Assert.AreEqual(1f,b.RemainingInkRatio);
            CollectionAssert.AreEqual(startLights,b.World.Sources.Select(s=>s.Position));

            void CheckPlayerArt()
            {
                Assert.AreEqual(history,b.StrokeCount);
                Assert.IsTrue(b.Gravity);
                CollectionAssert.AreEqual(strokes,b.Strokes);
                CollectionAssert.AreEqual(positions,b.World.Sources.Select(s=>s.Position));
                CollectionAssert.AreEqual(drops,b.World.Water.Drops);
                CollectionAssert.AreEqual(centers,drops.Select(d=>d.Center));
                CollectionAssert.AreEqual(velocities,drops.Select(d=>d.Velocity));
            }
            b.Undo(); CheckPlayerArt();
            b.Undo(); Assert.IsEmpty(b.World.Fog);
            b.Undo(); Assert.AreEqual(fullDropCount,b.World.Water.Drops.Count);
            b.Redo(); b.Redo(); CheckPlayerArt();
            // 再移动水珠与光源，验证重做和下一次撤销读取的是快照时的值。
            b.Step(4*FluidWorkbench.Tick); b.World.Sources[0].Position=Vector2.zero;
            b.Redo();
            CollectionAssert.AreEqual(exhibit,b.Strokes);
            CollectionAssert.AreEqual(startLights,b.World.Sources.Select(s=>s.Position));
            Assert.AreEqual(1,b.World.Fibers.Count);
            b.Undo(); CheckPlayerArt();
        }

        [Test]
        public void FailedExhibitKeepsRedoAndSuccessfulExhibitStartsANewBranch()
        {
            var b=FluidCraftStages.Create(0);
            b.Draw(CraftTool.Water,new[]{Vector2.up},.4f);
            b.Draw(CraftTool.Fog,new[]{Vector2.one},1);
            b.Undo();
            Assert.Throws<System.InvalidOperationException>(()=>b.ReplaceSandboxArt(board=>{
                board.Draw(CraftTool.Quartz,new[]{Vector2.zero,Vector2.right},.2f);
                throw new System.InvalidOperationException("中断展演构建");
            }));
            Assert.AreEqual(1,b.StrokeCount); Assert.AreEqual(1,b.World.Water.Drops.Count);
            Assert.AreEqual(3,b.World.Sources.Count); Assert.IsEmpty(b.World.Fibers);
            b.Redo(); Assert.AreEqual(1,b.World.Fog.Count);
            b.Undo();
            b.ReplaceSandboxArt(board=>FluidCraftStages.Paint(0,board));
            b.Redo(); Assert.AreEqual(2,b.StrokeCount);
            b.Undo(); Assert.IsEmpty(b.World.Fog);
        }

        [Test]
        public void GravityNeedsASupportToCaptureBothDropsAndKeepFocus()
        {
            var free=FluidCraftStages.Create(8);
            for(int i=0;i<180;i++)
            {
                free.Step(FluidWorkbench.Tick);
                if(free.World.Water.Drops.Count==2)
                    Assert.IsFalse(free.World.Water.IsFused(free.World.Water.Drops[0].Center));
                Assert.IsFalse(free.Cleared);
            }
            Assert.AreEqual(0,free.World.Water.Drops.Count);
            FluidCraftStages.Paint(8,free);free.ReleaseWater();free.Step(2);
            Assert.IsTrue(free.Cleared,"空跑后画托槽并重新落珠也应可玩");
            var caught=Painted(8);var d=caught.World.Water.Drops[0];var center=d.Center;
            Assert.IsTrue(caught.World.AllLit && caught.World.Water.IsFused(center));caught.Step(2);
            Assert.That((d.Center-center).magnitude,Is.LessThan(.005f));
            caught.Undo();caught.Step(2);Assert.AreEqual(0,caught.World.Water.Drops.Count);
            var ledge=new FluidWorkbench(1){Gravity=true};
            ledge.World.Barriers.Add(new CraftBarrier(Vector2.zero,1));ledge.SeedWater(Vector2.up*2,.4f);
            ledge.Step(2);Assert.AreEqual(1.4f,ledge.World.Water.Drops[0].Center.y,.002f);
        }

        [Test]
        public void FinalExamRequiresFiberMirrorAndFog()
        {
            for(int i=0;i<3;i++)
            {
                var b=Painted(9);Assert.AreEqual(3,b.Stars);var w=b.World;
                if(i==0)w.Fibers.Clear();
                if(i==1)w.Silver.Clear();
                if(i==2)w.Fog.Clear();
                w.Trace();Assert.IsFalse(w.AllLit,"移除机制 "+i);
            }
        }

        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        [TestCase(5), TestCase(6), TestCase(7), TestCase(8), TestCase(9)]
        public void HintCapsEarnedStarsAndLeavesSandboxUnrated(int stage)
        {
            var original=Painted(stage);
            var hinted=FluidCraftStages.Create(stage);
            Assert.IsNotEmpty(FluidCraftStages.Ideas[stage]);
            Assert.AreNotEqual(FluidCraftStages.Briefs[stage],FluidCraftStages.Ideas[stage]);
            Assert.IsFalse(hinted.UsedHint);
            hinted.MarkHintUsed(); FluidCraftStages.Paint(stage,hinted); hinted.Step(2);
            Assert.AreEqual(stage!=0,hinted.UsedHint);
            Assert.AreEqual(original.Cleared,hinted.Cleared);
            Assert.AreEqual(System.Math.Min(original.Stars,2),hinted.Stars);
            Assert.AreEqual(original.Spent,hinted.Spent);
        }

        [Test] public void HintNeverRaisesOneStarForAnExpensiveSolution()
        {
            var b=FluidCraftStages.Create(4);
            b.MarkHintUsed();
            Assert.IsTrue(b.Draw(CraftTool.Quartz,new[]{new Vector2(-7,4),new Vector2(7,4)},.4f));
            FluidCraftStages.Paint(4,b); b.Step(2);
            Assert.IsTrue(b.Cleared); Assert.AreEqual(1,b.Stars);
        }

        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        [TestCase(5), TestCase(6), TestCase(7), TestCase(8), TestCase(9)]
        public void FixedTicksMatchTwoSecondReferenceReplay(int stage)
        {
            var idle=FluidCraftStages.Create(stage);idle.Step(2);Assert.IsFalse(idle.Cleared);
            var whole=Painted(stage);var split=FluidCraftStages.Create(stage);
            FluidCraftStages.Paint(stage,split);
            for(int i=0;i<120;i++)split.Step(FluidWorkbench.Tick);
            Assert.AreEqual(stage>0,whole.Cleared); Assert.AreEqual(whole.Cleared,split.Cleared);
            Assert.AreEqual(whole.Stars,split.Stars); Assert.Greater(split.RemainingInkRatio,0);
            CollectionAssert.AreEqual(whole.World.Receivers.Select(t=>t.Power),split.World.Receivers.Select(t=>t.Power));
        }
    }
}
