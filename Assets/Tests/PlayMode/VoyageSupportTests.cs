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
    /// <summary>仅用星舰支援和反击按钮完成噬星者战斗。逐次核对真实光路、计步、锁定和装甲。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private static IEnumerator WaitForSupportTarget(LaserSimulationManager sim,VoyageClimax mission)
        {
            for(int i=0;i<300 && mission.SupportTarget==0;i++) sim.Tick(.02f);
            yield return null;
            Assert.That(mission.SupportTarget,Is.InRange(1,4),"星舰支援未出现可操作目标");
        }

        /// <summary>从演练的星雷热点和核心热点直接进入支援战斗，再验证中途的历史操作和星序纠错。</summary>
        [UnityTest]
        public IEnumerator VoyageSupportLaunchAndMemory()
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(8);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var battle=(VoyageClimax)loader.Voyage;
            Click("BriefTarget");
            yield return new WaitForSecondsRealtime(1.75f);
            Click("BriefTarget");
            yield return null;
            Click("BriefSupport");
            yield return null;
            Assert.IsTrue(battle.SupportActive);
            Assert.IsFalse(battle.Linked);
            Assert.AreEqual(0,sim.History.MoveCount);
            Assert.IsFalse(sim.Rules.UsedHint);
            float speed=Time.timeScale;
            try
            {
                Time.timeScale=0;
                yield return Preview("support-narrow",1440);
                yield return null;
                yield return WaitForSupportTarget(sim,battle);
                Click("Support"+battle.SupportTarget);
                StepSimulation(sim,28);
                yield return null;
                Click("撤销");
                sim.Tick(.02f);
                Assert.AreEqual(0,battle.SupportHits);
                yield return null;
                Click("重做");
                sim.Tick(.02f);
                Assert.AreEqual(1,battle.SupportHits);
                yield return WaitForSupportTarget(sim,battle);
                Click("Support"+battle.SupportTarget);
                StepSimulation(sim,50);
                yield return null;
                Click("StrikeCore");
                sim.Tick(.02f);
                yield return WaitForSupportTarget(sim,battle);
                int expected=battle.SupportTarget;
                Click("VoyageSkill");
                Assert.AreEqual(0,battle.SupportTarget);
                yield return WaitForSupportTarget(sim,battle);
                Assert.AreEqual(expected,battle.SupportTarget);
                Click("Support"+battle.SupportTarget);
                yield return WaitForSupportTarget(sim,battle);
                int second=battle.SupportTarget;
                Click("Support"+(second%4+1));
                Assert.AreEqual(0,battle.SupportTarget);
                Assert.AreEqual(1,battle.SupportHits);
                StepSimulation(sim,17);
                yield return Preview("support-memory-wide",2520);
                yield return null;
                yield return WaitForSupportTarget(sim,battle);
                Assert.AreEqual(second,battle.SupportTarget);
                Assert.AreEqual(3,sim.History.MoveCount);
                Assert.IsFalse(sim.Rules.UsedHint);
                for(int i=0;i<2;i++)
                {
                    yield return WaitForSupportTarget(sim,battle);
                    Click("Support"+battle.SupportTarget);
                    sim.Tick(.02f);
                }
                Assert.IsTrue(battle.Linked && battle.SkillReady,"重播星序不得消耗预备反击");
                Click("操作指南");
                yield return null;
                Assert.IsFalse(GameObject.Find("BriefSupport"));
                Click("BriefSkip");
                yield return null;
                Assert.IsTrue(battle.SupportActive && battle.SkillReady && battle.Linked);
            }
            finally { Time.timeScale=speed; }
        }

        /// <summary>只读屏幕上的星点亮度和核心按钮，不读取内部正确答案。交替使用解析几何与物理追踪。</summary>
        [UnityTest]
        public IEnumerator VoyageVisibleSignals()
        {
            int LitPad()
            {
                for (int i=1;i<=4;i++)
                {
                    var pad=GameObject.Find("Support"+i);
                    if (pad && pad.GetComponentInChildren<Text>().color==RuntimeUIBuilder.White) return i;
                }
                return 0;
            }

            yield return OpenSkillStage(8);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var speed=Time.timeScale;
            try
            {
                Time.timeScale=0;
                for (int run=0;run<6;run++)
                {
                    if (run>0)
                    {
                        loader.ResetLevel();
                        yield return null;
                    }
                    sim.Backend=run%2==0 ? TraceBackend.Physics2D : TraceBackend.Analytical2D;
                    Click("BossSupport");
                    yield return null;
                    var pattern=new int[3];
                    for (int round=0;round<3;round++)
                    {
                        if (round==1)
                        {
                            for (int n=0;n<3;n++)
                            {
                                StepSimulation(sim,n==0 ? 24 : 52);
                                yield return null;
                                pattern[n]=LitPad();
                                Assert.AreNotEqual(0,pattern[n],"展示时没有星点亮起");
                            }
                            CollectionAssert.AllItemsAreUnique(pattern);
                            Debug.Log($"可见星序 {run+1} {sim.Backend} {string.Join("-",pattern)}");
                            StepSimulation(sim,35);
                            yield return null;
                        }
                        if (round==2)
                        {
                            StepSimulation(sim,80+run*20);
                            yield return null;
                        }
                        for (int n=0;n<(round==0 ? 2 : 3);n++)
                        {
                            int pad=round==1 ? pattern[n] : LitPad();
                            Assert.AreNotEqual(0,pad,"玩家看不到拦截或追击目标");
                            Click("Support"+pad);
                            StepSimulation(sim,26);
                            yield return null;
                        }
                        for (int j=0;j<40 && !GameObject.Find("StrikeCore");j++)
                        {
                            StepSimulation(sim,8);
                            yield return null;
                        }
                        Click("StrikeCore");
                        StepSimulation(sim,2);
                        yield return null;
                    }
                    StepSimulation(sim);
                    Assert.IsTrue(sim.Rules.IsCleared);
                    Assert.AreEqual(8,sim.History.MoveCount);
                    Assert.AreEqual(3,flow.Save.VoyageStars(8));
                }
            }
            finally { Time.timeScale=speed; }
        }

        [UnityTest]
        public IEnumerator VoyageSupportBattle()
        {
            yield return OpenSkillStage(8);
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            Assert.IsFalse(mission.SupportActive);
            Click("BossSupport");
            yield return null;
            Assert.IsTrue(mission.SupportActive);
            for(int i=1;i<=4;i++) Assert.IsTrue(ButtonNamed("Support"+i).IsInteractable());
            Click("BossSupport");
            yield return null;
            Assert.IsFalse(mission.SupportActive);
            Assert.IsFalse(GameObject.Find("Support1"),"关闭支援后应让出棋盘");
            Click("BossSupport");
            yield return WaitForSupportTarget(sim,mission);
            Click("Support"+(mission.SupportTarget%4+1));
            sim.Tick(.02f);
            Assert.AreEqual(0,mission.SupportHits,"拦截错误不能推进校准");
            Assert.AreEqual(0,sim.History.MoveCount);
            Assert.IsFalse(mission.Linked);
            yield return WaitForSupportTarget(sim,mission);
            Click("Support"+mission.SupportTarget);
            sim.Tick(.02f);
            Assert.AreEqual(1,mission.SupportHits);
            Assert.AreEqual(1,sim.History.MoveCount);
            yield return null;
            Click("重置   R");
            yield return null;
            mission=(VoyageClimax)loader.Voyage;
            Assert.IsFalse(mission.SupportActive);
            Assert.AreEqual(0,mission.SupportHits);
            Assert.AreEqual(0,sim.History.MoveCount);
            Assert.IsFalse(mission.Linked);

            // 截图与 UI 布局仍逐帧刷新。战斗时钟仅由固定时间步推进，避免截图耗时错过弱点。
            float speed=Time.timeScale;
            try
            {
                Time.timeScale=0;
                Click("BossSupport");
                int moves=0;
                int[] required={2,3,3};
                for(int stage=0;stage<required.Length;stage++)
                {
                    yield return null;
                    Assert.IsTrue(mission.SupportActive,"下一层装甲应保留星舰支援");
                    Assert.AreEqual(0,mission.SupportHits);
                    if(stage==1)
                    {
                        StepSimulation(sim,55);
                        Assert.AreEqual(0,mission.SupportTarget,"展示星序时不能提前校准");
                    }
                    else
                    {
                        yield return WaitForSupportTarget(sim,mission);
                        if(stage==2)
                        {
                            int initial=mission.SupportTarget;
                            for(int j=0;j<300 && mission.SupportTarget==initial;j++) sim.Tick(.02f);
                            yield return WaitForSupportTarget(sim,mission);
                            Assert.AreNotEqual(initial,mission.SupportTarget,"第三阶段弱点应随时间移动");
                        }
                    }
                    yield return FrozenMoment("support-"+(stage+1));
                    yield return null;
                    CheckBoard(loader);
                    CheckRenderedText(ButtonNamed("BossSupport").GetComponentInParent<Canvas>(),"支援 "+(stage+1));
                    for(int i=0;i<required[stage];i++)
                    {
                        yield return WaitForSupportTarget(sim,mission);
                        Click("Support"+mission.SupportTarget);
                        sim.Tick(.02f);
                        Assert.AreEqual(++moves,sim.History.MoveCount,"每次命中只应校准一面镜子");
                        Assert.AreEqual(stage,mission.Hits,"校准不能直接击破装甲");
                        if(i+1<required[stage])
                        {
                            Assert.AreEqual(i+1,mission.SupportHits);
                            Assert.IsFalse(mission.Linked,"尚未完成校准");
                            if (i==0)
                            {
                                StepSimulation(sim,18);
                                yield return FrozenMoment("support-flight-"+(stage+1));
                            }
                        }
                    }
                    Assert.IsTrue(mission.Linked,"校准完成后红光应从正确方向射入核心");
                    Assert.IsTrue(sim.LastResult.HitSummaries.ContainsKey(80));
                    Assert.IsFalse(sim.Rules.IsCleared);
                    for(int j=0;j<500 && !mission.Exposed;j++) sim.Tick(.02f);
                    Assert.IsTrue(mission.Exposed);
                    yield return null;
                    if (stage==2) yield return FrozenMoment("support-core");
                    Click(stage==1 ? "Voyage1" : "StrikeCore");
                    sim.Tick(.02f);
                    Assert.AreEqual(stage+1,mission.Hits);
                    yield return null;
                    sim.Tick(.02f);
                }
            }
            finally { Time.timeScale=speed; }
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(8,sim.History.MoveCount);
            Assert.AreEqual(3,flow.Save.VoyageStars(8));
            yield return FrozenMoment("support-win");
        }
    }
}
