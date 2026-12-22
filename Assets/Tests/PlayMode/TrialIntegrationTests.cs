// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.RenderingVFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>经真实移动、旋转和操作历史验证两条光路、机关时序与星核的四个阶段。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private static void StepSimulation(LaserSimulationManager sim, int frames = 220)
        {
            for (int i = 0; i < frames && !sim.Rules.IsCleared; i++) sim.Tick(.02f);
        }

        private static void SetPose(InteractableOptic optic, OpticPose pose)
        {
            var history = optic.Simulation.History;
            var start = optic.Pose;
            if (Vector2.Distance(start.Position,pose.Position) > .0001f)
            {
                optic.TryMoveTo(pose.Position);
                history.Record(optic,start);
                Assert.Less(Vector2.Distance(optic.Pose.Position,pose.Position),.001f,"无法移动元件 "+optic.OpticId);
            }
            start = optic.Pose;
            if (Mathf.Abs(Mathf.DeltaAngle(start.AngleDeg, pose.AngleDeg)) > .001f)
            {
                optic.TryRotateTo(pose.AngleDeg);
                history.Record(optic,start);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(optic.Pose.AngleDeg,pose.AngleDeg)),.001f,"无法旋转元件 "+optic.OpticId);
            }
        }

        private static void ConfigureSolution(LaserSimulationManager sim)
        {
            foreach (var optic in sim.Optics) SetPose(optic,optic.SolutionPose);
            sim.Tick(.02f);
        }

        /// <summary>走玩家拾取、拖拽、旋转环和松手记步的完整路径，避免直接改姿态掩盖无法选中或吸附的问题。</summary>
        internal static void DragPose(InteractableOptic optic, OpticPose pose)
        {
            var sim=optic.Simulation;
            var input=sim.GetComponent<OpticalInputController>();
            var handle=sim.GetComponent<RotationHandleGizmo>();
            input.BeginGesture(optic.Pose.Position);
            Assert.AreSame(optic,sim.Selected,"拾取元件 "+optic.OpticId);
            if (Vector2.Distance(optic.Pose.Position,pose.Position)>.0001f)
                input.DragTo(pose.Position);
            input.EndGesture(true);
            Assert.Less(Vector2.Distance(optic.Pose.Position,pose.Position),.001f,$"元件 {optic.OpticId} 到达 {optic.Pose.Position}，目标 {pose.Position}");
            if (Mathf.Abs(Mathf.DeltaAngle(optic.Pose.AngleDeg, pose.AngleDeg)) <= .001f) return;
            input.BeginGesture(handle.HandlePosition(optic));
            float angle=pose.AngleDeg*Mathf.Deg2Rad;
            bool fine=Mathf.Abs(Mathf.DeltaAngle(pose.AngleDeg,Mathf.Round(pose.AngleDeg/5f)*5f))>.001f;
            input.DragTo(pose.Position+handle.Radius(optic)*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)),fine);
            sim.Tick(.02f);
            input.EndGesture(true);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(optic.Pose.AngleDeg,pose.AngleDeg)),.001f,"手柄旋转 "+optic.OpticId);
        }

        [UnityTest]
        public IEnumerator TrialStarMaps()
        {
            yield return Preview("trial-home");
            Click("关卡选择");
            yield return null;
            Click("星图模式");
            yield return Preview("campaign-map");
            Click("返回主菜单");
            yield return null;
            Click("星穹试炼");
            yield return Preview("trial-map");
            Click("Trial 6");
            yield return Preview("trial-map-core");
            Click("进入试炼");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            Assert.IsTrue(flow.IsCore);
        }

        [UnityTest]
        public IEnumerator TrialRoutesAndRules() => VerifyTrialPaths(TraceBackend.Physics2D);

        [UnityTest]
        public IEnumerator TrialAnalyticalRoutes() => VerifyTrialPaths(TraceBackend.Analytical2D);

        private IEnumerator VerifyTrialPaths(TraceBackend backend)
        {
            flow.OpenTrial(1);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader = Object.FindFirstObjectByType<LevelLoader>();
            var sim = loader.Simulation;
            sim.Backend = backend;
            for (int n = 1; n <= TrialCatalog.Count; n++)
            {
                flow.OpenTrial(n);
                int phases = n == 6 ? TrialCatalog.BossPhases : 1;
                for (int stage = 1; stage <= phases; stage++)
                {
                    if (stage > 1) flow.AdvanceTrialPhase();
                    string label = $"S{n} 第{stage}阶段";
                    Assert.AreEqual(stage,flow.TrialPhase);
                    yield return null;
                    StepSimulation(sim);
                    CheckBoard(loader);
                    Assert.IsFalse(sim.Rules.IsCleared,label+" 初始误通关");
                    var challenge = sim.Challenge;
                    Assert.AreEqual(backend,sim.Backend);
                    if (n == 2)
                    {
                        var master = sim.Optics.First(o=>o.OpticId==10);
                        SetPose(master,master.SolutionPose);
                        sim.Tick(.02f);
                        Assert.AreEqual(-challenge.MasterAngle,challenge.SlaveAngle,.001f);
                        Assert.IsTrue(sim.History.Undo());
                        sim.Tick(.02f);
                        Assert.AreEqual(-20f,challenge.SlaveAngle,.001f);
                    }
                    if (n == 1)
                    {
                        SetPose(sim.Optics[0],TrialCatalog.ShortRoute);
                        StepSimulation(sim);
                        Assert.IsTrue(sim.Rules.IsCleared,"四反射参考解");
                        Assert.AreEqual(2,flow.Save.TrialBadges(1));
                        loader.ResetLevel();
                    }
                    if (n == 3)
                    {
                        ConfigureSolution(sim);
                        StepSimulation(sim);
                        Assert.IsFalse(sim.Rules.IsCleared,"跳过锁存机关不应通关");
                        loader.ResetLevel();
                        var key = sim.Optics.First(o => o.OpticId == TrialCatalog.KeyMirrorId);
                        SetPose(key,TrialCatalog.KeyPose);
                        StepSimulation(sim,35);
                        Assert.IsTrue(challenge.KeyActive);
                        Assert.IsTrue(sim.History.Undo());
                        sim.Tick(.02f);
                        Assert.IsFalse(challenge.KeyActive);
                        Assert.IsTrue(sim.History.Redo());
                        StepSimulation(sim,35);
                        Assert.IsTrue(challenge.KeyActive);
                    }
                    if (n == 5)
                    {
                        var lower = sim.Optics.First(o=>o.OpticId==13);
                        SetPose(lower,lower.SolutionPose);
                        StepSimulation(sim);
                        Assert.IsTrue(challenge.BothHit);
                        Assert.Greater(challenge.Difference,OpticalChallenge.MaxDifference);
                        Assert.IsFalse(sim.Rules.IsCleared,"同时命中但不同步");
                    }
                    ConfigureSolution(sim);
                    if (n == 4)
                    {
                        StepSimulation(sim);
                        Assert.IsTrue(challenge.Hidden);
                        Assert.IsFalse(sim.Rules.IsCleared,"未发射不应通关");
                        Assert.IsTrue(challenge.Fire());
                    }
                    StepSimulation(sim);
                    Assert.IsTrue(sim.Rules.IsCleared,label + " 未通关 " + string.Join(" / ",
                        sim.Receivers.Select(t=>t.LastHitColor+" "+t.LastHitEnergy)) + " 路程 " + challenge.PathA + " / " + challenge.PathB);
                    Assert.AreEqual(3,sim.Rules.LastClear.Value.Stars,label+" 步数目标");
                    Assert.AreEqual(stage==phases ? 3 : 0,flow.Save.TrialStars(n),label);
                    loader.GetComponent<VictoryPanelUI>().EndReplay();
                }
                Assert.AreEqual(3,flow.Save.TrialBadges(n),"可获取两枚徽章 S"+n);
            }
            flow.OpenTrialMap();
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            if (backend==TraceBackend.Physics2D) yield return Preview("trial-map-complete");
            var restored=new SaveSystem(System.IO.Path.Combine(directory,"save.json"));
            for (int i=1;i<=6;i++) Assert.AreEqual(3,restored.TrialBadges(i));
            Assert.IsFalse(restored.HasProgress,"试炼不应更改基础存档");
        }

        [UnityTest]
        public IEnumerator TrialMissResetAndReplay()
        {
            flow.OpenTrial(4);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var input=loader.GetComponent<OpticalInputController>();
            var victory=loader.GetComponent<VictoryPanelUI>();
            var renderer=loader.GetComponent<LaserBeamRenderer>();
            Click("幽灵提示");
            Click("发射脉冲");
            StepSimulation(sim);
            Assert.AreEqual(1,sim.Challenge.Shots);
            Assert.IsFalse(sim.Challenge.Hidden);
            Assert.IsFalse(sim.Rules.IsCleared);
            input.ProcessInput(new OpticalInputFrame {R=true});
            yield return null;
            Assert.AreEqual(0,sim.Challenge.Shots);
            Assert.IsTrue(sim.Challenge.Hidden);
            Assert.AreEqual("思路提示",ButtonNamed("幽灵提示").GetComponentInChildren<UnityEngine.UI.Text>().text);
            Click("幽灵提示");
            Click("发射脉冲");
            StepSimulation(sim);
            ConfigureSolution(sim);
            Assert.IsTrue(sim.Challenge.Hidden);
            Assert.IsTrue(sim.Challenge.Fire());
            StepSimulation(sim);
            Assert.AreEqual(2,sim.Challenge.Shots);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(0,flow.Save.TrialBadges(4),"多次试射或使用提示不应获得相应星徽");
            Assert.IsTrue(victory.Watching && !input.enabled);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.Greater(renderer.ReplayProgress,0f);
            Click("暂停回放");
            float paused = renderer.ReplayProgress;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(paused,renderer.ReplayProgress);
            Click("暂停回放");
            yield return new WaitForSecondsRealtime(3.2f);
            yield return null;
            Assert.IsTrue(!victory.Watching && victory.IsOpen && !input.enabled);
            Click("重玩");
            yield return null;
            Assert.IsTrue(input.enabled && sim.Challenge.Hidden);
        }

        [UnityTest]
        public IEnumerator TrialPlaythrough()
        {
            Click("星穹试炼");
            yield return null;
            Click("Trial 1");
            yield return null;
            Click("进入试炼");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var victory=loader.GetComponent<VictoryPanelUI>();
            for(int index=1;index<=6;index++)
            {
                for(int phase=1;phase<=(index==6?4:1);phase++)
                {
                    yield return null;
                    Assert.AreEqual(index,flow.CurrentSubIndex);
                    Assert.AreEqual(phase,flow.TrialPhase);
                    string name=index==6 ? "trial-6-"+phase : "trial-"+index;
                    CheckBoard(loader);
                    yield return Preview(name);
                    if (index==6 && phase==4)
                    {
                        yield return Preview("trial-6-narrow",1440);
                        yield return Preview("trial-6-wide",2520);
                    }
                    if(index==3)
                    {
                        DragPose(sim.Optics[0],TrialCatalog.KeyPose);
                        yield return new WaitForSecondsRealtime(.7f);
                        Assert.IsTrue(sim.Challenge.KeyActive);
                        yield return Preview("trial-latch");
                    }
                    if (index==4)
                    {
                        Assert.IsFalse(ButtonNamed("原理视图   Tab").IsInteractable());
                        loader.GetComponent<OpticalInputController>().ProcessInput(new OpticalInputFrame {Tab=true});
                        Assert.IsFalse(loader.GetComponent<CGMathOverlayRenderer>().IsVisible);
                    }
                    if(index==5)
                    {
                        DragPose(sim.Optics.Last(),sim.Optics.Last().SolutionPose);
                        sim.Tick(.02f);
                        yield return Preview("trial-out-of-sync");
                    }
                    foreach (var optic in sim.Optics) DragPose(optic,optic.SolutionPose);
                    sim.Tick(.02f);
                    Assert.LessOrEqual(sim.History.MoveCount,loader.Current.parMoves,name+" 拖动手柄超过三星目标");
                    if(index==4)
                    {
                        yield return null;
                        Click("发射脉冲");
                        yield return null;
                        yield return null;
                        Assert.IsTrue(sim.Challenge.InFlight);
                        yield return Preview("trial-shot");
                    }
                    if(index==5)
                    {
                        yield return new WaitForSecondsRealtime(1.2f);
                        yield return Preview("trial-sync");
                    }
                    // 实机流程等待游戏时钟推进，让脉冲、充能、侧栏读数及自动回放按正常帧序衔接。
                    float deadline=Time.realtimeSinceStartup+10f;
                    while (!victory.Watching && Time.realtimeSinceStartup<deadline) yield return null;
                    Assert.IsTrue(victory.Watching,name);
                    Assert.AreEqual(3,flow.Report.Stars,name);
                    yield return null;
                    if (index==6 || index==2 || index==5)
                    {
                        yield return new WaitForSecondsRealtime(1.65f);
                        yield return Preview(name+"-replay");
                        if (index==6 && phase==4)
                        {
                            var view = loader.GetComponent<LaserBeamRenderer>();
                            while (victory.Watching && view.ReplayProgress<.90f) yield return null;
                            Assert.AreEqual(6,view.ReplayReflections(out var hit,out var bounce));
                            Assert.AreEqual(hit.SegmentId,bounce.ParentSegmentId);
                            Click("暂停回放");
                            yield return Preview("trial-core-awake");
                        }
                    }
                    Click("结束回放");
                    yield return null;
                    Assert.IsFalse(victory.Watching);
                    Assert.IsTrue(victory.IsOpen);
                    if(index==1 || index==6) yield return Preview(name+"-result");
                    if(index==1)
                    {
                        Click("光路回放");
                        yield return null;
                        Assert.IsTrue(victory.Watching);
                        Click("结束回放");
                        yield return null;
                    }
                    if (index<6 || phase<4) Click("下一关");
                }
            }
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            Assert.IsTrue(ButtonNamed("进入试炼").interactable);
            yield return Preview("trial-progress");
        }
    }
}
