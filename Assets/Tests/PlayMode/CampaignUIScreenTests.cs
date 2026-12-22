// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.RenderingVFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>从正式入口穿过真实界面射线和按钮，以隔离存档验证完整单局及跨场景导航。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        private GameFlowManager flow;
        private SaveSystem playerSave;
        private string directory;
        private bool ownedFlow;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            ownedFlow=!Object.FindFirstObjectByType<GameFlowManager>();
            flow=GameFlowManager.Instance;
            playerSave=flow.Save;
            directory=Path.Combine(Application.temporaryCachePath,"lumina-ui-"+Guid.NewGuid().ToString("N"));
            flow.UseSave(new SaveSystem(Path.Combine(directory,"save.json")));
            flow.OpenMainMenu();
            yield return WaitForScene(GameFlowManager.MainMenuScene);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (flow) flow.UseSave(playerSave);
            Time.timeScale=1;
            if (ownedFlow && flow) Object.Destroy(flow.gameObject);
            // 重新加载 TestRunner 的临时启动场景会启动第二个测试运行器。
            var used=SceneManager.GetActiveScene();
            var clean=SceneManager.CreateScene("Restored test world");
            SceneManager.SetActiveScene(clean);
            yield return SceneManager.UnloadSceneAsync(used);
            if (Directory.Exists(directory)) Directory.Delete(directory,true);
        }

        [UnityTest]
        public IEnumerator ReplacingMainMenuReleasesItsControlsAndRebuildsTheSelectionPage()
        {
            var menu=Object.FindFirstObjectByType<MainMenuUI>();
            var owner=menu.gameObject;
            Click("设置");
            menu.enabled=false;
            Assert.IsEmpty(owner.GetComponentsInChildren<Button>());
            menu.enabled=true;
            yield return null;
            Assert.IsFalse(GameObject.Find("Settings"));
            Click("关卡选择");
            Assert.IsTrue(ButtonNamed("Level 1").interactable);
            Object.Destroy(menu);
            yield return null;
            yield return null;
            Assert.IsEmpty(owner.GetComponentsInChildren<Canvas>(true));
            owner.AddComponent<MainMenuUI>();
            yield return null;
            yield return null;
            Click("关卡选择");
            yield return null;
            Assert.IsTrue(ButtonNamed("Level 1").interactable);
            Assert.AreEqual(1,owner.GetComponentsInChildren<Canvas>(true).Length);
        }

        [UnityTest]
        public IEnumerator NavigateSettingsChaptersPlayVictoryAndLab()
        {
            var menu=Object.FindFirstObjectByType<MainMenuUI>();
            Assert.IsTrue(menu);
            var scaler=menu.GetComponentInChildren<CanvasScaler>();
            Assert.AreEqual(new Vector2(1920,1080),scaler.referenceResolution);
            Assert.IsTrue(RuntimeUIBuilder.GetDefaultFont().HasCharacter('光'),"游戏字体缺少中文");
            Assert.IsNotNull(EventSystem.current.currentInputModule);
            var diagram=GameObject.Find("Optical path diagram").GetComponent<CanvasRenderer>();
            Assert.IsTrue(diagram && diagram.GetMesh().vertexCount>100,"主菜单光学示意图未绘制");
            yield return Preview("main-menu");
            ButtonNamed("设置").Select();
            Click("设置");
            yield return null;
            yield return Preview("settings");
            Assert.IsFalse(ButtonNamed("开始游戏").IsInteractable());
            ExecuteEvents.Execute(ButtonNamed("关卡选择").gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
            var volume=Object.FindFirstObjectByType<Slider>();
            Assert.IsTrue(volume);
            volume.value=.3f;
            Assert.That(flow.Save.Volume,Is.EqualTo(.3f).Within(.001f));
            Click("完成");
            Assert.AreSame(ButtonNamed("设置").gameObject,EventSystem.current.currentSelectedGameObject);
            Click("关卡选择");
            yield return null;
            for (int i=1;i<=12;i++) Assert.AreEqual(i==1,ButtonNamed("Level "+i).interactable);
            Click("演示模式");
            Assert.IsTrue(ButtonNamed("Level 12").interactable);
            Click("演示模式");
            Assert.IsFalse(ButtonNamed("Level 12").interactable);
            yield return Preview("level-select");
            Click("Level 1");
            yield return WaitForScene(GameFlowManager.GameplayScene);

            var loader=Object.FindFirstObjectByType<LevelLoader>();
            var hud=Object.FindFirstObjectByType<GameplayHUD>();
            Assert.AreEqual(1,loader.Current.id);
            var input=loader.GetComponent<OpticalInputController>();
            Assert.IsFalse(ButtonNamed("撤销").interactable);
            Click("关闭");
            Click("遥测   F1");
            Assert.IsTrue(hud.TelemetryVisible);
            Click("遥测   F1");
            Click("暂停   Esc");
            yield return null;
            Assert.IsTrue(hud.IsPaused);
            Assert.IsFalse(input.enabled);
            Assert.IsFalse(ButtonNamed("幽灵提示").IsInteractable());
            Assert.AreEqual(0,Time.timeScale);
            yield return Preview("pause");
            Click("继续游戏");
            Assert.IsFalse(hud.IsPaused);
            Assert.IsTrue(input.enabled);
            Assert.AreEqual(1,Time.timeScale);
            yield return Preview("gameplay");

            loader.Simulation.ApplySolutionForValidation();
            Physics2D.SyncTransforms();
            loader.Simulation.Tick(.7f);
            Assert.IsTrue(hud.GetComponent<VictoryPanelUI>().IsOpen);
            Assert.AreEqual(3,flow.Save.GetStars(1));
            hud.enabled=false;
            Assert.IsTrue(input.enabled);
            hud.enabled=true;
            Assert.IsTrue(hud.GetComponent<VictoryPanelUI>().IsOpen);
            Assert.IsFalse(input.enabled);
            yield return Preview("victory");
            Click("下一关");
            Assert.AreEqual(2,loader.Current.id);
            Assert.IsFalse(hud.GetComponent<VictoryPanelUI>().IsOpen);
            Assert.IsTrue(input.enabled);
            Click("暂停   Esc");
            yield return null;
            Click("返回选关");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            Assert.IsTrue(ButtonNamed("Level 2").interactable);
            Click("返回主菜单");
            yield return null;
            Click("算法实验室");
            yield return WaitForScene(GameFlowManager.LabScene);
            Assert.IsTrue(Object.FindFirstObjectByType<AlgorithmLabController>());
            Click("Analytical2D");
            var bench=Object.FindFirstObjectByType<LaserSimulationManager>();
            var lab=Object.FindFirstObjectByType<AlgorithmLabController>();
            Assert.AreEqual(TraceBackend.Analytical2D,bench.Backend);
            bench.Tick(0);
            Assert.IsNotNull(lab.LastComparison);
            bench.enabled=false;
            Assert.IsNull(lab.LastComparison);
            bench.enabled=true;
            bench.Tick(0);
            Assert.IsNotNull(lab.LastComparison);
            yield return Preview("algorithm-lab");
            Click("返回主菜单");
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            Assert.IsTrue(ButtonNamed("开始游戏").interactable);
        }

        /// <summary>沿实际切关路径检查镜面、门、接收器和危险核的投影，包含最密集的两关与编辑器工具栏。</summary>
        [UnityTest]
        public IEnumerator BoardsStayClearOfHUD()
        {
            flow.Save.DemoUnlock = true;
            flow.OpenGameplay(1);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader = Object.FindFirstObjectByType<LevelLoader>();
            var input = loader.GetComponent<OpticalInputController>();
            input.BeginGesture(loader.Simulation.Optics[0].Pose.Position);
            input.EndGesture(true);
            yield return null;
            yield return Preview("selected");
            Click("原理视图   Tab");
            yield return null;
            var measurements = loader.GetComponentsInChildren<TextMesh>();
            Assert.IsNotEmpty(measurements);
            foreach (var label in measurements)
            {
                var box = label.GetComponent<MeshRenderer>().bounds;
                var rect = new Rect(box.min, box.size);
                Assert.IsFalse(CGMathOverlayRenderer.CrossesBeam(rect, loader.Simulation.LastResult),
                    $"第一关原理图的标注压在光路上 {label.text}");
            }
            yield return Preview("math");
            Click("原理视图   Tab");
            input.RotateSelection(6);
            for (int i=0; i<60 && !loader.Simulation.Rules.IsCleared; i++) loader.Simulation.Tick(.02f);
            Assert.IsTrue(loader.Simulation.Rules.IsCleared);
            yield return Preview("cleared");
            Click("下一关");

            for (int n = 1; n <= LevelCatalog.Count; n++)
            {
                flow.OpenGameplay(n);
                yield return null;
                CheckBoard(loader);
            }
            yield return Preview("level12");
            yield return Preview("level12-4x3", 1440);
            yield return Preview("level12-wide", 2520);
            for (int n = 1; n <= TutorialAcademyCatalog.Count; n++)
            {
                flow.OpenTutorial(n);
                yield return null;
                CheckBoard(loader);
                yield return Preview(n == 1 ? "tutorial" : "tutorial-" + n);
            }
            for (int n = 1; n <= AstralModeCatalog.Count; n++)
            {
                flow.OpenAstral(n);
                yield return null;
                CheckBoard(loader);
                if (n == 5 || n == 11 || n == 12) yield return Preview("astral" + n);
            }
            Click("遥测   F1");
            yield return null;
            yield return Preview("telemetry");
            Click("遥测   F1");
            Click("AstralList");
            yield return Preview("astral-select");
            Click("关闭秘境选关");
            flow.OpenEndless(false);
            yield return null;
            CheckBoard(loader);
            yield return Preview("endless");
            flow.OpenEditor();
            yield return null;
            CheckBoard(loader, true);
            yield return Preview("editor");
            Click("Ed_Mode");
            yield return null;
            var editorPanel = GameObject.Find("Editor Palette");
            Assert.IsFalse(Array.Exists(editorPanel.GetComponentsInChildren<Text>(),
                t => t.text.Contains("避开危险核")), "空白关卡不应要求玩家避开不存在的危险核");
            yield return Preview("editor-play");
            Click("Ed_Mode");
            Click("Ed_+ 危险核");
            yield return null;
            Click("Ed_Mode");
            yield return null;
            Assert.IsTrue(Array.Exists(editorPanel.GetComponentsInChildren<Text>(),
                t => t.text.Contains("避开危险核")), "放入危险核后应显示对应提示");
            yield return Preview("editor-hazard");
            flow.OpenLab();
            yield return WaitForScene(GameFlowManager.LabScene);
            Click("角度标注  Tab");
            yield return Preview("angle");
            Click("角度标注  Tab");
            Click("棱镜色散");
            yield return null;
            yield return Preview("prism");
            var lab = Object.FindFirstObjectByType<AlgorithmLabController>();
            foreach (var preset in new[] { 1, 2, 3, 5 })
            {
                lab.SelectPreset(preset);
                yield return null;
                yield return Preview("lab-" + (preset + 1));
            }
        }

        /// <summary>核对两套布局、试炼与远征的提示文字，包含仅在操作后出现的指引。</summary>
        [UnityTest]
        public IEnumerator GuidanceMatchesTheSelectedMode()
        {
            flow.Save.DemoUnlock = true;
            flow.OpenGameplay(1);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var hud = Object.FindFirstObjectByType<GameplayHUD>().GetComponentInChildren<Canvas>();
            for (int id = 1; id <= LevelCatalog.Count; id++)
            {
                flow.OpenGameplay(id);
                yield return null;
                Canvas.ForceUpdateCanvases();
                CheckRenderedText(hud, "经典 " + id);
                flow.OpenAstral(id);
                yield return null;
                Click("AstralList");
                yield return null;
                Canvas.ForceUpdateCanvases();
                CheckRenderedText(hud, "布局选择 " + id);
                Click("关闭秘境选关");
            }
            for (int mode = 0; mode < 2; mode++)
            {
                int count = mode == 0 ? TrialCatalog.Count : VoyageCatalog.Count;
                for (int id = 1; id <= count; id++)
                {
                    if (mode == 0) flow.OpenTrial(id);
                    else flow.OpenVoyage(id);
                    yield return null;
                    if (mode == 1) yield return SkipBriefing();
                    var button = ButtonNamed("幽灵提示").GetComponentInChildren<Text>();
                    Assert.AreEqual("思路提示", button.text);
                    Click("幽灵提示");
                    Assert.AreEqual("幽灵提示", button.text);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    string screen = (mode == 0 ? "trial-tip-" : "voyage-tip-") + id;
                    CheckRenderedText(hud, screen);
                    yield return Preview(screen);
                }
            }
        }

        private static void CheckBoard(LevelLoader loader, bool editor = false)
        {
            var cam = Camera.main;
            Physics2D.SyncTransforms();
            Canvas.ForceUpdateCanvases();
            var left = editor ? "Editor Palette" : null;
            var corners = new Vector3[4];
            Rect Panel(string name)
            {
                var rect = GameObject.Find(name).GetComponent<RectTransform>();
                rect.GetWorldCorners(corners);
                var canvas = rect.GetComponentInParent<Canvas>();
                var ui = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                var lower = RectTransformUtility.WorldToScreenPoint(ui, corners[0]);
                var upper = RectTransformUtility.WorldToScreenPoint(ui, corners[2]);
                return Rect.MinMaxRect(lower.x, lower.y, upper.x, upper.y);
            }
            var safe = Rect.MinMaxRect(editor ? Panel(left).xMax : 0, Panel("Actions").yMax,
                Panel("Mission").xMin, Panel("Status").yMin);
            foreach (var surface in loader.Simulation.Surfaces)
            {
                var bounds = surface.Shape.bounds;
                var a = cam.WorldToScreenPoint(bounds.min);
                var b = cam.WorldToScreenPoint(bounds.max);
                Assert.IsTrue(safe.Contains(a) && safe.Contains(b),
                    $"{loader.Current.title}  元件 {surface.SurfaceId}  投影 {a} 到 {b} 超出 {safe}");
            }
            foreach (var emitter in loader.Simulation.Emitters)
                Assert.IsTrue(safe.Contains(cam.WorldToScreenPoint(emitter.transform.position)), loader.Current.title);
            var badges = GameObject.Find("World badges");
            foreach (RectTransform item in badges.transform)
            {
                if (!item.gameObject.activeInHierarchy) continue;
                var box = Panel(item.name);
                Assert.IsTrue(safe.Contains(box.min) && safe.Contains(box.max), loader.Current.title + " 标注越界");
                var world = new Rect(cam.ScreenToWorldPoint(box.min), Vector2.zero);
                world.max = cam.ScreenToWorldPoint(box.max);
                Assert.IsFalse(loader.Voyage?.Hunt.OverlapsCrystal(world) == true,
                    loader.Current.title + " 星砂晶体被标注遮挡 " + item.GetComponentInChildren<Text>().text);
                Assert.IsFalse(CGMathOverlayRenderer.CrossesBeam(world, loader.Simulation.LastResult),
                    loader.Current.title + " 光路被标注遮挡 " + item.GetComponentInChildren<Text>().text);
            }
        }

        private static IEnumerator WaitForScene(string name)
        {
            for (int i=0;i<120 && SceneManager.GetActiveScene().name!=name;i++) yield return null;
            Assert.AreEqual(name,SceneManager.GetActiveScene().name);
            yield return null;
            yield return null;
        }

        private static Button ButtonNamed(string name)
        {
            var obj=GameObject.Find(name);
            Assert.IsTrue(obj,"未找到按钮 "+name);
            var button=obj.GetComponent<Button>();
            Assert.IsTrue(button,name);
            return button;
        }

        private static void Click(string name)
        {
            Canvas.ForceUpdateCanvases();
            var button=ButtonNamed(name);
            Assert.IsTrue(button.interactable,name);
            var rect=(RectTransform)button.transform;
            var canvas=button.GetComponentInParent<Canvas>();
            var eventCamera=canvas.GetComponent<GraphicRaycaster>().eventCamera;
            var point=RectTransformUtility.WorldToScreenPoint(eventCamera,rect.TransformPoint(rect.rect.center));
            var pointer=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer,hits);
            Assert.IsNotEmpty(hits,name);
            var target=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.AreEqual(button.gameObject,target,"点击 "+name+" 时命中 "+hits[0].gameObject.name+"，屏幕点 "+point);
            ExecuteEvents.Execute(target,pointer,ExecuteEvents.pointerClickHandler);
        }

        /// <summary>在真实画幅下检查可见文字，捕捉末行被裁掉、缺字和未替换的格式参数。</summary>
        private static void CheckRenderedText(Canvas canvas, string screen)
        {
            var checkedGlyphs = new HashSet<(Font, char)>();
            var problems = new List<string>();
            foreach (var label in canvas.GetComponentsInChildren<Text>())
            {
                string value = label.text;
                if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(value) ||
                    label.canvasRenderer.GetInheritedAlpha() < .01f) continue;
                string where = screen + " / " + label.transform.parent.name;
                if (label.cachedTextGenerator.characterCountVisible < value.TrimEnd().Length)
                    problems.Add(where + " 文字被截断 " + value);
                if (value.Contains("{0") || value.Contains("{1") || value.Contains("\\n") || value.Contains("�"))
                    problems.Add(where + " 显示了未处理的内容 " + value);
                foreach (char c in value)
                    if (!char.IsWhiteSpace(c) && checkedGlyphs.Add((label.font, c)) && !label.font.HasCharacter(c))
                        problems.Add($"{where} 缺少字形 {c} (U+{(int)c:X4})");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // 指定 LUMINA_PREVIEW_DIR 即可保留实机预览。相机模式允许 batchmode 回读。
        private static IEnumerator Preview(string name, int width = 1920)
        {
            var path=Environment.GetEnvironmentVariable("LUMINA_PREVIEW_DIR");
            if (string.IsNullOrEmpty(path) || SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
            yield return new WaitForSecondsRealtime(.2f);
            Canvas canvas;
            var scene=SceneManager.GetActiveScene();
            if (scene.name==GameFlowManager.GameplayScene) canvas=Object.FindFirstObjectByType<GameplayHUD>().GetComponentInChildren<Canvas>();
            else if (scene.name==GameFlowManager.LabScene) canvas=Object.FindFirstObjectByType<AlgorithmLabController>().GetComponentInChildren<Canvas>();
            else canvas=Object.FindFirstObjectByType<MainMenuUI>().GetComponentInChildren<Canvas>();
            var camera=Camera.main;
            var oldCamera=canvas.worldCamera;
            var oldPlane=canvas.planeDistance;
            var oldTarget=camera.targetTexture;
            var oldMask=camera.cullingMask;
            var oldClear=camera.clearFlags;
            var oldBackground=camera.backgroundColor;
            var transforms=canvas.GetComponentsInChildren<Transform>(true);
            var layers=Array.ConvertAll(transforms,t => t.gameObject.layer);
            var scaler=canvas.GetComponent<CanvasScaler>();
            var initialMode=scaler.uiScaleMode;
            float oldScale=scaler.scaleFactor;
            var rt=new RenderTexture(width,1080,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            try
            {
                // Overlay 不在普通相机截图中，分两次读取世界和 uGUI，保留真实屏幕的前后顺序。
                int ui=LayerMask.NameToLayer("UI");
                foreach (var t in transforms) t.gameObject.layer=ui;
                camera.targetTexture=rt;
                camera.cullingMask=oldMask & ~(1<<ui);
                yield return null;
                yield return null;
                var background=ReadPixels(rt,image);
                camera.cullingMask=1<<ui;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.clear;
                // 批处理 Game View 默认只有 640×480。以设计分辨率回读，避免低分辨率字形被放大。
                scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor=Mathf.Min(1f,width / 1920f);
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=camera.nearClipPlane+.1f;
                yield return null;
                yield return null;
                foreach (var label in canvas.GetComponentsInChildren<Text>())
                {
                    label.cachedTextGenerator.Invalidate();
                    label.SetAllDirty();
                }
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;
                if (name.StartsWith("level12", StringComparison.Ordinal) || name == "trial-6-narrow" || name == "trial-6-wide" ||
                    name.StartsWith("routes-", StringComparison.Ordinal) && !name.EndsWith("result") && name != "routes-selection" ||
                    scene.name==GameFlowManager.GameplayScene && (name.StartsWith("rift-",StringComparison.Ordinal) ||
                        name.StartsWith("voyage-",StringComparison.Ordinal) && name!="voyage-finale"))
                    CheckBoard(Object.FindFirstObjectByType<LevelLoader>());
                CheckRenderedText(canvas, name);
                var foreground=ReadPixels(rt,image);
                for (int i=0;i<background.Length;i++)
                {
                    var front=foreground[i];
                    if (front.a==0) continue;
                    var back=background[i];
                    // 相机在透明黑底上绘制得到预乘颜色。
                    float transmittance=1f-front.a/255f;
                    background[i]=new Color32((byte)Mathf.Min(255,front.r+back.r*transmittance),
                        (byte)Mathf.Min(255,front.g+back.g*transmittance),
                        (byte)Mathf.Min(255,front.b+back.b*transmittance),255);
                }
                image.SetPixels32(background);
                image.Apply();
                Directory.CreateDirectory(path);
                File.WriteAllBytes(Path.Combine(path,name+".png"),image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=oldTarget;
                camera.cullingMask=oldMask;
                camera.clearFlags=oldClear;
                camera.backgroundColor=oldBackground;
                scaler.scaleFactor=oldScale;
                scaler.uiScaleMode=initialMode;
                canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera=oldCamera;
                canvas.planeDistance=oldPlane;
                for (int i=0;i<layers.Length;i++)
                    if (transforms[i]) transforms[i].gameObject.layer=layers[i];
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(image);
            }
            yield return null;
        }
        private static Color32[] ReadPixels(RenderTexture target,Texture2D image)
        {
            var previous=RenderTexture.active;
            try
            {
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                return image.GetPixels32();
            }
            finally { RenderTexture.active=previous; }
        }
    }
}
