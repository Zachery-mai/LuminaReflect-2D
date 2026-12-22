// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections;
using System.IO;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lumina.Tests.PlayMode
{
    /// <summary>以真实工坊按钮、拖动手柄和独立的存档目录验证蓝图、机关、试玩隔离及旧文件迁移。</summary>
    public sealed partial class CampaignUIScreenTests
    {
        [UnityTest]
        public IEnumerator WorkshopBlueprintsArePlayableWithOnlyAuthoredControls()
        {
            flow.OpenEditor();
            yield return WaitForScene(GameFlowManager.GameplayScene);
            var loader = Object.FindFirstObjectByType<LevelLoader>();
            var editor = Object.FindFirstObjectByType<LevelEditorController>();
            editor.CustomDirectory = Path.Combine(directory, "CustomLevels");
            var sim = loader.Simulation;
            foreach (var key in new[] { "Starter", "Portal", "Gravity", "Spectrum", "Voyage" })
            {
                Click("Ed_Blueprints");
                if (key == "Portal") yield return Preview("workshop-blueprints");
                var old = loader.Current;
                Click("Ed_" + key);
                Assert.AreNotSame(old, loader.Current, "蓝图未载入 " + key);
                yield return null;
                CheckBoard(loader, true);
                if (key == "Portal")
                {
                    sim.Select(sim.Optics.First(o => o.OpticId == loader.Current.switches[0].id));
                    yield return Preview("workshop-portal");
                    yield return Preview("workshop-portal-4x3", 1440);
                }
                if (key == "Gravity")
                {
                    var gravity = loader.Current.optics.First(o => o.type == "GravityWell");
                    sim.Select(sim.Optics.First(o => o.OpticId == gravity.id));
                    yield return Preview("workshop-gravity");
                }
                var starts = loader.Current.optics.ToDictionary(o => o.id, o => new OpticPose(o.initialPos, o.initialAngleDeg));
                Click("Ed_Mode");
                Assert.IsTrue(editor.IsPlayTestMode);
                loader.ResetLevel();
                Assert.IsTrue(editor.IsPlayTestMode, "重试不应退回编辑");
                CollectionAssert.AreEquivalent(loader.Current.optics.Where(o => o.interactive).Select(o => o.id),
                    sim.Optics.Select(o => o.OpticId), "试玩中有额外的编辑手柄");
                StepSimulation(sim, 100);
                Assert.IsFalse(sim.Rules.IsCleared, "初始位姿误通关 " + key);
                if (key == "Spectrum") yield return Preview("workshop-spectrum-play");
                foreach (var o in sim.Optics)
                    if (!o.Pose.Near(o.SolutionPose)) DragPose(o, o.SolutionPose);
                StepSimulation(sim);
                Assert.IsTrue(sim.Rules.IsCleared, "真实手柄未能解开蓝图 " + key);
                yield return null;
                Click("下一关");
                yield return null;
                Assert.IsFalse(editor.IsPlayTestMode);
                foreach (var o in sim.Optics)
                    if (starts.TryGetValue(o.OpticId, out var initial))
                        Assert.IsTrue(initial.Near(o.Pose), "试玩污染了元件初始位置 " + o.OpticId);
                Assert.AreEqual(sim.Surfaces.Count, sim.Optics.Count);
            }
        }

        [UnityTest]
        public IEnumerator WorkshopInventoryKeepsSpawnPointsAndPlayableSolution()
        {
            var previous = flow.CustomEditorLevel;
            try
            {
                flow.OpenEditor();
                yield return WaitForScene(GameFlowManager.GameplayScene);
                var loader = Object.FindFirstObjectByType<LevelLoader>();
                var editor = Object.FindFirstObjectByType<LevelEditorController>();
                editor.CustomDirectory = Path.Combine(directory, "CustomLevels");
                var sim = loader.Simulation;
                Click("Ed_Blueprints");
                Click("Ed_Inventory");
                var items = loader.Current.optics.Where(o => o.fromInventory).ToArray();
                Assert.AreEqual(3, items.Length);
                Assert.IsEmpty(loader.Inventory);
                sim.Select(sim.Optics.Single(o => o.OpticId == items[0].id));
                yield return null;
                CheckBoard(loader, true);
                yield return Preview("workshop-inventory-edit");
                Click("Ed_Mode");
                yield return null;
                Assert.AreEqual(3, loader.Inventory.Count);
                Assert.IsFalse(GameObject.Find("Workshop properties"));
                Assert.AreEqual(1, sim.Optics.Count);
                StepSimulation(sim, 90);
                Assert.IsFalse(sim.Rules.IsCleared);
                yield return Preview("workshop-inventory-play");
                for (int i = 0; i < items.Length; i++)
                {
                    Click("Inv_" + i);
                    yield return null;
                    var placed = loader.Inventory[i].Placed;
                    Assert.IsTrue(placed);
                    DragPose(placed, placed.SolutionPose);
                }
                var splitter = sim.Optics.Single(o => o.OpticId == 10);
                DragPose(splitter, splitter.SolutionPose);
                StepSimulation(sim);
                Assert.IsTrue(sim.Rules.IsCleared, "增能拓扑背包关卡应能拖放通关");
                yield return null;
                Click("下一关");
                yield return null;
                Assert.IsTrue(GameObject.Find("Workshop properties"));
                Assert.IsEmpty(loader.Inventory);
                Click("Ed_导出 JSON");
                Click("Ed_Blueprints");
                Click("Ed_Starter");
                Click("Ed_载入 JSON");
                foreach (var item in items)
                {
                    var saved = loader.Current.optics.Single(o => o.id == item.id);
                    Assert.IsTrue(saved.fromInventory);
                    Assert.Less(Vector2.Distance(saved.initialPos, item.initialPos), .001f);
                    Assert.Less(Vector2.Distance(saved.solutionPos, item.solutionPos), .001f);
                }
                sim.Select(sim.Optics.Single(o => o.OpticId == items[1].id));
                Click("Ed_Primary");
                Assert.AreEqual(2, loader.Current.optics.Count(o => o.fromInventory));
                Click("Ed_Primary");
                Click("Ed_Primary");
                Assert.AreEqual(3, loader.Current.optics.Count(o => o.fromInventory));
            }
            finally { flow.CustomEditorLevel = previous; }
        }

        [UnityTest]
        public IEnumerator WorkshopCustomSolutionSurvivesEditingRetryAndRoundTrip()
        {
            var previous = flow.CustomEditorLevel;
            flow.CustomEditorLevel = null;
            try
            {
                flow.OpenEditor();
                yield return WaitForScene(GameFlowManager.GameplayScene);
                var loader = Object.FindFirstObjectByType<LevelLoader>();
                var editor = Object.FindFirstObjectByType<LevelEditorController>();
                editor.CustomDirectory = Path.Combine(directory, "CustomLevels");
                var sim = loader.Simulation;
                // 镜面与水平夹角 30°，上表面入射点为 (-0.14, 0)。
                // 反射角 60°，在 y = 2.4 处的横坐标为 -0.14 + 2.4 / √3。
                var target = new Vector2(-.14f + 2.4f / Mathf.Sqrt(3), 2.4f);
                var start = new OpticPose(Vector2.zero, 20);
                var solution = new OpticPose(Vector2.zero, 30);
                DragPose(sim.Optics.Single(o => o.OpticId == 80), new OpticPose(target, 0));
                DragPose(sim.Optics.Single(o => o.OpticId == 10), start);
                Click("Ed_Mode");
                DragPose(sim.Optics.Single(), new OpticPose(Vector2.zero, 25));
                loader.ResetLevel();
                Assert.IsTrue(sim.Optics.Single().Pose.Near(start), "重试必须保留编辑后的起始角");
                StepSimulation(sim, 80);
                Assert.IsFalse(sim.Rules.IsCleared);
                DragPose(sim.Optics.Single(), solution);
                StepSimulation(sim);
                Assert.IsTrue(sim.Rules.IsCleared);
                yield return null;
                Click("下一关");
                Click("Ed_导出 JSON");
                Click("Ed_Blueprints");
                Click("Ed_Starter");
                Click("Ed_载入 JSON");
                Assert.Less(Vector2.Distance(target, loader.Current.receivers.Single().position), .001f);
                Click("Ed_Mode");
                var mirror = sim.Optics.Single();
                Assert.IsTrue(mirror.Pose.Near(start));
                Assert.IsTrue(mirror.SolutionPose.Near(solution), "导出时应保留试玩验证得到的新解法");
                DragPose(mirror, mirror.SolutionPose);
                StepSimulation(sim);
                Assert.IsTrue(sim.Rules.IsCleared, "导入后新解法仍应可通关");
            }
            finally { flow.CustomEditorLevel = previous; }
        }

        [UnityTest]
        public IEnumerator WorkshopVersioningPreservesLegacyFilesAndLinkedMechanisms()
        {
            var oldCustom = flow.CustomEditorLevel;
            flow.CustomEditorLevel = null;
            try
            {
                flow.OpenEditor();
                yield return WaitForScene(GameFlowManager.GameplayScene);
                var loader = Object.FindFirstObjectByType<LevelLoader>();
                var editor = Object.FindFirstObjectByType<LevelEditorController>();
                var sim = loader.Simulation;
                editor.CustomDirectory = Path.Combine(directory, "CustomLevels");
                Directory.CreateDirectory(editor.CustomDirectory);
                string originalPath = Path.Combine(editor.CustomDirectory, "custom_level.json");
                var legacy = LevelEditorController.CreateBlankStarter();
                legacy.optics[0].id = 500;
                string original = JsonUtility.ToJson(legacy);
                File.WriteAllText(originalPath, original);
                Click("Ed_载入 JSON");
                Assert.AreEqual(500, loader.Current.optics[0].id);
                Click("Ed_+ 虫洞对");
                int portal = sim.Selected.OpticId;
                Assert.AreNotEqual(500, portal);
                Click("Ed_Secondary");
                Assert.AreNotEqual(portal, sim.Selected.OpticId);
                Click("Ed_Delete");
                Assert.AreEqual(1, loader.Current.optics.Length, "删除虫洞应同时移除另一端");
                Click("Ed_+ 光控门");
                int switchId = sim.Selected.OpticId;
                Click("Ed_Secondary");
                Assert.AreEqual("Latch", loader.Current.switches.Single().mode);
                Click("Ed_+ 虫洞对");
                Click("Ed_Primary");
                Click("Ed_Plus");
                Assert.AreEqual(4, loader.Current.parMoves);
                Click("Ed_Mode");
                Assert.IsTrue(editor.IsPlayTestMode);
                Assert.AreEqual(3, sim.Optics.Count);
                Click("Ed_Mode");
                Click("Ed_导出 JSON");
                Assert.AreEqual(original, File.ReadAllText(originalPath));
                Assert.AreEqual(2, Directory.GetFiles(editor.CustomDirectory).Length);
                Click("Ed_Blueprints");
                Click("Ed_Spectrum");
                Assert.AreEqual(3, loader.Current.receivers.Length);
                Click("Ed_载入 JSON");
                Assert.AreEqual(4, loader.Current.parMoves);
                Assert.AreEqual("Latch", loader.Current.switches.Single().mode);
                Assert.AreEqual(switchId, loader.Current.gates.Single().switchIds.Single());
                var pair = loader.Current.optics.Where(o => o.type == "Portal").ToArray();
                Assert.AreEqual(2, pair.Length);
                Assert.AreEqual(pair[0].linkId, pair[1].linkId);
                Assert.IsTrue(pair.Any(o => o.constraints.moveMode == "Locked"));
                yield return null;
                CheckBoard(loader, true);
                Click("Ed_Blueprints");
                Click("Ed_Version");
                Click("Ed_载入 JSON");
                Assert.AreEqual(1, loader.Current.optics.Length);
                Click("Ed_Blueprints");
                Click("Ed_Restore");
                var edited = loader.Current;
                Assert.AreEqual(3, edited.optics.Length);
                File.WriteAllText(Path.Combine(editor.CustomDirectory, "custom_level_0003.json"), "{}");
                Click("Ed_Blueprints");
                Click("Ed_载入 JSON");
                Assert.AreSame(edited, loader.Current, "损坏存档不能覆盖当前作品");
            }
            finally { flow.CustomEditorLevel = oldCustom; }
        }
    }
}
