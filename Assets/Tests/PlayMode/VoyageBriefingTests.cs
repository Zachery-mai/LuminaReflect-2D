// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lumina.Tests.PlayMode
{
    /// <summary>逐步点击八个演练，核验暂停、重看、跳过、提前操作和画幅适配。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private static IEnumerator SkipBriefing()
        {
            Assert.IsTrue(GameObject.Find("Voyage briefing"));
            Assert.AreEqual(0f,Time.timeScale);
            Click("BriefSkip");
            yield return null;
            Assert.IsFalse(GameObject.Find("Voyage briefing"));
            Assert.Greater(Time.timeScale,0f);
        }

        [UnityTest]
        public IEnumerator VoyageBriefingsTeachAllStagesWithoutChangingMission()
        {
            flow.Save.DemoUnlock=true;
            int[] steps={2,2,3,3,2,2,3,2};
            for(int id=1;id<=VoyageCatalog.Count;id++)
            {
                flow.OpenVoyage(id);
                yield return WaitForScene(GameFlowManager.GameplayScene);
                var loader=Object.FindFirstObjectByType<LevelLoader>();
                var sim=loader.Simulation;
                var input=loader.GetComponent<OpticalInputController>();
                var canvas=ButtonNamed("BriefSkip").GetComponentInParent<Canvas>();
                Assert.IsFalse(input.enabled);
                Assert.IsFalse(ButtonNamed("操作指南").IsInteractable());
                var initial=loader.Voyage.Status;
                for(int step=0;step<steps[id-1];step++)
                {
                    Canvas.ForceUpdateCanvases();
                    CheckRenderedText(canvas,$"演练 {id}-{step}");
                    if (step==0) yield return Preview($"brief-{id:00}");
                    bool timed=(id==7 && step==2) || (id==8 && step==1);
                    if (timed)
                    {
                        Click("BriefAction");
                        Assert.IsTrue(GameObject.Find("BriefAction"),"时机未到，不应完成演练");
                        yield return new WaitForSecondsRealtime(1.7f);
                        yield return Preview($"brief-ring-{id:00}");
                    }
                    else if (step==1) yield return Preview($"brief-step-{id:00}");
                    if (id==1 && step==1 || id==2 && step==0) Click("BriefTarget");
                    else Click("BriefAction");
                    yield return null;
                }
                Assert.IsFalse(GameObject.Find("BriefAction"));
                Assert.AreEqual(id==8 ? "手动出战" : "开始航段",ButtonNamed("BriefSkip").GetComponentInChildren<Text>().text);
                yield return Preview($"brief-clear-{id:00}");
                if (id==7)
                {
                    Click("BriefRetry");
                    yield return null;
                    Click("BriefAction");
                    yield return null;
                    Click("BriefShield");
                    Assert.IsFalse(GameObject.Find("BriefAction"));
                    yield return Preview("brief-shield",1440);
                }
                Assert.AreEqual(initial,loader.Voyage.Status);
                Assert.AreEqual(0,sim.History.MoveCount);
                Assert.IsFalse(sim.Rules.UsedHint || sim.Rules.IsCleared || loader.Voyage.Hunt.Collected);
                yield return SkipBriefing();
                Assert.IsTrue(input.enabled);
                Click("操作指南");
                yield return null;
                Assert.AreEqual("返回关卡",ButtonNamed("BriefSkip").GetComponentInChildren<Text>().text);
                if(id==6) yield return Preview("brief-wide",2520);
                yield return SkipBriefing();
                Click("重置   R");
                yield return null;
                Assert.IsFalse(GameObject.Find("Voyage briefing"));
                Assert.IsTrue(input.enabled);
                CheckBoard(loader);
            }
        }

        [UnityTest]
        public IEnumerator VoyageBriefingPausesMidFlight()
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(7);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            ConfigureSolution(sim);
            Click("Voyage0");
            StepSimulation(sim,100);
            Assert.IsTrue(mission.InStorm);
            var state=mission.Status;
            Click("操作指南");
            yield return new WaitForSecondsRealtime(1.25f);
            Assert.AreEqual(state,mission.Status);
            Assert.IsTrue(mission.SkillReady);
            Assert.IsFalse(mission.Returning);
            yield return SkipBriefing();
            Assert.AreSame(mission,loader.Voyage);
            Assert.AreEqual("悬停",mission.Primary);
        }
    }
}
