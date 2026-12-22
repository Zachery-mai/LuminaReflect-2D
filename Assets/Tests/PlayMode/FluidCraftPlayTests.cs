// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.GameplayLogic.FluidCraft;
using Lumina.LevelsUI;
using Lumina.LevelsUI.FluidCraft;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从锁定宿主入口驱动真实场景，检查全部画板、渲染资源、导航及状态归还。</summary>
    public sealed class FluidCraftPlayTests
    {
        [UnityTearDown]
        public IEnumerator CloseHost()
        {
            if(FluidCraftModeHost.ActiveInstance)FluidCraftModeHost.ActiveInstance.Shutdown();
            yield return null;
        }

        private static Button Button(FluidCraftModeHost host,string name)=>
            host.GetComponentsInChildren<Button>().Single(b=>b.name==name);

        private static void CheckText(FluidCraftModeHost host)
        {
            Canvas.ForceUpdateCanvases();
            var labels=host.GetComponentsInChildren<Text>();
            Assert.Greater(labels.Length,10);
            foreach(var t in labels)
            {
                Assert.AreSame(RuntimeUIBuilder.GetDefaultFont(),t.font,t.text);
                Assert.LessOrEqual(t.preferredWidth,t.rectTransform.rect.width+1,t.text);
                Assert.LessOrEqual(t.preferredHeight,t.rectTransform.rect.height+1,t.text);
                Assert.GreaterOrEqual(t.cachedTextGenerator.characterCountVisible,t.text.TrimEnd().Length,t.text);
            }
        }

        [UnityTest]
        public IEnumerator AllTenBoardsWaitThenReplayAndReportExactlyOnce()
        {
            int reports=0, lastStage=-1,lastStars=0,lastStrokes=-1;
            var host=FluidCraftModeHost.Launch(0,null,(stage,stars,count)=>{
                reports++; lastStage=stage; lastStars=stars; lastStrokes=count;
            });
            for(int stage=0;stage<=FluidCraftModeHost.StageCount;stage++)
            {
                host.LoadStage(stage);
                Assert.AreEqual(stage,host.CurrentStage);Assert.IsFalse(host.IsCleared);
                yield return new WaitForSecondsRealtime(2.05f);
                Assert.IsFalse(host.IsCleared,"未落笔时误通第 "+stage+" 关");
                host.ApplyReferenceSolutionAndStep(2.0f);
                CheckText(host);
                if(stage==0)
                {
                    Assert.IsFalse(host.IsCleared);Assert.AreEqual(1f,host.RemainingInkRatio);
                    Assert.AreEqual(0,reports);continue;
                }
                Assert.IsTrue(host.IsCleared,"参考解第 "+stage+" 关");
                Assert.That(host.RemainingInkRatio,Is.InRange(.00001f,1));
                Assert.AreEqual(stage,lastStage);Assert.That(lastStars,Is.InRange(1,3));Assert.Greater(lastStrokes,0);
                if(stage==9)Assert.AreEqual(3,lastStars);
                host.ApplyReferenceSolutionAndStep();yield return null;
                Assert.AreEqual(stage,reports,"同次载入重复上报");
            }
        }

        [UnityTest]
        public IEnumerator SandboxToolbarSelectorOverlayAndGlassHaveRealEffects()
        {
            int reports=0;
            var host=FluidCraftModeHost.Launch(0,null,(s,n,c)=>reports++);
            var camera=Camera.main;
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay,host.GetComponentInChildren<Canvas>().renderMode);
            Button(host,"艺术展演").onClick.Invoke();
            Button(host,"水滴重力").onClick.Invoke();yield return null;
            Assert.AreEqual(1,host.RemainingInkRatio);
            Assert.IsTrue(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("重力 开")));
            Button(host,"选关").onClick.Invoke();yield return null;
            CheckText(host);
            Button(host,"第 2 关  双色立交光桥").onClick.Invoke();
            host.ApplyReferenceSolutionAndStep();
            var filters=host.GetComponentsInChildren<MeshFilter>();
            var glass=filters.Single(f=>f.name=="玻璃与凝露").sharedMesh;
            Assert.Greater(glass.vertexCount,150);
            Assert.AreEqual(glass.vertexCount,glass.colors32.Length);
            Assert.Less(glass.bounds.min.z,-.5f,"后画光纤应跨越第一条光纤");
            Assert.IsTrue(glass.colors32.Any(c=>c.a>0 && c.a<255));
            var mesh=filters.Single(f=>f.name=="光路与法线").sharedMesh;
            int before=mesh.vertexCount;host.ToggleMathOverlay();
            Assert.Greater(mesh.vertexCount,before);host.ToggleMathOverlay();Assert.AreEqual(before,mesh.vertexCount);
            var pos=camera.transform.position;var rot=camera.transform.rotation;
            host.ToggleMacro3DGlassView();Assert.IsFalse(camera.orthographic);
            Assert.Greater(Quaternion.Angle(rot,camera.transform.rotation),10);
            host.ToggleMacro3DGlassView();Assert.IsTrue(camera.orthographic);
            Assert.AreEqual(pos,camera.transform.position);Assert.AreEqual(rot,camera.transform.rotation);
            foreach(var renderer in host.GetComponentsInChildren<MeshRenderer>())
                Assert.Contains(renderer.sharedMaterial.shader.name,new[]{"Sprites/Default","Lumina/LaserBeam2D"});
            Assert.AreEqual(1,reports);CheckText(host);
        }

        [UnityTest]
        public IEnumerator HintButtonTracesEveryReferenceStrokeWithoutSpendingInk()
        {
            int calls=0,stars=0;
            var host=FluidCraftModeHost.Launch(0,null,(_,score,count)=>{ calls++; stars=score; });
            var hint=Button(host,"提示");
            MeshFilter Ghost() => host.GetComponentsInChildren<MeshFilter>().SingleOrDefault(m=>m.name=="画布幽灵提示");
            for(int stage=0;stage<=FluidCraftModeHost.StageCount;stage++)
            {
                host.LoadStage(stage);
                Assert.AreEqual(0,host.HintStage); Assert.IsFalse(host.UsedHint); Assert.IsNull(Ghost());
                hint.onClick.Invoke();
                Assert.AreEqual(1,host.HintStage); Assert.AreEqual(stage!=0,host.UsedHint); Assert.IsNull(Ghost());
                Assert.IsTrue(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(FluidCraftStages.Ideas[stage])));
                CheckText(host);
                hint.onClick.Invoke();
                Assert.AreEqual(2,host.HintStage); Assert.IsFalse(host.IsCleared); Assert.AreEqual(1f,host.RemainingInkRatio);
                var mesh=Ghost(); Assert.IsNotNull(mesh);
                var shader=mesh.GetComponent<MeshRenderer>().sharedMaterial.shader;
                Assert.IsTrue(shader.isSupported); Assert.AreNotEqual("Hidden/InternalErrorShader",shader.name);
                Assert.IsTrue(mesh.sharedMesh.colors32.All(c=>c.a>0 && c.a<255));
                var vertices=mesh.sharedMesh.vertices;
                void NearInk(Vector2 point) => Assert.IsTrue(vertices.Any(p=>Vector2.Distance(p,point)<.22f),
                    $"第 {stage} 关缺少参考轮廓 {point}");
                var reference=FluidCraftStages.Create(stage); FluidCraftStages.Paint(stage,reference);
                foreach(var stroke in reference.Strokes)
                {
                    foreach(var p in stroke.Points) NearInk(p);
                    if(stroke.Tool==CraftTool.Water || stroke.Tool==CraftTool.Fog)
                        foreach(var d in new[]{Vector2.right,Vector2.left,Vector2.up,Vector2.down})
                            NearInk(stroke.Points[0]+d*stroke.Radius);
                }
                CheckText(host);
                foreach(var t in host.GetComponentsInChildren<Text>().Where(t=>t.text.Contains("提示")))
                    Assert.IsTrue(t.text.Where(c=>!char.IsWhiteSpace(c)).All(t.font.HasCharacter),t.text);
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(host.transform,hint.transform);
                foreach(var other in host.GetComponentsInChildren<Button>().Where(b=>b!=hint))
                    Assert.IsFalse(bounds.Intersects(RectTransformUtility.CalculateRelativeRectTransformBounds(host.transform,other.transform)),other.name);
                hint.onClick.Invoke();
                Assert.AreEqual(0,host.HintStage); Assert.IsNull(Ghost()); Assert.AreEqual(stage!=0,host.UsedHint);
                reference.Step(2);
                host.ApplyReferenceSolutionAndStep();
                Assert.AreEqual(stage,calls);
                if(stage!=0)
                {
                    Assert.AreEqual(Mathf.Min(reference.Stars,2),stars);
                    Assert.IsTrue(host.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("已通关 "+stars+" 星")));
                }
                yield return null;
            }
            host.LoadStage(9); Assert.IsFalse(host.UsedHint);
            host.CycleHint(); host.ApplyReferenceSolutionAndStep(); Assert.AreEqual(2,stars);
            host.CycleHint(); Assert.IsNotNull(Ghost());
            host.LoadStage(9); Assert.IsNull(Ghost()); Assert.IsFalse(host.UsedHint); Assert.AreEqual(0,host.HintStage);
            host.ApplyReferenceSolutionAndStep(); Assert.AreEqual(3,stars);
        }

        [UnityTest]
        public IEnumerator SandboxExhibitButtonPreservesPlayerArtworkAcrossUndoAndRedo()
        {
            int reports=0;
            var host=FluidCraftModeHost.Launch(0,null,(s,n,c)=>reports++);
            // 宿主公开契约固定，测试只读取其内部工作台，按钮仍走真实 HUD 回调。
            var property=typeof(FluidCraftModeHost).GetProperty("Board",
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var board=(FluidWorkbench)property.GetValue(host);
            Assert.IsTrue(board.Draw(CraftTool.Quartz,new[]{Vector2.up,Vector2.one},.26f));
            Assert.IsTrue(board.Draw(CraftTool.Water,new[]{Vector2.right*2},.65f));
            var player=board.Strokes.ToArray();
            var defaults=board.World.Sources.Select(s=>s.Position).ToArray();
            var source=board.World.Sources[0];
            var brush=new FluidBrush();
            var camera=Camera.main;
            brush.Handle(new OpticalInputFrame { HasMouse=true, LeftDown=true, LeftHeld=true,
                MousePosition=camera.WorldToScreenPoint(source.Position) },board,camera,null,null,null);
            Vector2 destination=source.Position+Vector2.one;
            brush.Handle(new OpticalInputFrame { HasMouse=true, LeftUp=true,
                MousePosition=camera.WorldToScreenPoint(destination) },board,camera,null,null,null);
            Assert.Less(Vector2.Distance(source.Position,destination),.001f);
            var moved=board.World.Sources.Select(s=>s.Position).ToArray();

            Button(host,"艺术展演").onClick.Invoke(); yield return null;
            Assert.AreSame(board,property.GetValue(host));
            var preset=board.Strokes.ToArray();
            Assert.AreEqual(4,preset.Length); Assert.AreEqual(3,board.StrokeCount);
            Assert.IsNotEmpty(board.World.Beams);
            CollectionAssert.AreEqual(defaults,board.World.Sources.Select(s=>s.Position));
            CheckText(host);

            Button(host,"撤销").onClick.Invoke(); yield return null;
            CollectionAssert.AreEqual(player,board.Strokes);
            CollectionAssert.AreEqual(moved,board.World.Sources.Select(s=>s.Position));
            Assert.AreEqual(1,board.World.Water.Drops.Count); CheckText(host);
            Button(host,"撤销").onClick.Invoke();
            CollectionAssert.AreEqual(new[]{player[0]},board.Strokes);
            Assert.IsEmpty(board.World.Water.Drops);
            Button(host,"重做").onClick.Invoke();
            CollectionAssert.AreEqual(player,board.Strokes);
            Button(host,"重做").onClick.Invoke(); yield return null;
            CollectionAssert.AreEqual(preset,board.Strokes);
            CollectionAssert.AreEqual(defaults,board.World.Sources.Select(s=>s.Position));
            Assert.AreEqual(1f,host.RemainingInkRatio); Assert.IsFalse(host.IsCleared);
            Assert.AreEqual(0,reports); CheckText(host);
        }

        [UnityTest]
        public IEnumerator PointerProjectionHonorsUiAndDragsSandboxLightsInBothViews()
        {
            var host=FluidCraftModeHost.Launch(0,null);
            var camera=Camera.main; var b=FluidCraftStages.Create(0);var brush=new FluidBrush();
            bool blocked=true,reset=false,overlay=false;
            void Frame(Vector2 world,bool down=false,bool held=false,bool up=false,bool undo=false,bool redo=false,bool shortcuts=false)
            {
                var f=new OpticalInputFrame {HasMouse=true,MousePosition=camera.WorldToScreenPoint(world),
                    LeftDown=down,LeftHeld=held,LeftUp=up,Undo=undo,Redo=redo,Tab=shortcuts,R=shortcuts && overlay};
                brush.Handle(f,b,camera,_=>blocked,()=>reset=true,()=>overlay=true);
            }
            foreach(bool macro in new[]{false,true})
            {
                if(macro)host.ToggleMacro3DGlassView();
                var source=b.World.Sources[0];Vector2 old=source.Position;
                blocked=true;Frame(old,true,true);Frame(old+Vector2.up,up:true);Assert.AreEqual(old,source.Position);
                blocked=false;Frame(old,true,true);Frame(old+Vector2.up*.5f,up:true);
                Assert.That((source.Position-old-Vector2.up*.5f).magnitude,Is.LessThan(.001f));
            }
            Frame(Vector2.zero,true,true);Frame(Vector2.right,held:true);
            Assert.Greater(brush.ReservedInk,0);Frame(Vector2.right,up:true);
            Assert.AreEqual(1,b.World.Fibers.Count);Frame(Vector2.zero,undo:true);Assert.IsEmpty(b.World.Fibers);
            Frame(Vector2.zero,redo:true);Assert.AreEqual(1,b.World.Fibers.Count);
            Frame(Vector2.zero,shortcuts:true);Frame(Vector2.zero,shortcuts:true);Assert.IsTrue(reset && overlay);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReplacementDirectShutdownAndDestructionRestoreBorrowedState()
        {
            var original=Camera.main;var camera=original;
            if(!camera)
            {
                var cameraObject=new GameObject("工坊相机探针");cameraObject.tag="MainCamera";
                camera=cameraObject.AddComponent<Camera>();
            }
            var pos=camera.transform.position;var rot=camera.transform.rotation;var ortho=camera.orthographic;
            var size=camera.orthographicSize;var fov=camera.fieldOfView;var near=camera.nearClipPlane;
            var far=camera.farClipPlane;var flags=camera.clearFlags;var bg=camera.backgroundColor;
            var mask=camera.cullingMask;var rect=camera.rect;var events=EventSystem.current;
            var classic=new GameObject("经典组件探针");
            var panel=classic.AddComponent<VictoryPanelUI>();
            var input=classic.AddComponent<OpticalInputController>();input.enabled=false;
            var canvas=new GameObject("Gameplay HUD",typeof(RectTransform),typeof(Canvas));
            canvas.transform.SetParent(classic.transform,false);
            var lab=new GameObject("Optics laboratory");lab.transform.SetParent(classic.transform,false);
            int exits=0;
            try
            {
                var first=FluidCraftModeHost.Launch(8,()=>exits++);
                var second=FluidCraftModeHost.Launch(2,()=>exits++);
                Assert.IsFalse(first.gameObject.activeSelf);Assert.AreSame(second,FluidCraftModeHost.ActiveInstance);
                Assert.IsFalse(panel.enabled || input.enabled || lab.activeSelf || canvas.activeSelf);
                Assert.IsTrue(camera.gameObject.activeInHierarchy);
                if(events)Assert.IsTrue(events.gameObject.activeInHierarchy);
                second.ToggleMacro3DGlassView();var meshes=second.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh).ToArray();
                var materials=second.GetComponentsInChildren<MeshRenderer>().Select(r=>r.sharedMaterial).ToArray();
                second.Shutdown();second.Shutdown();
                yield return null;yield return null;
                Assert.IsNull(FluidCraftModeHost.ActiveInstance);
                Assert.IsTrue(meshes.All(m=>!m) && materials.All(m=>!m));
                Assert.IsTrue(lab.activeSelf && canvas.activeSelf && panel.enabled);Assert.IsFalse(input.enabled);
                var third=FluidCraftModeHost.Launch(0,()=>exits++);Object.Destroy(third.gameObject);yield return null;
                Assert.AreEqual(0,exits); Assert.IsNull(FluidCraftModeHost.ActiveInstance);
                Assert.AreSame(camera,Camera.main); Assert.AreEqual(pos,camera.transform.position);
                Assert.AreEqual(rot,camera.transform.rotation);Assert.AreEqual(ortho,camera.orthographic);
                Assert.AreEqual(size,camera.orthographicSize);Assert.AreEqual(fov,camera.fieldOfView);
                Assert.AreEqual(near,camera.nearClipPlane);Assert.AreEqual(far,camera.farClipPlane);
                Assert.AreEqual(flags,camera.clearFlags);Assert.AreEqual(bg,camera.backgroundColor);
                Assert.AreEqual(mask,camera.cullingMask);Assert.AreEqual(rect,camera.rect);
                var menu=FluidCraftModeHost.Launch(0,()=>{
                    Assert.IsNull(FluidCraftModeHost.ActiveInstance); Assert.IsTrue(panel.enabled);exits++;
                });
                Button(menu,"返回主菜单").onClick.Invoke();Assert.AreEqual(1,exits);
            }
            finally {Object.Destroy(classic);if(!original && camera)Object.Destroy(camera.gameObject);}
        }

        [UnityTest]
        public IEnumerator HeadlessCameraBelongsToTheHost()
        {
            var tagged=GameObject.FindGameObjectsWithTag("MainCamera");
            foreach(var go in tagged)go.tag="Untagged";
            try
            {
                var host=FluidCraftModeHost.Launch(0,null);
                Assert.IsTrue(Camera.main.transform.IsChildOf(host.transform));
                host.Shutdown();yield return null;
                Assert.IsFalse(Camera.main);Assert.IsNull(GameObject.Find("FluidCraft Root"));
            }
            finally {foreach(var go in tagged)if(go)go.tag="MainCamera";}
        }
    }
}
