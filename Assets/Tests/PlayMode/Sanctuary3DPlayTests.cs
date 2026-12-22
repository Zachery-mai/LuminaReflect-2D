// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic.Sanctuary3D;
using Lumina.LevelsUI;
using Lumina.LevelsUI.Sanctuary3D;
using Lumina.OpticsCore.Sanctuary3D;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lumina.Tests.PlayMode
{
    /// <summary>验证真实宿主的触发时序、蓝图与现场恢复，同时检验人体遮挡及安全重生。</summary>
    public sealed class Sanctuary3DPlayTests
    {
        [TearDown] public void Cleanup()
        {
            if(Sanctuary3DModeHost.ActiveInstance) Sanctuary3DModeHost.ActiveInstance.Shutdown();
        }
        [UnityTest] public IEnumerator EightStagesClearExactlyOnceThroughHost()
        {
            int calls=0,last=0,stars=0,actions=0;
            var h=Sanctuary3DModeHost.Launch(1,null,(i,s,a)=>{calls++;last=i;stars=s;actions=a;});
            for(int i=1;i<=8;i++)
            {
                h.LoadStage(i);h.StepInput(default,1f);Assert.IsFalse(h.IsCleared,"初始态 "+i);
                Assert.AreEqual(i-1,calls);
                h.ApplyReferenceSolutionAndStep(2.5f);
                Assert.IsTrue(h.IsCleared,"参考解 "+i);Assert.AreEqual(i,last);Assert.AreEqual(3,stars);Assert.GreaterOrEqual(actions,1);
                h.ApplyReferenceSolutionAndStep();Assert.AreEqual(i,calls);
                yield return null;
            }
        }
        [Test] public void BodyCutsOnlyCoveredDeckAndRespawnsAtLastPermanentFloor()
        {
            var layout=SanctuaryStages.Create(1); layout.Surfaces.Clear();layout.Sources.Clear();
            var beam=new Beam3D(new Vector3(-7,.75f,0),Vector3.right); layout.Sources.Add(beam);
            var s=new SanctuarySimulation(layout);var span=layout.Span;
            s.SetPose(new Vector3(-3,0,.8f),0,0);s.Step(.05f,Vector2.zero);
            var safe=s.SafePoint;Assert.IsTrue(span.Supports(new Vector3(3,0,0)));
            s.SetPose(Vector3.zero,0,0);s.Refresh();
            Assert.IsTrue(s.Trace.Segments.Any(seg=>seg.Hit==s.PlayerBodyOccluder3D));
            Assert.IsTrue(span.Supports(Vector3.left));Assert.IsFalse(span.Supports(Vector3.right));
            s.Step(.12f,Vector2.zero);Assert.Less(s.FeetPos.y,0);
            s.SetPose(new Vector3(0,-4.01f,0),0,0);s.Step(.02f,Vector2.zero);
            Assert.That(s.FeetPos,Is.EqualTo(safe));Assert.AreEqual(0,s.FallSpeed);
            beam.Origin+=Vector3.up*2;layout.Sources[0]=beam;s.SetPose(Vector3.zero,0,0);s.Step(.5f,Vector2.zero);
            Assert.AreEqual(0,s.FeetPos.y);Assert.IsTrue(span.Supports(new Vector3(3,0,0)));
            Assert.AreEqual(safe,s.SafePoint);
        }
        [UnityTest] public IEnumerator HintButtonCyclesTempleGhostsAndCapsFirstClear()
        {
            int stars=0,calls=0;
            var h=Sanctuary3DModeHost.Launch(1,null,(_,score,actions)=>{ stars=score; calls++; });
            var button=h.GetComponentsInChildren<Button>().Single(b=>b.name=="提示");
            bool Visible() => h.GetComponentsInChildren<Transform>().Any(t=>t.name=="神殿幽灵提示");
            for(int stage=1;stage<=Sanctuary3DModeHost.StageCount;stage++)
            {
                h.LoadStage(stage);
                Assert.AreEqual(0,h.HintStage); Assert.IsFalse(h.UsedHint || Visible());
                button.onClick.Invoke();
                Assert.AreEqual(1,h.HintStage); Assert.IsTrue(h.UsedHint); Assert.IsFalse(Visible());
                Assert.IsTrue(h.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(h.World.Layout.Idea)));
                button.onClick.Invoke();
                Assert.AreEqual(2,h.HintStage); Assert.IsTrue(Visible()); Assert.AreEqual(0,h.World.Actions);
                var ghosts=h.GetComponentsInChildren<Transform>().Single(t=>t.name=="神殿幽灵提示");
                CollectionAssert.AreEquivalent(h.World.Layout.Route.Where(s=>s.Action!=TempleAction.Walk)
                    .Select(s=>s.Action.ToString()),ghosts.Cast<Transform>().Select(t=>t.name));
                foreach(Transform marker in ghosts)
                {
                    var mesh=marker.GetComponentInChildren<MeshFilter>(); Assert.IsNotNull(mesh.sharedMesh);
                    var shader=mesh.GetComponent<MeshRenderer>().sharedMaterial.shader;
                    Assert.IsTrue(shader.isSupported); Assert.AreNotEqual("Hidden/InternalErrorShader",shader.name);
                }
                Canvas.ForceUpdateCanvases();
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(h.transform,button.transform);
                foreach(var other in h.GetComponentsInChildren<Button>().Where(b=>b!=button))
                    Assert.IsFalse(bounds.Intersects(RectTransformUtility.CalculateRelativeRectTransformBounds(h.transform,other.transform)),other.name);
                foreach(var t in h.GetComponentsInChildren<Text>().Where(t=>t.text.Contains("提示")))
                {
                    Assert.AreSame(RuntimeUIBuilder.GetDefaultFont(),t.font);
                    Assert.IsTrue(t.text.Where(c=>!char.IsWhiteSpace(c)).All(t.font.HasCharacter),t.text);
                    Assert.GreaterOrEqual(t.cachedTextGenerator.characterCountVisible,t.text.Length,t.text);
                }
                button.onClick.Invoke();
                Assert.AreEqual(0,h.HintStage); Assert.IsTrue(h.UsedHint); Assert.IsFalse(Visible());
                h.ApplyReferenceSolutionAndStep();
                Assert.AreEqual(2,stars); Assert.AreEqual(stage,calls);
                yield return null;
            }
            h.LoadStage(h.CurrentStage); Assert.IsFalse(h.UsedHint);
            h.CycleHint(); h.ApplyReferenceSolutionAndStep(); Assert.AreEqual(2,stars);
            h.CycleHint(); Assert.IsTrue(Visible());
            h.LoadStage(h.CurrentStage); Assert.IsFalse(Visible() || h.UsedHint); Assert.AreEqual(0,h.HintStage);
            h.ApplyReferenceSolutionAndStep(); Assert.AreEqual(3,stars);
        }
        [Test] public void BarrierTripodAndEyeHeightUsePlayerActions()
        {
            var s=new SanctuarySimulation(SanctuaryStages.Create(3));
            s.SetPose(new Vector3(0,0,-.5f),0,0);s.Step(.4f,Vector2.up);Assert.Less(s.FeetPos.z,0);
            s.SetEyepiece(125);s.Step(.4f,Vector2.up);Assert.Greater(s.FeetPos.z,0);
            var eye=s.OpticalEyePos;s.Look(60,30);s.ToggleHand();Assert.AreEqual(eye,s.OpticalEyePos);
            Assert.AreEqual(eye,s.HeldPrism.Center);
            Assert.That(Vector3.Angle(s.HeldPrism.Normal,s.Forward),Is.LessThan(.05f));
            s.ToggleTripod();Assert.AreEqual(eye,s.Tripods[0].Center);
            var first=s.Tripods[0];
            for(int i=1;i<=2;i++) {s.SetPose(Vector3.right*2*i,0,45);s.ToggleTripod();}
            Assert.AreEqual(2,s.Tripods.Count);Assert.IsFalse(s.Tripods.Contains(first));s.ToggleTripod();Assert.AreEqual(1,s.Tripods.Count);
        }
        [UnityTest] public IEnumerator InjectedTabAndVUseRealCameraAndRestoreBeforeExit()
        {
            var existing=Camera.main;
            var go=new GameObject("现场相机");var cam=go.AddComponent<Camera>();go.tag="MainCamera";
            var classic=new GameObject("经典选关");classic.AddComponent<LevelSelectUI>();
            var inactive=new GameObject("关闭的经典选关");inactive.SetActive(false);inactive.AddComponent<LevelSelectUI>();
            if(existing) existing.enabled=false;
            try
            {
                cam.orthographic=true;cam.orthographicSize=7.2f;cam.nearClipPlane=.33f;cam.farClipPlane=77;cam.fieldOfView=53;
                cam.rect=new Rect(.1f,.2f,.75f,.65f);cam.clearFlags=CameraClearFlags.Depth;cam.backgroundColor=Color.red;cam.cullingMask=19;
                var pos=new Vector3(3,-4,-12);var rot=Quaternion.Euler(7,18,4);cam.transform.SetPositionAndRotation(pos,rot);
                var framing=go.AddComponent<OpticalBenchFraming>();float size=cam.orthographicSize;
                int oldExit=0,exits=0;
                var first=Sanctuary3DModeHost.Launch(1,()=>oldExit++);
                var h=Sanctuary3DModeHost.Launch(7,()=>
                {
                    exits++;Assert.IsNull(Sanctuary3DModeHost.ActiveInstance);Assert.IsTrue(classic.activeSelf);
                    Assert.IsTrue(framing.enabled);Assert.AreEqual(pos,cam.transform.position);Assert.AreEqual(size,cam.orthographicSize);
                });
                Assert.AreEqual(0,oldExit);Assert.IsFalse(first.gameObject.activeSelf);Assert.IsFalse(classic.activeSelf);
                Assert.IsFalse(framing.enabled);Assert.IsFalse(cam.orthographic); Assert.AreEqual(68,cam.fieldOfView);
                Assert.That(cam.nearClipPlane,Is.EqualTo(.08f).Within(.0001f));Assert.AreEqual(180,cam.farClipPlane);
                h.StepInput(new SanctuaryInputFrame{Overlay=true,Blueprint=true},.02f);
                Assert.IsTrue(h.MathOverlayVisible);Assert.IsTrue(h.GetComponentsInChildren<TextMesh>().Length>0);
                Assert.IsTrue(h.TopDownBlueprintView);Assert.IsTrue(cam.orthographic);
                h.StepInput(new SanctuaryInputFrame{Overlay=true,Blueprint=true},.02f);
                Assert.IsFalse(h.MathOverlayVisible);Assert.IsFalse(cam.orthographic);Assert.AreEqual(h.World.OpticalEyePos,cam.transform.position);
                var owned=h.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh).Distinct().ToArray();
                var materials=h.GetComponentsInChildren<MeshFilter>().Select(f=>f.GetComponent<MeshRenderer>().sharedMaterial).Distinct().ToArray();
                h.GetComponentsInChildren<Button>().Single(b=>b.name=="返回主菜单").onClick.Invoke();h.Shutdown();
                Assert.AreEqual(1,exits);Assert.AreEqual(0,oldExit);Assert.IsFalse(inactive.activeSelf);
                Assert.That(Quaternion.Angle(rot,cam.transform.rotation),Is.LessThan(.05f));
                Assert.That(cam.fieldOfView,Is.EqualTo(53).Within(.001f));Assert.AreEqual(77,cam.farClipPlane);
                Assert.AreEqual(.33f,cam.nearClipPlane);Assert.AreEqual(Color.red,cam.backgroundColor);Assert.AreEqual(19,cam.cullingMask);
                Assert.AreEqual(CameraClearFlags.Depth,cam.clearFlags);Assert.AreEqual(new Rect(.1f,.2f,.75f,.65f),cam.rect);
                Assert.AreEqual(CursorLockMode.None,Cursor.lockState);Assert.IsTrue(Cursor.visible);yield return null;
                Assert.IsTrue(owned.All(m=>!m));Assert.IsTrue(materials.All(m=>!m));Assert.IsFalse(h);
                Assert.That(cam.orthographicSize,Is.EqualTo(size).Within(.001f));
            }
            finally
            {
                if(Sanctuary3DModeHost.ActiveInstance) Sanctuary3DModeHost.ActiveInstance.Shutdown();
                if(existing) existing.enabled=true;Object.Destroy(go);Object.Destroy(classic);Object.Destroy(inactive);
            }
        }
        [UnityTest] public IEnumerator EmptySceneCameraAndExternalDestroyAreCleaned()
        {
            var originals=Camera.allCameras.Where(c=>c.CompareTag("MainCamera")).ToArray();
            foreach(var c in originals)c.enabled=false;
            try
            {
                int exits=0;var h=Sanctuary3DModeHost.Launch(4,()=>exits++);
                var c=Camera.main;Assert.IsTrue(c && c.transform.IsChildOf(h.transform));
                h.Shutdown();Assert.AreEqual(1,exits);yield return null;Assert.IsFalse(c);
                h=Sanctuary3DModeHost.Launch(2,()=>exits++);c=Camera.main;Object.Destroy(h.gameObject);
                yield return null;
                Assert.IsNull(Sanctuary3DModeHost.ActiveInstance);Assert.IsFalse(c);Assert.AreEqual(1,exits);
                h=Sanctuary3DModeHost.Launch(1,null);var root=h.gameObject;c=Camera.main;
                Object.Destroy(h);yield return null;yield return null;
                Assert.IsFalse(root);Assert.IsFalse(c);Assert.IsNull(Sanctuary3DModeHost.ActiveInstance);
            }
            finally { foreach(var c in originals) if(c)c.enabled=true; }
        }
        [UnityTest] public IEnumerator VisibleControlsFitAndMeshesHaveSupportedShaders()
        {
            var h=Sanctuary3DModeHost.Launch(1,null);
            for(int i=1;i<=8;i++)
            {
                h.LoadStage(i);h.ApplyReferenceSolutionAndStep();Canvas.ForceUpdateCanvases();
                foreach(var label in h.GetComponentsInChildren<Text>())
                {
                    Assert.AreSame(RuntimeUIBuilder.GetDefaultFont(),label.font);
                    if(!label.enabled || string.IsNullOrEmpty(label.text)) continue;
                    var settings=label.GetGenerationSettings(label.rectTransform.rect.size);
                    using(var generator=new TextGenerator())
                    {
                        generator.Populate(label.text,settings);
                        Assert.That(generator.characterCountVisible,Is.GreaterThanOrEqualTo(label.text.Length),label.text);
                    }
                }
                foreach(var renderer in h.GetComponentsInChildren<MeshRenderer>())
                {
                    var material=renderer.sharedMaterial;Assert.IsNotNull(material);
                    Assert.IsTrue(material.shader.isSupported,material.shader.name);
                    Assert.AreNotEqual("Hidden/InternalErrorShader",material.shader.name);
                }
                yield return null;
            }
        }
    }
}
