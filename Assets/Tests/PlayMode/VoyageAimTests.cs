// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从可见星点的屏幕坐标发送左键输入，验证转镜、真实光路、任务确认与撤销重做。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest] public IEnumerator VoyageAim01() => AimSurvey(1);
        [UnityTest] public IEnumerator VoyageAim02() => AimSurvey(2);

        private IEnumerator AimSurvey(int index)
        {
            flow.Save.DemoUnlock=true;
            flow.OpenVoyage(index);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            yield return SkipBriefing();
            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var sim=loader.Simulation;
            var input=loader.GetComponent<OpticalInputController>();
            var survey=(VoyageSurvey)loader.Voyage;
            sim.Backend=index==1 ? TraceBackend.Analytical2D : TraceBackend.Physics2D;
            StepSimulation(sim,3);
            Assert.IsTrue(input.isActiveAndEnabled);
            Vector2 Star(int i) => GameObject.Find("Survey star "+i).transform.position;
            void Tap(Vector2 point)
            {
                var cam=input.WorldCamera ? input.WorldCamera : Camera.main;
                Vector2 screen=cam.WorldToScreenPoint(point);
                Assert.IsFalse(input.PointerBlocked?.Invoke(screen)==true,"瞄准位置被界面遮挡 "+point);
                input.ProcessInput(new OpticalInputFrame{HasMouse=true,MousePosition=screen,LeftDown=true,LeftHeld=true});
                input.ProcessInput(new OpticalInputFrame{HasMouse=true,MousePosition=screen,LeftUp=true});
                sim.Tick(.02f);
            }
            var lower=sim.Optics.Single(o=>o.OpticId==10);
            Tap(lower.Pose.Position);
            Assert.AreSame(lower,sim.Selected);
            Assert.AreEqual(0,sim.History.MoveCount,"选中镜子不应瞄准或计步");
            if(index==1) Click("Voyage0");
            else Click("Voyage1");
            Tap(Star(1));
            Assert.IsTrue(survey.OnStar);
            Assert.AreEqual(1,sim.History.MoveCount);
            Assert.AreEqual(0,survey.Found);
            input.ProcessInput(new OpticalInputFrame{Undo=true});
            StepSimulation(sim,15);
            Assert.IsTrue(lower.Pose.Near(lower.InitialPose));
            Assert.IsFalse(survey.OnStar);
            Assert.AreEqual(0,survey.Found);
            if(index==2)
            {
                Click("Voyage0");
                Assert.AreEqual(0,survey.Found,"未命中金环不能刻下星点");
            }
            input.ProcessInput(new OpticalInputFrame{Redo=true});
            StepSimulation(sim,15);
            if(index==1)
            {
                Assert.AreEqual(1,survey.Found);
                var upper=sim.Optics.Single(o=>o.OpticId==11);
                Tap((lower.Pose.Position+upper.Pose.Position)*.5f);
                Assert.AreEqual(upper.OpticId,sim.LastResult.Segments[1].HitSurfaceId);
                Assert.IsFalse(sim.Receivers[0].IsLit);
                Tap(sim.Receivers[0].transform.position);
            }
            else
            {
                for(int i=1;i<=4;i++)
                {
                    if(i>1) Tap(Star(i));
                    Assert.IsTrue(survey.OnStar,"光线未穿过第 "+i+" 颗星");
                    Assert.AreEqual(i-1,survey.Found,"瞄准本身不能代替刻下星点");
                    Click("Voyage0");
                    Assert.AreEqual(i,survey.Found);
                    sim.Tick(.02f);
                }
                Tap(Star(5));
            }
            Assert.AreEqual(loader.Current.parMoves,sim.History.MoveCount);
            Assert.IsTrue(sim.Receivers[0].IsLit);
            Time.timeScale=0;
            try
            {
                yield return null;
                CheckBoard(loader);
                yield return Preview($"aim-{index:00}");
            }
            finally { Time.timeScale=1; }
            StepSimulation(sim);
            Assert.IsTrue(sim.Rules.IsCleared);
            Assert.AreEqual(3,flow.Save.VoyageStars(index));
        }
    }
}
