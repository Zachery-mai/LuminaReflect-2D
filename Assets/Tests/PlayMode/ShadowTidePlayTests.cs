// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lumina.GameplayLogic.ShadowTide;
using Lumina.LevelsUI;
using Lumina.LevelsUI.ShadowTide;
using Lumina.OpticsCore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从锁定宿主和实际按钮驱动战斗，核验经典场景交接、光路构筑与十二波结算。</summary>
    public sealed class ShadowTidePlayTests
    {
        readonly List<GameObject> fixtures=new List<GameObject>();
        GameObject Fixture(string name)
        {
            var go=new GameObject(name); fixtures.Add(go); return go;
        }
        static Button ButtonNamed(ShadowTideModeHost host,string caption) =>
            host.GetComponentsInChildren<Button>().Single(b=>b.name==caption);

        [UnityTearDown]
        public IEnumerator Clean()
        {
            if(ShadowTideModeHost.ActiveInstance) ShadowTideModeHost.ActiveInstance.Shutdown();
            foreach(var go in fixtures) if(go) { go.SetActive(false); Object.Destroy(go); }
            fixtures.Clear(); yield return null;
        }

        [UnityTest]
        public IEnumerator AllCoresLaunchImmediatelyAndRestoreTheExactSceneState()
        {
            var scene=Fixture("原场景组件"); scene.SetActive(false);
            var loader=scene.AddComponent<LevelLoader>(); scene.SetActive(true);
            var child=Fixture("已生成关卡"); child.transform.SetParent(scene.transform);
            var inactive=Fixture("原本隐藏"); inactive.transform.SetParent(scene.transform); inactive.SetActive(false);
            var canvas=Fixture("原场景画布").AddComponent<Canvas>();
            var menu=Fixture("原本停用的菜单").AddComponent<MainMenuUI>(); menu.enabled=false;
            Camera cam=Camera.main;
            if(!cam)
            {
                var go=Fixture("原工作相机"); go.tag="MainCamera"; cam=go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(new Vector3(1,3,-17),Quaternion.Euler(3,2,17));
                cam.orthographic=false; cam.orthographicSize=7.25f; cam.backgroundColor=Color.magenta;
                cam.clearFlags=CameraClearFlags.Depth; cam.cullingMask=0x183;
            }
            var p=cam.transform.position; var q=cam.transform.rotation; var color=cam.backgroundColor;
            float size=cam.orthographicSize; bool ortho=cam.orthographic; var flags=cam.clearFlags; int mask=cam.cullingMask;
            for(int core=1;core<=3;core++)
            {
                var host=ShadowTideModeHost.Launch(core,null);
                Assert.AreSame(host,ShadowTideModeHost.ActiveInstance); Assert.AreEqual(1,host.CurrentWave);
                Assert.AreEqual(100,host.CoreShield); Assert.IsFalse(host.IsAwaitingRelicChoice);
                Assert.IsFalse(loader.enabled); Assert.IsFalse(child.activeSelf); Assert.IsFalse(canvas.gameObject.activeSelf);
                Assert.IsTrue(cam.orthographic); Assert.AreEqual(Quaternion.identity,cam.transform.rotation);
                host.StepBattle(1); Assert.That(host.CoreShield,Is.GreaterThan(0));
                Assert.That(host.Simulation.Field.Tracer.Segments.Count,Is.GreaterThan(0));
                foreach(var renderer in host.GetComponentsInChildren<MeshRenderer>())
                {
                    var shader=renderer.sharedMaterial.shader;
                    Assert.IsTrue(shader.isSupported); Assert.That(shader.name,Does.Not.Contain("Error"));
                }
                var rays=host.Simulation.Sources;
                var expected=core==1?new[]{LaserColor.White,LaserColor.White}:core==2?
                    new[]{LaserColor.Cyan,LaserColor.Red}:new[]{LaserColor.Red,LaserColor.Green,LaserColor.Blue};
                CollectionAssert.AreEqual(expected,rays.Select(r=>r.Color).ToArray());
                host.Shutdown(); host.Shutdown();
                Assert.IsNull(ShadowTideModeHost.ActiveInstance); Assert.IsFalse(host.gameObject.activeSelf);
                Assert.IsTrue(loader.enabled); Assert.IsTrue(child.activeSelf); Assert.IsFalse(inactive.activeSelf);
                Assert.IsFalse(menu.enabled); Assert.IsTrue(canvas.gameObject.activeSelf);
                Assert.AreEqual(p,cam.transform.position); Assert.AreEqual(q,cam.transform.rotation);
                Assert.AreEqual(color,cam.backgroundColor); Assert.AreEqual(size,cam.orthographicSize);
                Assert.AreEqual(ortho,cam.orthographic); Assert.AreEqual(flags,cam.clearFlags); Assert.AreEqual(mask,cam.cullingMask);
            }
            scene.SetActive(false); yield return null;
        }

        [UnityTest]
        public IEnumerator EmptySceneCameraIsOwnedAndReplacementDisposesTheOldRoot()
        {
            var cameras=Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Where(c=>c.enabled && c.CompareTag("MainCamera")).ToArray();
            foreach(var c in cameras) c.enabled=false;
            try
            {
                var first=ShadowTideModeHost.Launch(-5,null);
                Assert.AreEqual(1,first.Simulation.Archetype);
                Assert.IsTrue(Camera.main.transform.IsChildOf(first.transform));
                var oldMesh=first.GetComponentInChildren<MeshFilter>().sharedMesh;
                var next=ShadowTideModeHost.Launch(99,null); Assert.AreEqual(3,next.Simulation.Archetype);
                Assert.IsFalse(first.gameObject.activeSelf); Assert.AreSame(next,ShadowTideModeHost.ActiveInstance);
                Object.Destroy(next.gameObject); yield return null;
                Assert.IsTrue(!oldMesh); Assert.IsNull(ShadowTideModeHost.ActiveInstance); Assert.IsNull(Camera.main);
            }
            finally { foreach(var c in cameras) if(c) c.enabled=true; }
        }

        [UnityTest]
        public IEnumerator TacticalGuideTracksLiveFieldAndDraftWithoutChangingWaveRewards()
        {
            var rewards=new List<int>();
            for (int run=0;run<2;run++)
            {
                var host=ShadowTideModeHost.Launch(1,null,(_,s,points)=>{ rewards.Add(s); rewards.Add(points); });
                var guide=host.transform.Find("战术幽灵");
                var tip=host.GetComponentsInChildren<Text>(true).Single(t=>t.transform.parent.name=="战术建议");
                Assert.IsFalse(host.TacticalGuideVisible || guide.gameObject.activeInHierarchy);
                if (run==1)
                {
                    ButtonNamed(host,"战术幽灵指引").onClick.Invoke();
                    Assert.IsTrue(host.TacticalGuideVisible && guide.gameObject.activeInHierarchy);
                    Assert.Greater(guide.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount,0);
                    Assert.That(tip.text,Does.Contain("石像鬼"));
                    var mesh=guide.GetComponentInChildren<MeshFilter>().sharedMesh;
                    var mirror=mesh.vertices;
                    ButtonNamed(host,"遗物槽 2").onClick.Invoke(); Assert.That(tip.text,Does.Contain("牛顿"));
                    Assert.AreNotEqual(mirror[0],mesh.vertices[0]);
                    var field=host.Simulation.Field;
                    var ghost=field.Spawn(AnomalyKind.SpectralPhaseGhost,new Vector2(-5,2),LaserColor.Blue);
                    host.StepBattle(1); Assert.That(tip.text,Does.Contain("纯蓝光"));
                    field.Anomalies.Remove(ghost);
                    host.ToggleTacticalGuide(); Assert.IsFalse(guide.gameObject.activeInHierarchy);
                    host.ToggleTacticalGuide();
                }
                else host.StepBattle(1);
                host.StepBattle(4000); Assert.IsTrue(host.IsAwaitingRelicChoice);
                host.Simulation.GuidePose(-1,1,out var expected,out _);
                int slot=host.Simulation.Field.Relics.Count;
                if (run==1)
                {
                    var choice=host.GetComponentsInChildren<Button>().Where(b=>b.name=="选择装配").ElementAt(1);
                    var trigger=choice.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                    trigger.OnSelect(null);
                    Assert.IsTrue(guide.gameObject.activeInHierarchy && tip.text.Contains("预览"));
                    CheckGuideText(host);
                }
                host.SelectRelicChoice(1);
                Assert.AreEqual(expected,host.Simulation.Field.Relics[slot].Position);
                if (run==1)
                {
                    Assert.That(tip.text,Does.Contain("盾卫"));
                    CheckGuideText(host);
                }
                host.Shutdown();
            }
            Assert.AreEqual(4,rewards.Count);
            CollectionAssert.AreEqual(rewards.Take(2).ToArray(),rewards.Skip(2).ToArray());
            yield return null;
        }

        static void CheckGuideText(ShadowTideModeHost host)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var t in host.GetComponentsInChildren<Text>())
            {
                Assert.LessOrEqual(t.preferredHeight,t.rectTransform.rect.height+1,t.text);
                if (t.transform.parent.name=="战术建议" || t.transform.parent.name=="战术幽灵指引")
                    Assert.GreaterOrEqual(t.cachedTextGenerator.characterCountVisible,t.text.Length,t.text);
            }
        }

        [UnityTest]
        public IEnumerator FirstWavePetrificationPauseAndDraftAreDrivenByTheLiveField()
        {
            var host=ShadowTideModeHost.Launch(1,null);
            host.StepBattle(1); var field=host.Simulation.Field;
            Assert.IsTrue(field.Anomalies.Any(a=>a.Kind==AnomalyKind.StatueGargoyle && a.IsPetrified));
            ButtonNamed(host,"战术暂停 [Space]").onClick.Invoke(); float time=host.Simulation.Time;
            host.StepBattle(50); Assert.IsTrue(host.IsTacticalPaused); Assert.AreEqual(time,host.Simulation.Time);
            ButtonNamed(host,"战术暂停 [Space]").onClick.Invoke(); host.StepBattle(4000);
            Assert.IsTrue(host.IsAwaitingRelicChoice); Assert.AreEqual(1,host.CurrentWave);
            Assert.IsEmpty(field.Anomalies); Assert.AreEqual(3,host.Simulation.Choices.Distinct().Count());
            var choose=host.GetComponentsInChildren<Button>().Where(b=>b.name=="选择装配").ToArray();
            Assert.AreEqual(3,choose.Length);
            var card=(RectTransform)choose[0].transform.parent;
            Assert.That(card.rect.width,Is.GreaterThanOrEqualTo(420)); Assert.That(card.rect.height,Is.GreaterThanOrEqualTo(380));
            Canvas.ForceUpdateCanvases();
            foreach(var label in card.parent.GetComponentsInChildren<Text>())
            {
                Assert.AreSame(RuntimeUIBuilder.GetDefaultFont(),label.font);
                Assert.That(label.preferredHeight,Is.LessThanOrEqualTo(label.rectTransform.rect.height+1),label.text);
            }
            int before=field.Relics.Count; var expected=host.Simulation.Choices[0];
            host.SelectRelicChoice(-1); Assert.IsTrue(host.IsAwaitingRelicChoice);
            host.SelectRelicChoice(0);
            Assert.AreEqual(2,host.CurrentWave); Assert.IsFalse(host.IsAwaitingRelicChoice);
            Assert.That(field.Relics.Count,Is.GreaterThan(before)); Assert.AreEqual(expected,field.Relics[before].Kind);
            Assert.That(field.Relics[before].Position.magnitude,Is.GreaterThan(1));
            host.Shutdown(); yield return null;
        }

        [UnityTest]
        public IEnumerator SurvivingGhostDrainsShieldAndRetryDeploysAFreshCore()
        {
            int exits=0;
            var host=ShadowTideModeHost.Launch(1,()=>exits++);
            host.Simulation.Field.Spawn(AnomalyKind.SpectralPhaseGhost,new Vector2(.12f,.12f),LaserColor.Blue);
            host.StepBattle(1000);
            Assert.IsTrue(host.IsGameOver); Assert.AreEqual(0,host.CoreShield);
            Assert.IsFalse(host.IsVictory); Assert.IsFalse(host.IsAwaitingRelicChoice);
            ButtonNamed(host,"重新部署挑战").onClick.Invoke();
            var fresh=ShadowTideModeHost.ActiveInstance;
            Assert.AreNotSame(host,fresh); Assert.IsFalse(host.gameObject.activeSelf);
            Assert.AreEqual(1,fresh.CurrentWave); Assert.AreEqual(100,fresh.CoreShield); Assert.AreEqual(0,exits);
            fresh.Shutdown(); yield return null;
        }

        [UnityTest]
        public IEnumerator DeterministicTwelveWaveCampaignReportsEachClearAndEntersEndless()
        {
            var waves=new List<int>(); int stars=0,score=0,exits=0;
            var host=ShadowTideModeHost.Launch(3,()=>exits++,(wave,s,points)=>{waves.Add(wave); stars=s; score=points;});
            host.ToggleMathOverlay(); Assert.IsTrue(host.IsMathOverlayVisible);
            host.ToggleMathOverlay(); Assert.IsFalse(host.IsMathOverlayVisible);
            for(int wave=1;wave<=12;wave++)
            {
                Assert.AreEqual(wave,host.CurrentWave); host.StepBattle(8000);
                Assert.IsFalse(host.IsGameOver); Assert.That(host.CoreShield,Is.GreaterThan(0));
                Assert.IsEmpty(host.Simulation.Field.Anomalies); Assert.AreEqual(wave,waves.Count);
                if(wave<12) { Assert.IsTrue(host.IsAwaitingRelicChoice); host.SelectRelicChoice(0); }
            }
            Assert.IsTrue(host.IsVictory); Assert.IsFalse(host.IsAwaitingRelicChoice);
            CollectionAssert.AreEqual(Enumerable.Range(1,12).ToArray(),waves);
            Assert.That(stars,Is.InRange(1,3)); Assert.That(score,Is.EqualTo(host.Score).And.GreaterThan(0));
            host.StepBattle(100); Assert.AreEqual(12,waves.Count);
            ButtonNamed(host,"继续无尽守望").onClick.Invoke(); Assert.AreEqual(13,host.CurrentWave); Assert.IsFalse(host.IsVictory);
            host.StepBattle(2); Assert.IsNotEmpty(host.Simulation.Field.Anomalies);
            ButtonNamed(host,"退出返回").onClick.Invoke(); Assert.AreEqual(1,exits); Assert.IsNull(ShadowTideModeHost.ActiveInstance);
            yield return null;
        }
    }
}
