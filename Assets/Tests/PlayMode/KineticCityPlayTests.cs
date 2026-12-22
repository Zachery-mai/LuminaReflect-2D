// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using UnityEngine.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Lumina.GameplayLogic;
using Lumina.LevelsUI.KineticCity;

namespace Lumina.Tests.PlayMode
{
    /// <summary>通过外部集成入口驱动沙盒与全战役，检查成绩、可逆复位和现场归还。</summary>
    public sealed class KineticCityPlayTests
    {
        [UnityTearDown]
        public IEnumerator CloseRemainingHost()
        {
            if (KineticCityModeHost.ActiveInstance) KineticCityModeHost.ActiveInstance.Shutdown();
            yield return null;
        }

        [UnityTest]
        public IEnumerator HintCycleDrawsReferenceAndCapsOnlyTheCurrentAttempt()
        {
            int stars=0;
            var host=KineticCityModeHost.Launch(1,null,(_,s,m)=>stars=s);
            var ghost=host.transform.Find("幽灵提示");
            var button=host.GetComponentsInChildren<Button>().Single(b=>b.name=="思路提示");
            for (int stage=1;stage<=9;stage++)
            {
                host.LoadStage(stage);
                Assert.Zero(host.HintStage); Assert.IsFalse(host.UsedHint);
                var snapshot=host.World.Snapshot();
                for (int i=1;i<=3;i++)
                {
                    button.onClick.Invoke();
                    Assert.AreEqual(i%3,host.HintStage); Assert.IsTrue(host.UsedHint);
                    Assert.AreEqual(i==2,ghost.gameObject.activeInHierarchy);
                    if (i==2)
                    {
                        var poses=ghost.Find("参考姿态").GetComponentsInChildren<LineRenderer>().Where(l=>l.enabled).ToArray();
                        var reference=KineticCityStageCatalog.Create(stage); reference.Reference();
                        foreach (var d in reference.Devices.Where(d=>d.Adjustable))
                        {
                            var edge=d.Faces[0].GetWorldConvexPolygon();
                            Assert.IsTrue(poses.Any(l=>Vector2.Distance(l.GetPosition(0),edge[0])<.001f &&
                                Vector2.Distance(l.GetPosition(1),edge[1])<.001f),d.Name);
                        }
                        Assert.IsTrue(poses.All(l=>l.startColor.a>0 && l.startColor.a<1));
                        var dashes=ghost.Find("预期光路").GetComponentsInChildren<LineRenderer>().Where(l=>l.enabled).ToArray();
                        foreach (var segment in reference.Trace.Segments)
                            Assert.IsTrue(dashes.Any(l=>Vector2.Distance(l.GetPosition(0),segment.StartPoint)<.001f));
                    }
                    Canvas.ForceUpdateCanvases();
                    foreach (var t in host.GetComponentsInChildren<Text>())
                    {
                        Assert.LessOrEqual(t.preferredHeight,t.rectTransform.rect.height+1,t.text);
                        if (t.text.Contains("提示") || t.text.Contains("最多两星"))
                            Assert.GreaterOrEqual(t.cachedTextGenerator.characterCountVisible,t.text.Length,t.text);
                    }
                }
                CollectionAssert.AreEqual(snapshot,host.World.Snapshot());
            }
            host.ResetSimulation(); host.ApplyReferenceSolutionAndStep();
            Assert.AreEqual(2,stars);
            host.LoadStage(1); host.ApplyReferenceSolutionAndStep();
            Assert.AreEqual(3,stars);
            host.LoadStage(1); host.CycleHint(); host.ApplyReferenceSolutionAndStep();
            Assert.AreEqual(2,stars);
            host.LoadStage(1); host.CycleHint();
            var nudge=host.GetComponentsInChildren<Button>().Single(b=>b.name=="+5°");
            for (int i=0;i<3;i++) nudge.onClick.Invoke();
            host.ApplyReferenceSolutionAndStep(); Assert.AreEqual(1,stars);
            host.LoadStage(0); host.CycleHint();
            Assert.Zero(host.HintStage); Assert.IsFalse(host.UsedHint); Assert.IsFalse(button.gameObject.activeInHierarchy);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SandboxAndCampaignRejectInitialPlanAndClearOnRealReference()
        {
            int reports=0, reportedStage=-1;
            var host=KineticCityModeHost.Launch(0,null,(stage,stars,moves)=>{
                reports++; reportedStage=stage; Assert.That(stars,Is.InRange(1,3)); Assert.GreaterOrEqual(moves,0);
            });
            for (int stage=0;stage<=9;stage++)
            {
                host.LoadStage(stage);
                Assert.AreEqual(stage,host.CurrentStage); Assert.IsFalse(host.IsCleared || host.IsSimulating);
                byte[] original=host.World.Snapshot();
                host.StartSimulation(); host.StepFixed(400);
                Assert.IsFalse(host.IsCleared,"未布镜关 "+stage);
                host.ResetSimulation();
                Assert.IsFalse(host.IsSimulating || host.IsCleared);
                CollectionAssert.AreEqual(original,host.World.Snapshot());
                host.ApplyReferenceSolutionAndStep(8.0f);
                Assert.AreEqual(400,host.World.Tick);
                Assert.AreEqual(stage>0,host.IsCleared,"参考解关 "+stage);
                if (stage>0)
                {
                    Assert.That(host.World.ClearTick,Is.InRange(stage==9?250:1,stage==9?350:360));
                    Assert.AreEqual(stage,reportedStage);
                }
                Assert.AreEqual(stage,reports);
                host.StepFixed(50); Assert.AreEqual(stage,reports);
                host.ResetSimulation();
                Assert.IsFalse(host.IsSimulating || host.IsCleared);
                var expected=KineticCityStageCatalog.Create(stage); expected.Reference();
                CollectionAssert.AreEqual(expected.Snapshot(),host.World.Snapshot());
                host.ToggleMathOverlay(); Assert.IsTrue(host.OverlayVisible);
                host.ToggleMathOverlay(); Assert.IsFalse(host.OverlayVisible);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ReplacementAndExternalDestructionRestoreCameraAndComponents()
        {
            Camera camera=Camera.main;
            bool created=!camera;
            if (created)
            {
                var cameraObject=new GameObject("测试相机"); cameraObject.tag="MainCamera";
                camera=cameraObject.AddComponent<Camera>();
            }
            Vector3 pos=camera.transform.position; Quaternion rot=camera.transform.rotation;
            bool ortho=camera.orthographic; float size=camera.orthographicSize;
            Color bg=camera.backgroundColor; var flags=camera.clearFlags; Rect rect=camera.rect;
            int mask=camera.cullingMask;
            var probe=new GameObject("输入状态探针");
            var input=probe.AddComponent<OpticalInputController>();
            var dormant=new GameObject("原先停用的输入");
            var disabled=dormant.AddComponent<OpticalInputController>(); disabled.enabled=false;
            try
            {
                var first=KineticCityModeHost.Launch(55,null); Assert.AreEqual(9,first.CurrentStage);
                Assert.IsFalse(input.enabled); Assert.IsFalse(disabled.enabled);
                var second=KineticCityModeHost.Launch(-2,null); Assert.AreEqual(0,second.CurrentStage);
                Assert.IsFalse(first.gameObject.activeSelf); Assert.IsFalse(input.enabled);
                second.ToggleMathOverlay(); Assert.IsTrue(second.OverlayVisible);
                Object.Destroy(second.gameObject); yield return null;
                Assert.IsNull(KineticCityModeHost.ActiveInstance);
                Assert.IsNull(GameObject.Find("KineticCity Root"));
                Assert.AreSame(camera,Camera.main); Assert.IsTrue(input.enabled); Assert.IsFalse(disabled.enabled);
                Assert.AreEqual(pos,camera.transform.position); Assert.AreEqual(rot,camera.transform.rotation);
                Assert.AreEqual(ortho,camera.orthographic); Assert.AreEqual(size,camera.orthographicSize);
                Assert.AreEqual(bg,camera.backgroundColor); Assert.AreEqual(flags,camera.clearFlags);
                Assert.AreEqual(rect,camera.rect); Assert.AreEqual(mask,camera.cullingMask);
            }
            finally
            {
                Object.Destroy(probe); Object.Destroy(dormant);
                if (created) Object.Destroy(camera.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator SandboxToolbarWorksWhileRunningAndMenuCallbackSeesRestoredScene()
        {
            bool returned=false;
            var host=KineticCityModeHost.Launch(0,()=>{
                Assert.IsNull(KineticCityModeHost.ActiveInstance);
                Assert.IsNull(GameObject.Find("KineticCity Root")); returned=true;
            });
            int original=host.World.Devices.Count;
            Button ButtonNamed(string name) => host.GetComponentsInChildren<Button>().Single(b=>b.name==name);
            ButtonNamed("点火运行").onClick.Invoke();
            foreach (var caption in new[]{"太阳帆车","风车石闸","折射冰块","连通水池","热弯镜","吊索落棱","平面镜"})
                ButtonNamed(caption).onClick.Invoke();
            Assert.AreEqual(original+7,host.World.Devices.Count);
            Assert.IsTrue(host.IsSimulating);
            var mirror=host.World.Devices.Last(); float angle=mirror.Angle;
            ButtonNamed("+5°").onClick.Invoke(); Assert.AreEqual(angle+5f,mirror.Angle);
            host.StepFixed(3); ButtonNamed("清空新增").onClick.Invoke();
            Assert.AreEqual(original,host.World.Devices.Count);
            Canvas.ForceUpdateCanvases();
            foreach (var b in host.GetComponentsInChildren<Button>())
                Assert.GreaterOrEqual(((RectTransform)b.transform).rect.height,44);
            foreach (var label in host.GetComponentsInChildren<Text>())
                Assert.LessOrEqual(label.preferredHeight,label.rectTransform.rect.height+1f,label.text);
            ButtonNamed("返回主菜单").onClick.Invoke(); Assert.IsTrue(returned);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EmptyMainCameraIsOwnedAndShutdownIsIdempotent()
        {
            var tagged=GameObject.FindGameObjectsWithTag("MainCamera");
            foreach (var go in tagged) go.tag="Untagged";
            try
            {
                var host=KineticCityModeHost.Launch(0,null);
                Assert.IsTrue(Camera.main.transform.IsChildOf(host.transform));
                host.Shutdown(); host.Shutdown();
                Assert.IsNull(KineticCityModeHost.ActiveInstance); yield return null;
                Assert.IsNull(GameObject.Find("KineticCity Root")); Assert.IsFalse(Camera.main);
            }
            finally { foreach (var go in tagged) if (go) go.tag="MainCamera"; }
        }
    }
}
