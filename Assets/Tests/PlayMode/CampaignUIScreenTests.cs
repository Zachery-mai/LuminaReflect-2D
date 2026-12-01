// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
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
    public sealed class CampaignUIScreenTests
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

        // 指定 LUMINA_PREVIEW_DIR 即可同时保留五个入口的实机预览。相机模式允许 batchmode 回读。
        private static IEnumerator Preview(string name)
        {
            var path=Environment.GetEnvironmentVariable("LUMINA_PREVIEW_DIR");
            if (string.IsNullOrEmpty(path) || SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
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
            var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);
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
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=camera.nearClipPlane+.1f;
                yield return null;
                yield return null;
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
