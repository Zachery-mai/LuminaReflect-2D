// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>真实点击远征技能并操作镜面，验证自动封存、冻结从镜和上下翻折的替代通关路线。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest] public IEnumerator VoyageSkillSingleEcho() => AutoSealRoute(3);
        [UnityTest] public IEnumerator VoyageSkillDoubleEcho() => AutoSealRoute(4);

        private IEnumerator AutoSealRoute(int index)
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(index);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var echo=(VoyageEcho)loader.Voyage;
            var input=sim.GetComponent<OpticalInputController>();
            var handle=sim.GetComponent<RotationHandleGizmo>();
            var main=sim.Optics.Single(o=>o.OpticId==10);

            Click("VoyageSkill");
            if (index==3)
            {
                yield return FrozenMoment("skill-echo-auto");
                DragPose(main,new OpticPose(main.Pose.Position,45));
                Assert.AreEqual(1,echo.Copies);
                yield return null;
                Click("Voyage1");
                StepSimulation(sim,10);
                Assert.AreEqual(0,echo.Copies,"撤回时不能因为主镜仍对准开关而立即封回");
                Click("VoyageSkill");
                sim.Tick(.02f);
                Assert.AreEqual(1,echo.Copies);
                DragPose(main,main.SolutionPose);
            }
            else
            {
                input.BeginGesture(main.Pose.Position);
                input.EndGesture(true);
                input.BeginGesture(handle.HandlePosition(main));
                void Sweep(float angle)
                {
                    var a=angle*Mathf.Deg2Rad;
                    input.DragTo(main.Pose.Position+handle.Radius(main)*new Vector2(Mathf.Cos(a),Mathf.Sin(a)));
                    sim.Tick(.02f);
                    Assert.IsTrue(input.HasGesture);
                }
                Sweep(30);
                Assert.AreEqual(0,echo.Copies,"两帧间跨过开关不算命中");
                Sweep(60);
                StepSimulation(sim,22);
                Assert.AreEqual(1,echo.Hunt.Completed);
                Sweep(45);
                Assert.AreEqual(1,echo.Copies);
                Sweep(30);
                StepSimulation(sim,22);
                Assert.IsTrue(echo.Hunt.Collected,"自动封存期间仍可依次照亮两颗晶体");
                Sweep(95);
                Assert.AreEqual(1,echo.Copies);
                Sweep(120);
                Assert.AreEqual(2,echo.Copies);
                Sweep(135);
                input.EndGesture(true);
                Assert.AreEqual(1,sim.History.MoveCount,"连续录制两段只算一次拖动");
            }
            Assert.IsFalse(echo.SkillReady);
            sim.Select(null);
            StepSimulation(sim,90);
            Assert.IsTrue(sim.Gates.All(g=>g.RequestedOpen));
            Assert.IsFalse(sim.Rules.IsCleared,"封存后仍需玩家布置主光路");
            if (index==4) yield return FrozenMoment("skill-echo");
            ConfigureSolution(sim);
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
        }

        [UnityTest]
        public IEnumerator VoyageSkillTwins()
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(5);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var echo=(VoyageEcho)loader.Voyage;
            var main=sim.Optics.Single(o=>o.OpticId==10);
            var rail=sim.Optics.Single(o=>o.OpticId==11);
            var right=sim.Surfaces.Single(o=>o.SurfaceId==20).transform;
            var left=sim.Surfaces.Single(o=>o.SurfaceId==21).transform;
            // 平行联动时先布置两块从镜。轨道镜比参考位置高 0.67，左上镜恰好与虫洞同高。
            DragPose(main,new OpticPose(main.Pose.Position,-45));
            DragPose(rail,new OpticPose(rail.SolutionPose.Position+Vector2.up*.67f,-135));
            Click("VoyageSkill");
            var saved=left.position;
            DragPose(main,main.SolutionPose);
            DragPose(rail,rail.SolutionPose);
            Assert.AreEqual(saved,left.position);
            Assert.AreEqual(225,left.eulerAngles.z,.01f);
            Assert.AreEqual(315,right.eulerAngles.z,.01f);
            Assert.IsFalse(echo.Reversed,"全程采用平行模式");
            sim.Select(null);
            ConfigureSolution(sim);
            Assert.IsTrue(sim.Receivers.All(r=>r.IsLit));
            yield return FrozenMoment("skill-twins");
            Click("VoyageSkill");
            Assert.AreEqual(45,right.eulerAngles.z,.01f,"恢复后从镜要跟随主镜");
            DragPose(main,new OpticPose(main.Pose.Position,-45));
            DragPose(rail,new OpticPose(rail.SolutionPose.Position+Vector2.up*.67f,-135));
            Click("VoyageSkill");
            ConfigureSolution(sim);
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
        }

        [UnityTest]
        public IEnumerator VoyageSkillFold()
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(6);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var echo=(VoyageEcho)loader.Voyage;
            var wall=sim.Surfaces.Single(o=>o.SurfaceId==40).transform;
            var start=wall.position;
            Click("Voyage1");
            Assert.IsFalse(echo.SkillReady);
            StepSimulation(sim,27);
            yield return null;
            Click("VoyageSkill");
            Assert.IsFalse(echo.SkillReady);
            StepSimulation(sim,7);
            Assert.IsTrue(echo.Transforming);
            yield return FrozenMoment("skill-fold");
            StepSimulation(sim,20);
            Assert.IsTrue(echo.Reversed);
            Assert.AreEqual(start.y,wall.position.x,.001f);
            Assert.AreEqual(start.x,wall.position.y,.001f,"顺转后上下翻折应交换原坐标的两个分量");
            ConfigureSolution(sim);
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
        }
    }
}
