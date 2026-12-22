// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;

namespace Lumina.Tests.PlayMode
{
    /// <summary>通过旋转手柄、滑轨和右侧按钮完成回响、镜界与翻折。验证失败路径、回放中间态和实体变换。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private IEnumerator FlyEcho(int index,LevelLoader loader)
        {
            var v=(VoyageEcho)loader.Voyage;
            var sim=loader.Simulation;
            InteractableOptic Mirror(int id) => sim.Optics.Single(o=>o.OpticId==id);
            Transform Surface(int id) => sim.Surfaces.Single(s=>s.SurfaceId==id).transform;
            void Turn(int id,float angle)
            {
                var m=Mirror(id);
                DragPose(m,new OpticPose(m.Pose.Position,angle));
                sim.Tick(.02f);
            }
            sim.Tick(.02f);
            Assert.IsFalse(sim.Rules.IsCleared);
            if (index<=4)
            {
                Click("Voyage0");
                Assert.AreEqual(0,v.Copies,"偏离锁的回响应拒绝封存");
                Turn(10,45);
                Assert.IsTrue(sim.IsSwitchActive(60));
                Click("Voyage0");
                Assert.AreEqual(1,v.Copies);
                sim.Tick(.2f);
                float angle=Surface(20).eulerAngles.z;
                Assert.That(angle,Is.InRange(46f,74f),"正在重演真实轨迹");
                if (index==4)
                {
                    Turn(10,120);
                    Assert.IsTrue(sim.IsSwitchActive(61));
                    Click("Voyage0");
                    Assert.AreEqual(2,v.Copies);
                }
                Turn(10,135);
                StepSimulation(sim,85);
                Assert.IsTrue(sim.Gates.All(g=>g.RequestedOpen),"分身应在主镜转向后继续开门");
                Assert.IsFalse(sim.Rules.IsCleared);
            }
            else if (index==5)
            {
                Turn(10,45);
                Assert.AreEqual(45f,Surface(20).eulerAngles.z,.01f);
                Click("Voyage0");
                Assert.IsTrue(v.Reversed);
                Assert.AreEqual(315f,Surface(20).eulerAngles.z,.01f);
            }
            else
            {
                var home=Surface(20).position;
                Click("Voyage0");
                Assert.IsTrue(v.Transforming);
                StepSimulation(sim,27);
                Assert.IsTrue(v.Reversed);
                Assert.AreEqual(-home.x,Surface(20).position.x,.001f);
                Click("Voyage1");
                StepSimulation(sim,27);
                Assert.IsFalse(v.Transforming);
                Assert.AreEqual(home.y,Surface(20).position.x,.001f);
                Assert.AreEqual(home.x,Surface(20).position.y,.001f);
            }
            foreach (var o in sim.Optics)
                if (!o.Pose.Near(o.SolutionPose)) DragPose(o,o.SolutionPose);
            sim.Select(null);
            sim.Tick(.02f);
            Assert.IsTrue(sim.Receivers.All(r=>r.IsLit),"远征 "+index+" 各靶需要实际受光");
            Assert.IsFalse(sim.AnyHazardTriggered);
            var old=Time.timeScale;
            Time.timeScale=0;
            try
            {
                yield return null;
                CheckBoard(loader);
                yield return Preview($"voyage-{index:00}-echo");
            }
            finally { Time.timeScale=old; }
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(3,sim.Rules.LastClear.Value.Stars,"远征 "+index);
        }
    }
}
