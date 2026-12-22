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
    /// <summary>从真实控制台启动一次性技能，检查光轨、装甲、星砂和通关各自的判定条件。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private IEnumerator OpenSkillStage(int stage)
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(stage);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
        }

        [UnityTest]
        public IEnumerator VoyageSkillJumpAndShield()
        {
            yield return OpenSkillStage(7);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            Assert.IsFalse(mission.SkillReady);
            mission.UseSkill();
            ConfigureSolution(sim);
            Assert.IsFalse(mission.SkillReady,"接通光轨后仍需启航");
            Click("Voyage0");
            StepSimulation(sim,100);
            Click("Voyage0");
            Assert.IsTrue(mission.InStorm && mission.SkillReady);
            yield return null;
            Click("VoyageSkill");
            StepSimulation(sim,6);
            Assert.AreEqual(1,mission.Gates);
            Assert.AreEqual("继续航行",mission.Primary,"跃迁应保留悬停状态");
            Assert.AreEqual("相位护盾",mission.Secondary);
            Assert.IsFalse(mission.InStorm || mission.SkillReady || mission.HasStardust || sim.Rules.IsCleared);
            yield return FrozenMoment("skill-jump");
            mission.UseSkill();
            Click("Voyage0");
            StepSimulation(sim,125);
            Assert.IsTrue(mission.PrecisionWindow,"第二道环仍可精准开盾");
            Click("Voyage1");
            StepSimulation(sim,330);
            Assert.AreEqual(2,mission.Gates);
            Assert.IsTrue(mission.Arrived && sim.Rules.IsCleared);
            Assert.IsTrue(flow.Save.HasStardust(7));
            Assert.AreEqual(3,flow.Save.VoyageStars(7));
        }

        [UnityTest]
        public IEnumerator VoyageSkillJumpPreservesShieldAcrossStorms()
        {
            yield return OpenSkillStage(7);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            ConfigureSolution(sim);
            Click("Voyage0");
            StepSimulation(sim,146);
            Assert.IsTrue(mission.PrecisionWindow);
            Click("Voyage1");
            Click("VoyageSkill");
            sim.Tick(.02f);
            Assert.AreEqual(1,mission.Gates);
            Assert.IsTrue(mission.InStorm,"跃迁落点位于第二场风暴的预警区内");
            Assert.AreEqual("收起护盾",mission.Secondary,"跃过红环不会消耗已开启的护盾");
            Assert.IsFalse(mission.HasStardust,"跃迁绕过红环不能代替护盾穿环");
            StepSimulation(sim,360);
            Assert.IsTrue(sim.Rules.IsCleared && mission.Arrived);
            Assert.IsFalse(flow.Save.HasStardust(7),"精准开盾的时机不能带入下一道环");
        }

        [UnityTest]
        public IEnumerator VoyageSkillJumpNeedsAnActivePathAndCorrectTiming()
        {
            yield return OpenSkillStage(7);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            ConfigureSolution(sim);
            Click("Voyage0");
            StepSimulation(sim,100);
            mission.UseSkill();
            var mirror=sim.Optics.Single(o=>o.OpticId==10);
            SetPose(mirror,mirror.InitialPose);
            sim.Tick(.02f);
            Assert.IsFalse(mission.Linked || mission.Arrived);
            Assert.AreEqual(0,mission.Gates,"断线时不能沿上一帧的航线跃迁");
            ConfigureSolution(sim);
            Click("Voyage0");
            Assert.IsTrue(mission.SkillReady,"未执行的跃迁不扣次数");
            Click("VoyageSkill");
            StepSimulation(sim,100);
            Assert.IsTrue(mission.Returning,"过早跃迁无法越过第一道红环");
            Assert.IsFalse(mission.HasStardust || sim.Rules.IsCleared);
            Click("Voyage0");
            Assert.IsFalse(mission.SkillReady,"返航不能刷新跃迁次数");
        }

        /// <summary>逐次操作当前阶段的镜面手柄，实际追踪结果决定锁定是否成立。</summary>
        private static void AimCounter(LaserSimulationManager sim,VoyageClimax mission,params int[] ids)
        {
            foreach (int id in ids)
            {
                var mirror=sim.Optics.Single(o=>o.OpticId==id);
                DragPose(mirror,mission.Guide(mirror));
            }
            sim.Select(null);
            sim.Tick(.02f);
            Assert.IsTrue(mission.Linked);
        }

        [UnityTest]
        public IEnumerator VoyageSkillCounterAndManualFinish()
        {
            yield return OpenSkillStage(8);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            Assert.IsFalse(mission.SkillReady);
            mission.UseSkill();
            AimCounter(sim,mission,10,11);
            Click("Voyage0");
            yield return null;
            Click("VoyageSkill");
            StepSimulation(sim,210);
            Assert.AreEqual(0,mission.Hits,"预备反击应遵守减速后的蓄力时钟");
            Assert.IsFalse(mission.SkillReady || mission.PrecisionWindow);
            yield return FrozenMoment("skill-counter");
            Click("Voyage0");
            StepSimulation(sim,140);
            Assert.AreEqual(1,mission.Hits);
            Assert.IsFalse(mission.HasStardust || sim.Rules.IsCleared,"自动反击不能代替完美反击或直接通关");
            yield return null;
            AimCounter(sim,mission,13,14,15);
            Assert.IsFalse(mission.SkillReady);
            mission.UseSkill();
            for (int i=0;i<200 && !mission.Exposed;i++) sim.Tick(.02f);
            Assert.AreEqual(1,mission.Hits,"不能连续自动击破两层装甲");
            Assert.IsTrue(mission.PrecisionWindow);
            Click("Voyage1");
            sim.Tick(.02f);
            Assert.AreEqual(2,mission.Hits);
            Assert.IsTrue(mission.HasStardust);
            AimCounter(sim,mission,10,15,16);
            for (int i=0;i<160 && !mission.Exposed;i++) sim.Tick(.02f);
            Click("Voyage1");
            StepSimulation(sim,70);
            Assert.AreEqual(3,mission.Hits);
            Assert.IsTrue(sim.Rules.IsCleared && flow.Save.HasStardust(8));
            Assert.AreEqual(3,flow.Save.VoyageStars(8));
        }

        [UnityTest]
        public IEnumerator VoyageSkillCounterLosesLock()
        {
            yield return OpenSkillStage(8);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            AimCounter(sim,mission,10,11);
            yield return null;
            Click("VoyageSkill");
            var mirror=sim.Optics.Single(o=>o.OpticId==10);
            DragPose(mirror,mirror.InitialPose);
            Assert.IsFalse(mission.Linked);
            AimCounter(sim,mission,10);
            Assert.IsFalse(mission.SkillReady);
            StepSimulation(sim,220);
            Assert.IsTrue(mission.Exposed);
            Assert.AreEqual(0,mission.Hits,"失去锁定后再接通也不能自动击破装甲");
            Assert.IsFalse(mission.HasStardust || sim.Rules.IsCleared);
        }
    }
}
