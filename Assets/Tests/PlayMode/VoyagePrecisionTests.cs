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
    /// <summary>用固定时间步和真实界面按钮检验星舰开盾与星核反击。截图期间冻结游戏时钟。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest]
        public IEnumerator VoyagePrecisionShield()
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(7);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            ConfigureSolution(sim);
            var mission=(VoyageClimax)loader.Voyage;
            Click("Voyage0");
            Click("Voyage1");
            StepSimulation(sim,181);
            Assert.AreEqual(1,mission.Gates);
            Assert.IsFalse(mission.HasStardust,"提前开盾只能安全通过");
            Click("重置   R");
            yield return null;
            ConfigureSolution(sim);
            mission=(VoyageClimax)loader.Voyage;
            Click("Voyage0");
            StepSimulation(sim,133);
            Assert.IsTrue(mission.PrecisionWindow);
            yield return FrozenMoment("voyage-07-precision");
            Click("Voyage1");
            Assert.IsFalse(mission.HasStardust,"必须真正穿过红环");
            StepSimulation(sim,56);
            Assert.AreEqual(1,mission.Gates);
            Assert.IsTrue(mission.HasStardust);
            yield return FrozenMoment("voyage-07-recharge");
            Assert.AreEqual("相位护盾",mission.Secondary);
            Click("Voyage1");
            StepSimulation(sim,450);
            Assert.AreEqual(2,mission.Gates,"回充的护盾应能抵挡第二次风暴");
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(3,flow.Save.VoyageStars(7));
            Assert.IsTrue(flow.NewStardust && flow.Save.HasStardust(7));
        }

        [UnityTest]
        public IEnumerator VoyagePrecisionCounter()
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(8);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            void Turn(int id)
            {
                var mirror=sim.Optics.Single(o=>o.OpticId==id);
                DragPose(mirror,mission.Guide(mirror));
            }
            void LockOn()
            {
                sim.Select(null);
                sim.Tick(.02f);
                Assert.IsTrue(mission.Linked);
                for (int i=0;i<600 && !mission.Exposed;i++) sim.Tick(.02f);
                Assert.IsTrue(mission.PrecisionWindow);
            }
            Turn(10); Turn(11);
            LockOn();
            StepSimulation(sim,55);
            Assert.IsFalse(mission.PrecisionWindow);
            Click("Voyage1");
            sim.Tick(.02f);
            Assert.AreEqual(1,mission.Hits,"常规反击仍可击破装甲");
            Assert.IsFalse(mission.HasStardust);
            Click("Voyage0");
            Turn(13); Turn(14); Turn(15);
            LockOn();
            StepSimulation(sim,55);
            Assert.IsTrue(mission.PrecisionWindow,"减速应延长完美反击时间");
            yield return FrozenMoment("voyage-08-precision");
            Click("Voyage1");
            StepSimulation(sim,13);
            Assert.AreEqual(2,mission.Hits);
            Assert.IsTrue(mission.HasStardust);
            yield return FrozenMoment("voyage-08-perfect");
            Click("Voyage0");
            Turn(10); Turn(15); Turn(16);
            sim.Select(null);
            StepSimulation(sim,90);
            Assert.IsTrue(mission.PrecisionWindow,"完美反击应让下一次金环提前亮起");
            Click("Voyage1");
            StepSimulation(sim,60);
            Assert.AreEqual(3,mission.Hits);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(3,flow.Save.VoyageStars(8));
            Assert.IsTrue(flow.NewStardust && flow.Save.HasStardust(8));
        }

        private static IEnumerator FrozenMoment(string screen)
        {
            float old=Time.timeScale;
            try
            {
                Time.timeScale=0;
                yield return null;
                yield return Preview(screen);
            }
            finally { Time.timeScale=old; }
        }
    }
}
