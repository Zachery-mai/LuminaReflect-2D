// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.IO;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从首页出发，经真实界面、光学元件和任务按钮逐课通关，检查独立成绩、续玩及跨场景导航。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private SaveSystem ReloadPractice() => new SaveSystem(Path.Combine(directory,"save.json"));

        private void CheckCampaignClean()
        {
            for(int i=1;i<=LevelCatalog.Count;i++) Assert.AreEqual(0,flow.Save.GetStars(i));
            for(int i=1;i<=TrialCatalog.Count;i++) Assert.AreEqual(0,flow.Save.TrialStars(i));
            for(int i=1;i<=VoyageCatalog.Count;i++) Assert.AreEqual(0,flow.Save.VoyageStars(i));
            Assert.AreEqual(0,flow.Save.StardustCount);
            Assert.IsFalse(flow.Save.IsUnlocked(2));
        }

        [UnityTest]
        public IEnumerator TrainingCompleteAllLessons()
        {
            Click("新手训练营");
            yield return null;
            yield return Preview("academy");
            Assert.AreEqual(1,flow.Save.NextLesson);
            Click("LessonContinue");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            for(int i=1;i<=TutorialAcademyCatalog.Count;i++)
            {
                yield return null;
                Assert.AreEqual(i,flow.CurrentSubIndex);
                StepSimulation(sim,80);
                Assert.IsFalse(sim.Rules.IsCleared);
                CheckBoard(loader);
                Click("ModeBook");
                yield return null;
                Assert.AreEqual(0,Time.timeScale);
                if (i==6) yield return Preview("academy-progress",1440);
                Click("关闭课程");
                yield return null;
                Assert.AreEqual(1,Time.timeScale);
                if (i>=8)
                {
                    Click("操作指南");
                    yield return null;
                    for (int step=0;step<(i==8 ? 2 : 3);step++) { Click("BriefAction"); yield return null; }
                    yield return Preview($"academy-guide-{i}");
                    Click("BriefSkip");
                    yield return null;
                    Assert.AreEqual(0,sim.History.MoveCount);
                    Assert.IsFalse(sim.Rules.UsedHint);
                }
                if (i<=7)
                {
                    if (i==4) Click("Route 1");
                    if (i==6)
                    {
                        Click("Inv_0");
                        yield return null;
                        Assert.IsTrue(loader.Inventory[0].IsPlaced);
                        yield return Preview("academy-amplifier");
                    }
                    foreach(var o in sim.Optics)
                    {
                        var pose=i==4 ? loader.Current.routes[1].Pose(o.OpticId,o.SolutionPose) : o.SolutionPose;
                        if (!o.Pose.Near(pose)) DragPose(o,pose);
                    }
                    if (i==7)
                    {
                        StepSimulation(sim,80);
                        Assert.IsFalse(sim.Rules.IsCleared);
                        Assert.IsTrue(sim.Challenge.Hidden);
                        Click("发射脉冲");
                        StepSimulation(sim,82);
                        yield return FrozenMoment("academy-pulse");
                    }
                }
                else if (i==8)
                {
                    var input=loader.GetComponent<OpticalInputController>();
                    var camera=input.WorldCamera ? input.WorldCamera : Camera.main;
                    for(int star=1;star<=5;star++)
                    {
                        Vector2 point=camera.WorldToScreenPoint(GameObject.Find("Survey star "+star).transform.position);
                        Assert.IsFalse(input.PointerBlocked(point));
                        input.ProcessInput(new OpticalInputFrame{HasMouse=true,MousePosition=point,LeftDown=true,LeftHeld=true});
                        input.ProcessInput(new OpticalInputFrame{HasMouse=true,MousePosition=point,LeftUp=true});
                        sim.Tick(.02f);
                        if (star<5) Click("Voyage0");
                        if (star==4) yield return FrozenMoment("academy-stars");
                    }
                }
                else
                {
                    var main=sim.Optics.Single(o=>o.OpticId==10);
                    DragPose(main,new OpticPose(main.Pose.Position,45));
                    sim.Tick(.02f);
                    Assert.IsTrue(sim.IsSwitchActive(60));
                    Click("Voyage0");
                    StepSimulation(sim,37);
                    DragPose(main,new OpticPose(main.Pose.Position,135));
                    StepSimulation(sim,29);
                    yield return FrozenMoment("academy-echo");
                }
                StepSimulation(sim);
                Assert.IsTrue(sim.Rules.IsCleared,loader.Current.title);
                Assert.AreEqual(i,flow.Save.LessonsCompleted);
                Assert.AreEqual(3,flow.Save.LessonStars(i),loader.Current.title);
                if (i==4) Assert.AreEqual(1,flow.CompletedRoute.Value.Index);
                yield return null;
                if (i<9) Click("下一关");
            }
            yield return Preview("academy-finish");
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            yield return Preview("academy-complete");
            Assert.AreEqual(TutorialAcademyCatalog.Count,ReloadPractice().LessonsCompleted);
            CheckCampaignClean();
            Click("Lesson4");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            loader=Object.FindFirstObjectByType<LevelLoader>();
            sim=loader.Simulation;
            ConfigureSolution(sim);
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(0,flow.CompletedRoute.Value.Index);
            CheckCampaignClean();
        }

        [UnityTest]
        public IEnumerator EndlessChallengeCodeAndResume()
        {
            Click("无尽挑战");
            yield return null;
            foreach(char c in "000000") Click("Code"+c);
            Assert.IsFalse(ButtonNamed("ChallengeStart").interactable);
            Click("Code清空");
            foreach(char c in "0192") Click("Code"+c);
            Click("Code退格");
            foreach(char c in "731") Click("Code"+c);
            yield return Preview("endless-code");
            Click("ChallengeStart");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            Assert.AreEqual(19731,flow.EndlessSeed);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var initial=JsonUtility.ToJson(loader.Current);
            ConfigureSolution(sim);
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(1,flow.EndlessStreak);
            yield return null;
            yield return Preview("endless-report");
            Click("下一关");
            yield return null;
            var next=JsonUtility.ToJson(loader.Current);
            Assert.AreEqual(301,loader.Current.id);
            Assert.AreNotEqual(initial,next);
            Click("ModeBook");
            yield return null;
            yield return Preview("endless-records",2520);
            Click("EndlessContinue");
            yield return null;
            Assert.AreEqual(next,JsonUtility.ToJson(loader.Current));
            Click("暂停   Esc");
            yield return null;
            Click("主菜单");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            flow.UseSave(ReloadPractice());
            Assert.AreEqual(19731,flow.EndlessSeed);
            Assert.AreEqual(1,flow.EndlessStreak);
            Click("无尽挑战");
            yield return null;
            yield return Preview("endless-resume");
            Click("EndlessContinue");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            loader=Object.FindFirstObjectByType<LevelLoader>();
            Assert.AreEqual(next,JsonUtility.ToJson(loader.Current));
            Click("ModeBook");
            yield return null;
            foreach(char c in "019731") Click("Code"+c);
            Click("ChallengeStart");
            yield return null;
            Assert.AreEqual(initial,JsonUtility.ToJson(loader.Current));
            Assert.AreEqual(0,flow.EndlessStreak);
            Assert.AreEqual(0,flow.Save.RunStars);
            Click("ModeBook");
            yield return null;
            Click("NextSeed");
            yield return null;
            Assert.AreNotEqual(19731,flow.EndlessSeed);
            Assert.AreEqual(1,ReloadPractice().BestStreak);
            CheckCampaignClean();
        }
    }
}
