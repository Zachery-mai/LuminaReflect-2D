// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lumina.LevelsUI;
using Lumina.LevelsUI.FlagshipModes;
using Lumina.LevelsUI.FluidCraft;
using Lumina.LevelsUI.KineticCity;
using Lumina.LevelsUI.Sanctuary3D;
using Lumina.LevelsUI.ShadowTide;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    /// <summary>通过真实菜单、射线、宿主和临时存档验证旗舰入口与经典模式的交接。</summary>
    public sealed class FlagshipHubPlayTests
    {
        private static readonly string[] Classic = {
            "开始游戏", "星穹试炼", "星穹远征", "新手训练营", "无尽挑战", "关卡编辑器", "算法实验室", "关卡选择", "设置", "退出", "星系复苏"
        };
        private static readonly string[] Cards = { "升维神殿", "神笔造物", "动力机关城", "暗影潮汐" };
        private static readonly int[] Counts = { 8, 9, 9, 3 };
        private GameFlowManager flow;
        private SaveSystem playerSave;
        private bool ownedFlow;
        private string directory;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            ownedFlow = !Object.FindFirstObjectByType<GameFlowManager>();
            flow = GameFlowManager.Instance;
            playerSave = flow.Save;
            directory = Path.Combine(Application.temporaryCachePath, "lumina-hub-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            flow.UseSave(new SaveSystem(Path.Combine(directory, "lumina_save.json")));
            flow.OpenMainMenu();
            yield return WaitForScene(GameFlowManager.MainMenuScene);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            FlagshipGameplayBridge.ShutdownActiveModes();
            if (flow) flow.UseSave(playerSave);
            Time.timeScale = 1;
            if (ownedFlow && flow) Object.Destroy(flow.gameObject);
            var used = SceneManager.GetActiveScene();
            var clean = SceneManager.CreateScene("Restored flagship test world");
            SceneManager.SetActiveScene(clean);
            yield return SceneManager.UnloadSceneAsync(used);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        /// <summary>检查三种画幅的实际按钮边界、中心射线与全部可见文字，关闭抽屉后恢复首页交互。</summary>
        [UnityTest]
        public IEnumerator MainMenuFlagshipCardsCoexistWithClassicButtonsAndRenderCleanText()
        {
            var owner = Object.FindFirstObjectByType<MainMenuUI>();
            var canvas = MenuCanvas(owner);
            Canvas.ForceUpdateCanvases();
            var diagram = GameObject.Find("Optical path diagram").GetComponent<CanvasRenderer>();
            Assert.Greater(diagram.GetMesh().vertexCount, 100);
            CheckHome();
            CheckRenderedText(canvas);
            flow.Save.RecordSanctuary3D(1, 2);
            flow.Save.RecordFluidCraft(1, 2);
            flow.Save.RecordKineticCity(1, 2);
            flow.Save.RecordShadowTide(12, 3);
            RaycastButton("关卡选择", true);
            yield return null;
            RaycastButton("返回主菜单", true);
            yield return null;
            var captions = new[] { "神殿  1 / 8", "工坊  1 / 9", "机关  1 / 9", "最高  12 / 12 波" };
            for (int i = 0; i < Cards.Length; i++)
                Assert.IsTrue(Array.Exists(FindButton(Cards[i]).GetComponentsInChildren<Text>(),
                    label => label.text == captions[i]), Cards[i]);
            // 批处理的 Game View 尺寸固定。使用实际目标画幅，并采用菜单 Expand 对应的缩放。
            var camera = Camera.main;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var oldMode = scaler.uiScaleMode;
            var oldFactor = scaler.scaleFactor;
            var oldTarget = camera.targetTexture;
            var oldCamera = canvas.worldCamera;
            var oldPlane = canvas.planeDistance;
            var oldRenderMode = canvas.renderMode;
            foreach (int width in new[] { 1920, 1440, 2520 })
            {
                var target = new RenderTexture(width, 1080, 16);
                try
                {
                    camera.targetTexture = target;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + .1f;
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = Mathf.Min(width / 1920f, 1f);
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(width, camera.pixelWidth);
                    Assert.AreEqual(1080, camera.pixelHeight);
                    CheckHome();
                    CheckRenderedText(canvas);
                    for (int i = 0; i < Cards.Length; i++)
                    {
                        RaycastButton(Cards[i], true);
                        yield return null;
                        Assert.AreSame(canvas, MenuCanvas(owner));
                        Assert.IsFalse(FindButton("开始游戏").IsInteractable());
                        var picker = GameObject.Find("Flagship picker");
                        Assert.IsTrue(picker);
                        Assert.AreEqual(Counts[i], Array.FindAll(picker.GetComponentsInChildren<Button>(),
                            b => b.name.StartsWith("FlagshipStage_", StringComparison.Ordinal)).Length);
                        for (int stage = 1; stage <= Counts[i]; stage++) RaycastButton("FlagshipStage_" + stage);
                        if (i < 3)
                            Assert.IsTrue(Array.Exists(FindButton("FlagshipStage_1").GetComponentsInChildren<Text>(),
                                label => label.text == "★★☆"), Cards[i]);
                        RaycastButton("立即开始");
                        if (i == 1 || i == 2) RaycastButton("自由沙盒");
                        else Assert.IsFalse(GameObject.Find("自由沙盒"));
                        CheckRenderedText(canvas);
                        RaycastButton("关闭旗舰选关", true);
                        yield return null;
                        Assert.IsFalse(GameObject.Find("Flagship picker"));
                        RaycastButton("开始游戏");
                    }
                }
                finally
                {
                    camera.targetTexture = oldTarget;
                    canvas.renderMode = oldRenderMode;
                    canvas.worldCamera = oldCamera;
                    canvas.planeDistance = oldPlane;
                    scaler.scaleFactor = oldFactor;
                    scaler.uiScaleMode = oldMode;
                    target.Release();
                    Object.Destroy(target);
                }
            }
        }

        private static Canvas MenuCanvas(MainMenuUI owner)
        {
            var canvases = owner.GetComponentsInChildren<Canvas>(true);
            Assert.AreEqual(1, canvases.Length);
            return canvases[0];
        }

        private static void CheckHome()
        {
            var bounds = new List<Rect>();
            foreach (var name in Classic) bounds.Add(RaycastButton(name));
            foreach (var name in Cards)
            {
                var card = RaycastButton(name);
                foreach (var other in bounds) Assert.IsFalse(card.Overlaps(other), name + " 与其他按钮重叠");
                bounds.Add(card);
            }
        }

        private static Button FindButton(string name)
        {
            var go = GameObject.Find(name);
            Assert.IsTrue(go, name);
            var button = go.GetComponent<Button>();
            Assert.IsTrue(button, name);
            return button;
        }

        private static Rect RaycastButton(string name, bool click = false)
        {
            Canvas.ForceUpdateCanvases();
            var button = FindButton(name);
            Assert.IsTrue(button.IsInteractable(), name);
            var rect = (RectTransform)button.transform;
            var camera = button.GetComponentInParent<GraphicRaycaster>().eventCamera;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            Assert.GreaterOrEqual(min.x, 0f, name);
            Assert.GreaterOrEqual(min.y, 0f, name);
            Assert.LessOrEqual(max.x, (float)(camera ? camera.pixelWidth : Screen.width), name);
            Assert.LessOrEqual(max.y, (float)(camera ? camera.pixelHeight : Screen.height), name);
            var pointer = new PointerEventData(EventSystem.current) {
                position = (min + max) * .5f, button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, name);
            Assert.AreEqual(button.gameObject, hits[0].gameObject, name + " 中心射线被遮挡");
            if (click) ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void CheckRenderedText(Canvas canvas)
        {
            Canvas.ForceUpdateCanvases();
            var checkedGlyphs = new HashSet<(Font, char)>();
            foreach (var label in canvas.GetComponentsInChildren<Text>())
            {
                string value = label.text;
                if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(value) ||
                    label.canvasRenderer.GetInheritedAlpha() < .01f) continue;
                Assert.AreSame(RuntimeUIBuilder.GetDefaultFont(), label.font, value);
                Assert.GreaterOrEqual(label.cachedTextGenerator.characterCountVisible, value.TrimEnd().Length, value);
                foreach (var marker in new[] { "{0", "{1", "\\n", "\uFFFD" })
                    Assert.Less(value.IndexOf(marker, StringComparison.Ordinal), 0, $"{value} 包含异常占位符 {marker}");
                foreach (char c in value)
                    if (!char.IsWhiteSpace(c) && checkedGlyphs.Add((label.font, c)))
                        Assert.IsTrue(label.font.HasCharacter(c), $"{value} 缺少字形 {c}");
            }
        }

        /// <summary>真实点击四个模式及两个沙盒，验证宿主、入口索引、经典加载器与返回后的清理。</summary>
        [UnityTest]
        public IEnumerator StagePickerNavigatesAcrossAllFourFlagshipModesAndReturnsCleanly()
        {
            flow.Save.RecordSanctuary3D(1, 3);
            yield return Visit(0, "立即开始", PlayModeKind.Sanctuary3D, 2);
            yield return Visit(1, "FlagshipStage_9", PlayModeKind.FluidCraft, 9);
            yield return Visit(1, "自由沙盒", PlayModeKind.FluidCraft, 0);
            yield return Visit(2, "FlagshipStage_7", PlayModeKind.KineticCity, 7);
            yield return Visit(2, "自由沙盒", PlayModeKind.KineticCity, 0);
            yield return Visit(3, "FlagshipStage_3", PlayModeKind.ShadowTide, 3);
            Assert.IsFalse(flow.Save.HasProgress);
            Assert.IsFalse(flow.Save.IsUnlocked(2));
            Assert.AreEqual(1, flow.Save.ResumeLevel);
            Assert.AreEqual(0, VoyageMapUI.Restored(flow.Save));
            RaycastButton("开始游戏", true);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            AssertClassicLevelOne();
        }

        private IEnumerator Visit(int card, string entry, PlayModeKind mode, int index)
        {
            RaycastButton(Cards[card], true);
            yield return null;
            RaycastButton(entry, true);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            Assert.AreEqual(mode, flow.ActiveMode);
            Assert.AreEqual(index, flow.CurrentSubIndex);
            Assert.AreEqual(mode == PlayModeKind.Sanctuary3D, Sanctuary3DModeHost.ActiveInstance != null);
            Assert.AreEqual(mode == PlayModeKind.FluidCraft, FluidCraftModeHost.ActiveInstance != null);
            Assert.AreEqual(mode == PlayModeKind.KineticCity, KineticCityModeHost.ActiveInstance != null);
            Assert.AreEqual(mode == PlayModeKind.ShadowTide, ShadowTideModeHost.ActiveInstance != null);
            if (mode == PlayModeKind.Sanctuary3D) Assert.AreEqual(index, Sanctuary3DModeHost.ActiveInstance.CurrentStage);
            if (mode == PlayModeKind.FluidCraft) Assert.AreEqual(index, FluidCraftModeHost.ActiveInstance.CurrentStage);
            if (mode == PlayModeKind.KineticCity) Assert.AreEqual(index, KineticCityModeHost.ActiveInstance.CurrentStage);
            // 潮汐公开的是当前波次，母核编号由流程管理器持有。
            var scene = SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var loader in root.GetComponentsInChildren<LevelLoader>(true)) Assert.IsFalse(loader.enabled);
                foreach (var hud in root.GetComponentsInChildren<GameplayHUD>(true)) Assert.IsFalse(hud.enabled);
            }
            flow.OpenMainMenu();
            yield return WaitForScene(GameFlowManager.MainMenuScene);
            Assert.IsFalse(FlagshipGameplayBridge.HasActiveHost);
        }

        /// <summary>经典关卡进入旗舰时清场，旗舰之间原地交接，退出后重新载入经典第一关。</summary>
        [UnityTest]
        public IEnumerator GameplaySwitchesBetweenClassicAndFlagshipHosts()
        {
            flow.OpenGameplay(1);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var original = Object.FindFirstObjectByType<LevelLoader>();
            Assert.IsNotNull(original.Current);
            flow.OpenSanctuary3D(8);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            Assert.IsFalse(original);
            Assert.IsTrue(Sanctuary3DModeHost.ActiveInstance != null);
            var scene = SceneManager.GetActiveScene();
            flow.OpenFluidCraft(0);
            Assert.IsTrue(Sanctuary3DModeHost.ActiveInstance == null);
            Assert.IsTrue(FluidCraftModeHost.ActiveInstance != null);
            yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene());
            flow.OpenGameplay(1);
            yield return WaitForScene(GameFlowManager.GameplayScene);
            AssertClassicLevelOne();
        }

        private void AssertClassicLevelOne()
        {
            Assert.IsFalse(FlagshipGameplayBridge.HasActiveHost);
            Assert.AreEqual(PlayModeKind.Campaign, flow.ActiveMode);
            var loader = Object.FindFirstObjectByType<LevelLoader>();
            Assert.IsTrue(loader && loader.isActiveAndEnabled);
            Assert.IsNotNull(loader.Current);
            Assert.AreEqual(1, loader.Current.id);
            Assert.IsTrue(loader.GetComponent<GameplayHUD>().isActiveAndEnabled);
        }

        private static IEnumerator WaitForScene(string name)
        {
            for (int i = 0; i < 120 && SceneManager.GetActiveScene().name != name; i++) yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
        }

        /// <summary>用真实的旧格式文件验证补齐、边界输入、成绩持久化与原有星系计数。</summary>
        [Test]
        public void SaveSystemBackwardCompatibilityAndFlagshipPersistence()
        {
            string file = Path.Combine(directory, "lumina_save.json");
            File.WriteAllText(file, @"{""version"":1,""paired"":true,""resumeLevel"":2,""volume"":0.4,
                ""levels"":[{""id"":1,""stars"":2,""bestMoves"":4},{""id"":2,""unlocked"":true}],
                ""trials"":[{""id"":1,""stars"":3,""badges"":2}],""voyages"":[{""id"":1,""stars"":1,""discovered"":1}]}");
            var save = new SaveSystem(file);
            void CheckClassic()
            {
                Assert.IsTrue(save.HasProgress && save.IsUnlocked(2));
                Assert.AreEqual(2, save.ResumeLevel);
                Assert.AreEqual(2, save.GetStars(1));
                Assert.AreEqual(4, save.GetBestMoves(1));
                Assert.AreEqual(3, save.TrialStars(1));
                Assert.AreEqual(2, save.TrialBadges(1));
                Assert.AreEqual(1, save.VoyageStars(1));
                Assert.IsTrue(save.HasStardust(1));
                Assert.AreEqual(.4f, save.Volume, .001f);
                Assert.AreEqual(3, VoyageMapUI.Restored(save));
            }
            CheckClassic();
            Assert.AreEqual(0, save.Sanctuary3DClearedCount + save.FluidCraftClearedCount + save.KineticCityClearedCount);
            Assert.AreEqual(0, save.ShadowTideBestWave);
            Assert.AreEqual(0, save.ShadowTideBestStars);
            string original = File.ReadAllText(file);
            foreach (int invalid in new[] { -1, 0, 10 })
            {
                save.RecordSanctuary3D(invalid, 3);
                save.RecordFluidCraft(invalid, 3);
                save.RecordKineticCity(invalid, 3);
                Assert.AreEqual(0, save.Sanctuary3DStars(invalid));
                Assert.AreEqual(0, save.FluidCraftStars(invalid));
                Assert.AreEqual(0, save.KineticCityStars(invalid));
            }
            Assert.AreEqual(original, File.ReadAllText(file));
            save.RecordSanctuary3D(8, 0, -12);
            save.RecordFluidCraft(9, 9, int.MaxValue);
            save.RecordKineticCity(9, 2, 5);
            save.RecordKineticCity(9, 1, 4);
            save.RecordShadowTide(11, 2);
            save.RecordShadowTide(4, 8, int.MaxValue);
            save.RecordShadowTide(-1, -4);
            save = new SaveSystem(file);
            Assert.AreEqual(1, save.Sanctuary3DStars(8));
            Assert.AreEqual(3, save.FluidCraftStars(9));
            Assert.AreEqual(2, save.KineticCityStars(9));
            Assert.AreEqual(1, save.Sanctuary3DClearedCount);
            Assert.AreEqual(1, save.FluidCraftClearedCount);
            Assert.AreEqual(1, save.KineticCityClearedCount);
            Assert.AreEqual(11, save.ShadowTideBestWave);
            Assert.AreEqual(3, save.ShadowTideBestStars);
            CheckClassic();
        }
    }
}
