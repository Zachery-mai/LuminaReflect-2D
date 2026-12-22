// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>检查经典与秘境共用 12 个关位。从空档走推荐路线，并独立验证每个可选秘境的手柄操作。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private IEnumerator VisitLayout(int slot,LevelLoader loader)
        {
            var sim=loader.Simulation;
            yield return null;
            Assert.AreEqual(slot,flow.CurrentLevel);
            Assert.AreEqual(PlayModeKind.Campaign,flow.ActiveMode);
            Assert.IsTrue(flow.Save.IsUnlocked(slot));
            StepSimulation(sim,50);
            Assert.IsFalse(sim.Rules.IsCleared);
            CheckBoard(loader);
            Debug.Log($"开始操作 {slot} {loader.Current.title}");
            if(flow.IsRift && slot==8)
            {
                Click("RiftHelp");
                yield return Preview("rift-guide");
                Click("关闭手册");
                Assert.IsFalse(sim.Rules.UsedHint);
                yield return null;
            }
            for(int k=0;k<loader.Inventory.Count;k++)
            {
                Click("Inv_"+k);
                yield return null;
            }
            foreach(var optic in sim.Optics.ToArray())
            {
                sim.Select(null);
                if (!optic.Pose.Near(optic.SolutionPose))
                    DragPose(optic,optic.SolutionPose);
            }
            sim.Select(null);
            for (int f=0;f<200 && sim.Receivers.Any(r=>!r.IsLit);f++) sim.Tick(.02f);
            Assert.IsTrue(sim.Receivers.All(r=>r.IsLit),loader.Current.title);
            Assert.IsFalse(sim.AnyHazardTriggered);
            if(flow.IsRift)
            {
                Time.timeScale=0;
                try
                {
                    yield return null;
                    CheckBoard(loader);
                    yield return Preview($"rift-{slot:00}");
                }
                finally {Time.timeScale=1;}
            }
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared,loader.Current.title);
            Debug.Log($"基础通关 {slot} {loader.Current.title} {sim.Backend} 手势 {flow.Report.Moves}/{flow.ReportPar} 反射 {flow.Report.ReflectionCount} 星级 {flow.Report.Stars}");
            Assert.AreEqual(3,flow.Report.Stars,loader.Current.title);
            Assert.AreEqual(3,flow.Save.GetStars(slot));
            Assert.IsTrue(flow.FirstLight);
            if(slot<12) Assert.IsTrue(flow.Save.IsUnlocked(slot+1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TestRiftLayout([Values(1,2,3,4,5,6,7,8,9,10,11,12)] int id)
        {
            flow.Save.DemoUnlock=true;
            flow.OpenAstral(id);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            loader.Simulation.Backend=TraceBackend.Analytical2D;
            yield return VisitLayout(id,loader);
        }

        [UnityTest]
        public IEnumerator MergedAllRifts()
        {
            Click("关卡选择");
            yield return null;
            Click("Rift 1");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            for(int id=1;id<=12;id++)
            {
                if(id>1) flow.OpenAstral(id);
                Assert.IsTrue(flow.IsRift);
                yield return VisitLayout(id,loader);
                Assert.AreEqual(0,flow.Save.LayoutStars(id,false));
                Assert.AreEqual(id,VoyageMapUI.Restored(flow.Save));
            }
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            yield return Preview("rift-complete");
        }

        /// <summary>同一关两套布局只计一次复苏，下一关直接沿推荐顺序前进。</summary>
        [UnityTest]
        public IEnumerator PairedClearIsOptional()
        {
            Click("开始游戏");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            yield return VisitLayout(1,loader);
            Click("重玩");
            yield return null;
            Click("SwitchLayout");
            yield return null;
            Click("EnterRift");
            yield return null;
            Assert.IsTrue(flow.IsRift);
            var sim=loader.Simulation;
            foreach(var optic in sim.Optics)
            {
                sim.Select(null);
                if (!optic.Pose.Near(optic.SolutionPose)) DragPose(optic,optic.SolutionPose);
            }
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.IsFalse(flow.FirstLight);
            Assert.AreEqual(1,VoyageMapUI.Restored(flow.Save));
            yield return null;
            Click("下一关");
            yield return null;
            Assert.AreEqual(2,flow.CurrentLevel);
            Assert.IsFalse(flow.IsRift);
        }

        [UnityTest]
        public IEnumerator MergedAllModes()
        {
            Click("开始游戏");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            for(int i=1;i<=12;i++)
            {
                Assert.IsFalse(flow.Save.DemoUnlock);
                Assert.AreEqual(CampaignLayout.RecommendRift(i),flow.IsRift);
                yield return VisitLayout(i,loader);
                Assert.AreEqual(i,VoyageMapUI.Restored(flow.Save));
                if (i<12) Click("下一关");
            }
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            yield return Preview("merged-campaign");
            Click("返回主菜单");
            yield return null;
            yield return Preview("home-station");
            yield return TrialPlaythrough();
            Assert.AreEqual(18,VoyageMapUI.Restored(flow.Save));
            flow.OpenMainMenu();
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            Click("星穹远征");
            yield return null;
            Click("进入远征");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            loader=Object.FindFirstObjectByType<LevelLoader>();
            for(int i=1;i<=8;i++)
            {
                Assert.IsFalse(flow.Save.DemoUnlock);
                yield return FinishVoyage(i,loader,false);
                Assert.AreEqual(i+18,VoyageMapUI.Restored(flow.Save));
                if (i<8) { Click("下一关"); yield return null; }
            }
            yield return Preview("revived-finale");
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            yield return Preview("revived-map");
            Click("观测星系");
            yield return Preview("revived-universe");
            Click("Milestone1");
            yield return Preview("revived-first-star");
            Click("Milestone8");
            Click("离开远征");
            yield return Preview("revived-home");
            Assert.AreEqual(26,VoyageMapUI.Restored(new SaveSystem(System.IO.Path.Combine(directory,"save.json"))));
        }
    }
}
