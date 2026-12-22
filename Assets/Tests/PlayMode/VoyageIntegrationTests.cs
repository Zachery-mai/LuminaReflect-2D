// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.IO;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>每段从真实入口开始，通过按钮、滑轨和旋转手柄验证任务规则。连续通关不启用演示解锁。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest] public IEnumerator Voyage01() => SingleVoyage(1);
        [UnityTest] public IEnumerator Voyage02() => SingleVoyage(2);
        [UnityTest] public IEnumerator Voyage03() => SingleVoyage(3);
        [UnityTest] public IEnumerator Voyage04() => SingleVoyage(4);
        [UnityTest] public IEnumerator Voyage05() => SingleVoyage(5);
        [UnityTest] public IEnumerator Voyage06() => SingleVoyage(6);
        [UnityTest] public IEnumerator Voyage07() => SingleVoyage(7);
        [UnityTest] public IEnumerator Voyage08() => SingleVoyage(8);

        private IEnumerator SingleVoyage(int index)
        {
            flow.Save.DemoUnlock=true;
            Click("星穹远征");
            yield return null;
            Click("VoyageNode"+index);
            yield return null;
            Click("进入远征");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            loader.Simulation.Backend=TraceBackend.Analytical2D;
            yield return FinishVoyage(index,loader,true);
        }

        private IEnumerator FinishVoyage(int index,LevelLoader loader,bool restart)
        {
            yield return SkipBriefing();
            var sim=loader.Simulation;
            Assert.IsNotNull(loader.Voyage);
            Assert.AreEqual(500+index,loader.Current.id);
            StepSimulation(sim,60);
            yield return null;
            Assert.IsFalse(sim.Rules.IsCleared);
            Assert.IsFalse(sim.AnyHazardTriggered,"远征 "+index+" 开局过载 "+string.Join(" ",sim.LastResult.Segments.Select(x=>x.HitSurfaceId)));
            CheckBoard(loader);
            if(restart)
            {
                Click("幽灵提示");
                Assert.IsTrue(sim.Rules.UsedHint);
                Click("幽灵提示");
                Click("暂停   Esc");
                yield return null;
                Click("继续游戏");
                Click("重置   R");
                yield return null;
                Assert.IsFalse(sim.Rules.UsedHint || sim.Rules.IsCleared);
                Assert.AreEqual(0,sim.History.MoveCount);
                Assert.AreSame(loader.Voyage,sim.Mission);
                yield return Preview($"voyage-{index:00}-start");
                if(index==6) yield return Preview("voyage-fold-4x3",1440);
                if(index==8) yield return Preview("voyage-final-wide",2520);
            }
            if(index<=2) yield return FlySurvey(index,loader);
            else if(index<=6) yield return FlyEcho(index,loader);
            else yield return FlyClimax(index,loader);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.IsTrue(sim.Receivers.All(r=>r.IsCharged));
            Assert.IsFalse(sim.AnyHazardTriggered || sim.LastResult.Stats.WasTruncated);
            Assert.AreEqual(3,flow.Save.VoyageStars(index));
            Assert.AreEqual(3,flow.Save.VoyageBadges(index));
            Assert.IsTrue(flow.FirstLight);
            Debug.Log($"远征通关 {index} {loader.Current.title} {sim.Backend} 手势 {sim.History.MoveCount}/{loader.Current.parMoves} 反射 {flow.Report.ReflectionCount} 用时 {flow.Report.ElapsedSeconds:F2}");
            yield return null;
        }
        private IEnumerator FlySurvey(int index,LevelLoader loader)
        {
            var sim=loader.Simulation;
            var survey=(VoyageSurvey)loader.Voyage;
            void Point(int id,float deg)
            {
                var optic=sim.Optics.Single(o=>o.OpticId==id);
                DragPose(optic,new OpticPose(optic.Pose.Position,deg));
                sim.Tick(.02f);
                sim.Select(null);
            }
            if(index==1)
            {
                Click("Voyage0");
                StepSimulation(sim,22);
                Point(10,135);
                StepSimulation(sim,18);
                Assert.AreEqual(1,survey.Found);
                yield return Preview("voyage-01-beacon");
                Point(10,45);
                Point(11,-135);
            }
            else
            {
                Click("Voyage0");
                Assert.AreEqual(0,survey.Found);
                Click("Voyage1");
                int recorded=0;
                foreach(float a in new[]{30f,155f,15f,170f})
                {
                    Point(10,a);
                    Assert.IsTrue(survey.OnStar,"星点 "+recorded);
                    Click("Voyage0");
                    Assert.AreEqual(++recorded,survey.Found);
                    sim.Tick(.02f);
                    Assert.IsFalse(sim.Rules.IsCleared);
                    if(recorded==3) yield return Preview("voyage-02-pattern");
                }
                Point(10,5);
            }
            Time.timeScale=0;
            try
            {
                yield return null;
                CheckBoard(loader);
                yield return Preview($"voyage-{index:00}-lit");
            }
            finally {Time.timeScale=1;}
            StepSimulation(sim);
        }

        [UnityTest]
        public IEnumerator VoyageJourney()
        {
            yield return Preview("home-dormant");
            Click("星穹远征");
            yield return null;
            Click("VoyageNode8");
            Assert.IsFalse(ButtonNamed("进入远征").interactable);
            Click("VoyageNode1");
            yield return Preview("voyage-map-first");
            Click("进入远征");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            for(int i=1;i<=VoyageCatalog.Count;i++)
            {
                Assert.IsFalse(flow.Save.DemoUnlock);
                Assert.IsTrue(flow.Save.VoyageOpen(i));
                Assert.IsFalse(flow.Save.VoyageOpen(i+1));
                yield return FinishVoyage(i,loader,false);
                Assert.AreEqual(i,VoyageMapUI.Restored(flow.Save));
                if(i<8) { Click("下一关"); yield return null; }
            }
            yield return Preview("voyage-finale");
            Click("光路回放");
            yield return null;
            Click("结束回放");
            yield return null;
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            yield return Preview("voyage-map-complete");
            Click("观测星系");
            yield return Preview("observatory-clouds");
            Click("离开远征");
            yield return Preview("home-clouds");
            var save=new SaveSystem(Path.Combine(directory,"save.json"));
            Assert.AreEqual(8,VoyageMapUI.Restored(save));
        }
    }
}
