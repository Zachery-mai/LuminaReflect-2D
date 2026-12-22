// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.IO;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>支线用真实手柄、联动镜和翻折按钮验证。通关前检查临时状态，通关后重新加载磁盘存档。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest] public IEnumerator Stardust01() => Seek(1);
        [UnityTest] public IEnumerator Stardust02() => Seek(2);
        [UnityTest] public IEnumerator Stardust03() => Seek(3);
        [UnityTest] public IEnumerator Stardust04() => Seek(4);
        [UnityTest] public IEnumerator Stardust05() => Seek(5);
        [UnityTest] public IEnumerator Stardust06() => Seek(6);

        private IEnumerator Seek(int index)
        {
            flow.Save.DemoUnlock=true;
            for (int j=1;j<index;j++) flow.Save.RecordVoyage(j,3,6,3,true);
            flow.Save.EquipTrail(flow.Save.UnlockedTrails);
            flow.OpenVoyage(index);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var original=loader.Current.parMoves;
            InteractableOptic Mirror(int id) => sim.Optics.Single(o=>o.OpticId==id);
            void Turn(int id,float deg)
            {
                var m=Mirror(id);
                DragPose(m,new OpticPose(m.Pose.Position,deg));
                sim.Select(null);
                sim.Tick(.02f);
            }
            void Solve(int id)
            {
                var m=Mirror(id);
                DragPose(m,m.SolutionPose);
                sim.Select(null);
                sim.Tick(.02f);
            }
            foreach (var backend in new[]{TraceBackend.Analytical2D,TraceBackend.Physics2D})
            {
                bool final=backend==TraceBackend.Physics2D;
                sim.Backend=backend;
                sim.MarkDirty();
                StepSimulation(sim,35);
                var quest=loader.Voyage.Hunt;
                Assert.IsFalse(quest.Collected);
                Assert.AreEqual(0,quest.Completed);
                Assert.AreEqual(original,sim.Rules.ParMoves);
                Click("StardustToggle");
                Assert.IsFalse(quest.Visible);
                Click("StardustToggle");
                Assert.IsTrue(quest.Visible);
                if (index==1) Turn(10,155);
                if (index==2)
                {
                    Turn(10,165);
                    StepSimulation(sim,24);
                    Assert.AreEqual(1,quest.Completed);
                    if (!final)
                    {
                        Turn(10,45);
                        Click("暂停   Esc");
                        yield return null;
                        Assert.AreEqual(1,quest.Completed);
                        Click("继续游戏");
                        StepSimulation(sim,510);
                        Assert.AreEqual(0,quest.Completed);
                        Turn(10,165);
                        StepSimulation(sim,25);
                    }
                    Turn(10,10);
                }
                if (index==3)
                {
                    Turn(10,55);
                    StepSimulation(sim,22);
                    Assert.IsFalse(quest.Collected,"需要分身守门");
                    Click("重置   R");
                    yield return null;
                    quest=loader.Voyage.Hunt;
                    Turn(10,45);
                    Click("Voyage0");
                    StepSimulation(sim,55);
                    Turn(10,55);
                }
                if (index==4)
                {
                    Turn(10,60);
                    StepSimulation(sim,22);
                    Assert.AreEqual(1,quest.Completed);
                    Turn(10,45);
                    Click("Voyage0");
                    Turn(10,30);
                }
                if (index==5)
                {
                    Turn(10,25);
                    StepSimulation(sim,23);
                    Assert.IsFalse(quest.Collected,"必须两侧同时照亮");
                    Click("Voyage0");
                }
                if (index==6)
                {
                    Click("Voyage0");
                    StepSimulation(sim,27);
                    Click("Voyage1");
                    StepSimulation(sim,27);
                    Solve(10);
                    Solve(11);
                    Turn(12,30);
                    StepSimulation(sim,23);
                    Assert.IsFalse(quest.Collected,"白光不能替代蓝光");
                    Solve(14);
                }
                StepSimulation(sim,7);
                Assert.Greater(quest.Charge,0,"没有照到对应晶体，关卡 "+index+" "+backend);
                Assert.IsFalse(quest.Collected);
                // 刚刚手动推进了光路。等当帧 LateUpdate 让标注按新光线避让后，检查同一时刻的几何。
                float previous = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    yield return null;
                    CheckBoard(loader);
                    if (final) yield return Preview($"dust-{index:00}-charge");
                }
                finally { Time.timeScale = previous; }
                StepSimulation(sim,22);
                Assert.IsTrue(quest.Collected);
                Assert.IsFalse(sim.Rules.IsCleared || flow.Save.HasStardust(index),"支线不可触发通关或提前存档");
                Assert.AreEqual(original+quest.Bonus,sim.Rules.ParMoves);
                if (!final)
                {
                    Click("重置   R");
                    yield return null;
                    continue;
                }
                if (index==1 || index==2) yield return FlySurvey(index,loader);
                else
                {
                    if (index==4)
                    {
                        Turn(10,120);
                        Click("Voyage0");
                    }
                    foreach (var o in sim.Optics)
                        if (!o.Pose.Near(o.SolutionPose)) Solve(o.OpticId);
                    StepSimulation(sim);
                }
                Assert.IsTrue(sim.Rules.IsCleared);
                Assert.IsTrue(flow.NewStardust);
                Assert.AreEqual(3,flow.Save.VoyageStars(index));
                Assert.AreEqual(3,flow.Save.VoyageBadges(index));
                var reloaded=new SaveSystem(Path.Combine(directory,"save.json"));
                Assert.IsTrue(reloaded.HasStardust(index));
                Assert.AreEqual(index,reloaded.StardustCount);
                Assert.AreEqual(index,VoyageMapUI.Restored(reloaded));
                yield return null;
                if (index%2==0) yield return Preview($"dust-{index:00}-reward");
            }
        }

        [UnityTest]
        public IEnumerator StardustArchive()
        {
            Click("星穹远征");
            yield return null;
            Click("星砂图鉴");
            yield return null;
            Click("Trail4");
            Assert.IsFalse(ButtonNamed("装备尾迹").interactable);
            yield return Preview("dust-locked",1440);
            Click("DustNode3");
            yield return null;
            Assert.IsFalse(ButtonNamed("进入远征").interactable);
            for (int j=1;j<=8;j++)
            {
                flow.Save.RecordVoyage(j,3,6,3,true);
                flow.Save.RecordVoyage(j,1,11,0,false);
                Assert.AreEqual(j,flow.Save.StardustCount);
                Assert.AreEqual(j/2,flow.Save.UnlockedTrails);
            }
            Click("离开远征");
            yield return null;
            Click("星穹远征");
            yield return null;
            Click("星砂图鉴");
            yield return null;
            for (int i=1;i<=4;i++)
            {
                Click("Trail"+i);
                yield return null;
                Click("装备尾迹");
                yield return null;
                Assert.AreEqual(i,new SaveSystem(Path.Combine(directory,"save.json")).VoyageTrailStyle);
                yield return Preview("dust-style-"+i);
            }
            Click("退出图鉴");
            yield return null;
            Click("VoyageNode5");
            yield return Preview("dust-atlas");
            Click("进入远征");
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            yield return FlyEcho(5,loader);
            Assert.IsFalse(flow.NewStardust);
            Assert.AreEqual(8,flow.Save.StardustCount);
            yield return Preview("dust-repeat");
            Click("光路回放");
            yield return null;
            Assert.IsFalse(GameObject.Find("Voyage beam trail"));
            Click("结束回放");
            yield return null;
            Assert.IsTrue(GameObject.Find("Voyage beam trail"));
        }
    }
}
