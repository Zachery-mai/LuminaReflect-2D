// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using System.Linq;
using Lumina.Editor;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.RenderingVFX;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    public sealed class ProjectSetupAndJsonTests
    {
        private const string Target = @"{""id"":2,""position"":{""x"":0,""y"":0},""size"":{""x"":1,""y"":1},""requiredColor"":""Red"",""chargeDuration"":0.55}";
        private static string Json(string target) =>
            @"{""id"":1,""title"":""样例"",""chapter"":""样例"",""parMoves"":1,""emitters"":[{""id"":1,""position"":{""x"":-1,""y"":0},""direction"":{""x"":1,""y"":0},""energy"":1,""color"":""Red""}],""receivers"":[" + target + "]}";

        [TestCase("\"x\":0,", "", "position.x")]
        [TestCase("\"y\":0", "\"y\":\"0\"", "position.y")]
        [TestCase("\"id\":2", "\"id\":2,\"id\":3", "字段重复")]
        [TestCase("requiredColor", "requirdColor", "未知字段")]
        [TestCase("0.55", "-1", "chargeDuration")]
        [TestCase("\"x\":0", "\"x\":9", "position")]
        public void EditorIdentifiesInvalidJsonField(string from, string to, string message)
        {
            var error = Assert.Throws<InvalidDataException>(() => LevelJsonValidator.Parse(1, Json(Target.Replace(from, to))));
            StringAssert.Contains(message, error.Message);
        }

        [Test]
        public void ExplicitZerosRemainValid()
        {
            Assert.AreEqual(Vector2.zero, LevelJsonValidator.Parse(1, Json(Target)).receivers[0].position);
        }

        [Test]
        public void WrappedAngleLimitChecksBothPosesAfterJsonRoundTrip()
        {
            var level = LevelCatalog.Read(1);
            var mirror = level.optics[0];
            mirror.constraints.useAngleLimit = true;
            mirror.constraints.minAngleDeg = 170f;
            mirror.constraints.maxAngleDeg = -170f;
            mirror.initialAngleDeg = 175f;
            mirror.solutionAngleDeg = -175f;
            Assert.DoesNotThrow(() => LevelJsonValidator.Parse(1, JsonUtility.ToJson(level)));
            mirror.initialAngleDeg = 0f;
            Assert.Throws<InvalidDataException>(() => LevelJsonValidator.Parse(1, JsonUtility.ToJson(level)));
            mirror.initialAngleDeg = 175f;
            mirror.solutionAngleDeg = 0f;
            Assert.Throws<InvalidDataException>(() => LevelJsonValidator.Parse(1, JsonUtility.ToJson(level)));
        }

        [Test]
        public void CrossedPolygonEdgesAreRejectedBeforeTracing()
        {
            var level = LevelCatalog.Read(1);
            level.optics[0].polygon = new[] { Vector2.zero, Vector2.one, Vector2.up, Vector2.right };
            var error = Assert.Throws<InvalidDataException>(() => LevelJsonValidator.Parse(1, JsonUtility.ToJson(level)));
            StringAssert.Contains("polygon", error.Message);
        }

        [Test]
        public void BuildEntriesAndLayersAreConfigured()
        {
            var names = new[] { GameFlowManager.MainMenuScene, GameFlowManager.GameplayScene, GameFlowManager.LabScene };
            CollectionAssert.AreEqual(names.Select(n => "Assets/Scenes/" + n + ".unity"),
                EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            foreach (var layer in new[] { LuminaPhysicsLayers.OpticalSurface, LuminaPhysicsLayers.Obstacle, LuminaPhysicsLayers.Interactable })
                Assert.That(LayerMask.NameToLayer(layer), Is.GreaterThanOrEqualTo(8), layer);
            var sorting = SortingLayer.layers.Select(l => l.name).ToArray();
            CollectionAssert.AreEqual(LuminaSorting.Ordered, sorting.Skip(Array.IndexOf(sorting, LuminaSorting.Background)));
            var material = AssetDatabase.LoadAssetAtPath<Material>(LuminaProjectAssets.BeamMaterialPath);
            Assert.IsNotNull(material);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/LaserBeam2D.shader"), material.shader);
        }

        [TestCase("MainMenu"), TestCase("Gameplay"), TestCase("AlgorithmLab")]
        public void SavedScenesContainWiredRuntimeComponents(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/" + name + ".unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                T Get<T>() where T : Component =>
                    roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();
                var camera = Get<Camera>();
                Assert.That(camera.orthographic && camera.CompareTag("MainCamera"));
                Assert.AreEqual(5.2f, camera.orthographicSize);
                if (name == GameFlowManager.MainMenuScene)
                {
                    var menu = Get<MainMenuUI>().gameObject;
                    Assert.AreSame(menu, Get<LevelSelectUI>().gameObject);
                    Assert.AreNotSame(menu, Get<GameFlowManager>().gameObject);
                    Assert.IsNotNull(Get<ProceduralAudioManager>());
                    return;
                }
                Assert.AreEqual(camera, Get<OpticalInputController>().WorldCamera);
                Assert.IsNotNull(Get<LaserSimulationManager>());
                Assert.IsNotNull(Get<LaserBeamRenderer>());
                Assert.IsNotNull(Get<OpticalVFXManager>());
                Assert.IsNotNull(Get<CGMathOverlayRenderer>());
                Assert.IsNotNull(Get<SceneVisualStyler>());
                Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Material>(LuminaProjectAssets.BeamMaterialPath),
                    Get<BeamSegmentPool>().SharedBeamMaterial);
                if (name == GameFlowManager.GameplayScene)
                {
                    Assert.IsNotNull(Get<LevelLoader>());
                    Assert.IsNotNull(Get<GameplayHUD>());
                    Assert.IsNotNull(Get<VictoryPanelUI>());
                }
                else Assert.IsNotNull(Get<AlgorithmLabController>());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
