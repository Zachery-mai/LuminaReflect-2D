// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.PlayMode
{
    /// <summary>通过真实旋转手柄和按钮完成远征终段。同时验证过早发射、风暴撞击和重新出发。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private IEnumerator FlyClimax(int index, LevelLoader loader)
        {
            var sim=loader.Simulation;
            var mission=(VoyageClimax)loader.Voyage;
            void Turn(int id,float deg)
            {
                var mirror=sim.Optics.Single(o=>o.OpticId==id);
                var goal=new OpticPose(mirror.Pose.Position,deg);
                Assert.IsTrue(goal.Near(mission.Guide(mirror)), $"第 {index} 关镜 {id} 幽灵姿态错误");
                DragPose(mirror,goal);
            }

            if (index==7)
            {
                Turn(10,45); Turn(11,-135); Turn(12,135); Turn(13,-45); Turn(14,45); Turn(15,-135);
                sim.Select(null);
                StepSimulation(sim,52);
                Assert.IsTrue(mission.Linked);
                Assert.IsFalse(sim.Rules.IsCleared,"接通后还应由玩家驾驶星舰");
                yield return null;
                Click("Voyage0");
                StepSimulation(sim,195);
                Assert.IsTrue(mission.Returning,"未开启护盾直冲风暴应回到起点");
                Assert.IsFalse(sim.Rules.IsCleared);
                Click("Voyage0");
                StepSimulation(sim,110);
                Assert.IsTrue(mission.InStorm);
                Click("Voyage0");
                yield return null;
                CheckBoard(loader);
                yield return Preview("voyage-07-fly");
                StepSimulation(sim,215);
                Assert.IsFalse(mission.InStorm);
                Assert.AreEqual(0,mission.Gates,"悬停中不应穿越风暴");
                Click("Voyage0");
                StepSimulation(sim,172);
                Assert.AreEqual(1,mission.Gates);
                Assert.IsTrue(mission.InStorm);
                Click("Voyage1");
                StepSimulation(sim,360);
                Assert.AreEqual(2,mission.Gates);
                Assert.IsTrue(mission.Arrived);
            }
            else
            {
                Click("Voyage0");
                Click("Voyage1");
                sim.Tick(.02f);
                Assert.AreEqual(0,mission.Hits,"盲目反击不能击破装甲");
                for (int i=0;i<3;i++)
                {
                    if (i==0) { Turn(10,45); Turn(11,135); }
                    if (i==1) { Turn(13,-135); Turn(14,-45); Turn(15,45); }
                    if (i==2) { Turn(10,135); Turn(15,-45); Turn(16,45); }
                    sim.Select(null);
                    sim.Tick(.02f);
                    Assert.IsTrue(mission.Linked,"进攻方向错误 "+i);
                    Assert.IsFalse(sim.Rules.IsCleared);
                    for (int j=0;j<800 && !mission.Exposed;j++) sim.Tick(.02f);
                    Assert.IsTrue(mission.Exposed);
                    if (i!=1)
                    {
                        float old=Time.timeScale;
                        try
                        {
                            Time.timeScale=0;
                            yield return null;
                            yield return null;
                            CheckBoard(loader);
                            yield return Preview(i==0?"voyage-08-counter":"voyage-08-final");
                        }
                        finally { Time.timeScale=old; }
                    }
                    Click("Voyage1");
                    sim.Tick(.02f);
                    Assert.AreEqual(i+1,mission.Hits);
                    StepSimulation(sim,54);
                }
            }
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(index==7?6:8,sim.History.MoveCount);
        }
    }
}
