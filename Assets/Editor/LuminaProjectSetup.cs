// Module 4: 关卡设计、界面与集成测试 (郝欣康) · 共享编辑器工程配置
using System;
using System.Collections.Generic;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using Lumina.RenderingVFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Lumina.Editor
{
    /// <summary>用编辑器 API 升级物理与绘制层、工程资产、三个游戏场景和构建入口。</summary>
    public static class LuminaProjectSetup
    {
        private const string SceneFolder = "Assets/Scenes";
        private const string SetupMenu = "Tools/LuminaReflect/1. Setup Layers, Assets & Build All Scenes";
        private static readonly string[] SceneNames =
            { GameFlowManager.MainMenuScene, GameFlowManager.GameplayScene, GameFlowManager.LabScene };
        private static readonly string[] PhysicsLayers =
            { LuminaPhysicsLayers.OpticalSurface, LuminaPhysicsLayers.Obstacle, LuminaPhysicsLayers.Interactable };

        [MenuItem(SetupMenu,true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(SetupMenu)]
        public static void BuildAllScenes()
        {
            if (!CanBuild()) throw new InvalidOperationException("请在编辑模式下生成场景。");
            EnsureRenderingSettings();
            var beam = LuminaProjectAssets.EnsureAssets();
            if (!beam) throw new InvalidOperationException("工程资产生成器未返回光束材质。");
            if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets","Scenes");
            string batchAnchor = PrepareBatchAnchor();
            int changed;
            try { changed = ConfigureBuildScenes(beam); }
            finally
            {
                if (batchAnchor != null)
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    AssetDatabase.DeleteAsset(batchAnchor);
                }
            }
            Debug.Log($"[LuminaReflect] 工程构建完成。物理层 {string.Join(" / ",PhysicsLayers)}；" +
                $"{LuminaSorting.Ordered.Count} 个有序绘制层；光束材质 {AssetDatabase.GetAssetPath(beam)} 与光学预制体已就绪。" +
                $"\n构建入口 0 MainMenu → 1 Gameplay → 2 AlgorithmLab。本次新建或修复 {changed} 个场景。");
        }

        private static int ConfigureBuildScenes(Material beam)
        {
            var build = new EditorBuildSettingsScene[SceneNames.Length];
            int changed = 0;
            for (int i = 0; i < SceneNames.Length; i++)
            {
                string name = SceneNames[i], path = SceneFolder + "/" + name + ".unity";
                if (EnsureScene(name,path,beam)) changed++;
                build[i] = new EditorBuildSettingsScene(path,true);
            }
            var current = EditorBuildSettings.scenes;
            bool same = current.Length == build.Length;
            for (int i = 0; same && i < build.Length; i++)
                same = current[i].enabled && current[i].path == build[i].path;
            if (!same) EditorBuildSettings.scenes = build;
            return changed;
        }

        /// <summary>保留已有批处理入口，执行同一套完整构建。</summary>
        public static void EnsureGameScenes() => BuildAllScenes();

        /// <summary>保留已有层索引与排序 ID，将缺少的物理层放入首个可用的用户槽。</summary>
        public static void EnsureRenderingSettings()
        {
            var tags = SettingsObject("ProjectSettings/TagManager.asset");
            var slots = tags.FindProperty("layers");
            var occupied = new HashSet<string>();
            var free = new Queue<int>();
            for (int i = 0; i < slots.arraySize; i++)
            {
                string name = slots.GetArrayElementAtIndex(i).stringValue;
                if (!string.IsNullOrEmpty(name)) occupied.Add(name);
                else if (i >= 8) free.Enqueue(i);
            }
            foreach (var name in PhysicsLayers)
            {
                if (occupied.Contains(name)) continue;
                if (free.Count == 0) throw new InvalidOperationException("用户物理层槽已满，无法注册 " + name);
                slots.GetArrayElementAtIndex(free.Dequeue()).stringValue = name;
            }

            var layers = tags.FindProperty("m_SortingLayers");
            var used = new HashSet<int>();
            for (int i = 0; i < layers.arraySize; i++)
                used.Add(layers.GetArrayElementAtIndex(i).FindPropertyRelative("uniqueID").intValue);
            int id = 0x4c520001;
            foreach (string layer in LuminaSorting.Ordered)
            {
                if (SortingIndex(layers,layer) >= 0) continue;
                while (!used.Add(id)) id++;
                var entry = layers.GetArrayElementAtIndex(layers.arraySize++);
                entry.FindPropertyRelative("name").stringValue = layer;
                entry.FindPropertyRelative("uniqueID").intValue = id++;
                entry.FindPropertyRelative("locked").boolValue = false;
            }
            // 从后向前固定尾部，保持自定义绘制层之间的相对顺序和原有 ID。
            for (int i = LuminaSorting.Ordered.Count - 1; i >= 0; i--)
            {
                int target = layers.arraySize - LuminaSorting.Ordered.Count + i;
                int from = SortingIndex(layers,LuminaSorting.Ordered[i]);
                if (from != target) layers.MoveArrayElement(from,target);
            }
            tags.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(tags.targetObject);

            var graphics = SettingsObject("ProjectSettings/GraphicsSettings.asset");
            var included = graphics.FindProperty("m_AlwaysIncludedShaders");
            foreach (var shaderPath in new[] { "Assets/Shaders/LaserBeam2D.shader", "Assets/Shaders/AstralBackdrop2D.shader" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
                if (!shader) throw new InvalidOperationException("未导入 " + shaderPath);
                RetainShader(included, shader);
            }
            RetainRuntimeShaders(included);
            graphics.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(graphics.targetObject);
        }

        /// <summary>构建场景和独立包时共用同一保留列表。按资产路径排序，以便重复构建得到稳定顺序。</summary>
        internal static void RetainRuntimeShaders(SerializedProperty included)
        {
            var guids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders" });
            var paths = Array.ConvertAll(guids, guid => AssetDatabase.GUIDToAssetPath(guid));
            Array.Sort(paths, StringComparer.Ordinal);
            foreach (var path in paths)
                if (path.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
                    RetainShader(included, AssetDatabase.LoadAssetAtPath<Shader>(path));
            RetainShader(included, Shader.Find("Sprites/Default"));
            RetainShader(included, Shader.Find("UI/Default"));
        }

        internal static void RetainShader(SerializedProperty included, Shader shader)
        {
            if (!shader) return;
            for (int i = 0; i < included.arraySize; i++)
                if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            included.GetArrayElementAtIndex(included.arraySize++).objectReferenceValue = shader;
        }

        private static int SortingIndex(SerializedProperty layers,string name)
        {
            for (int i = 0; i < layers.arraySize; i++)
                if (layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name) return i;
            return -1;
        }

        private static SerializedObject SettingsObject(string path) =>
            new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(path)[0]);

        private static string TempScenePath() => AssetDatabase.GenerateUniqueAssetPath(
            SceneFolder + "/__LuminaSetup_" + Guid.NewGuid().ToString("N") + ".unity");

        private static void Save(Scene scene,string path)
        {
            if (!EditorSceneManager.SaveScene(scene,path)) throw new IOException("无法写入场景 " + path);
        }

        /// <summary>未命名草稿阻止 NewScene(Additive) 时，用 Unity 自己序列化的单个临时对象打开纯净工作场景。</summary>
        private static Scene NewIsolatedScene(string path)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var seed = new GameObject("Lumina setup");
                SceneManager.MoveGameObjectToScene(seed,preview);
                UnityEditorInternal.InternalEditorUtility.SaveToSerializedFileAndForget(
                    new Object[] { seed,seed.transform },Path.GetFullPath(path),true);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var work = EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            foreach (var seed in work.GetRootGameObjects()) Object.DestroyImmediate(seed);
            return work;
        }

        private static string PrepareBatchAnchor()
        {
            var startup = SceneManager.GetActiveScene();
            if (!Application.isBatchMode || SceneManager.sceneCount != 1 || !string.IsNullOrEmpty(startup.path) ||
                startup.isDirty || startup.rootCount != 0) return null;
            foreach (var name in SceneNames)
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneFolder + "/" + name + ".unity"))
                {
                    // 命名空的批处理启动场景，让 Unity 可以直接 NewScene(EmptyScene,Additive)。
                    string temp = TempScenePath();
                    Save(startup,temp);
                    return temp;
                }
            return null;
        }

        private static bool EnsureScene(string name,string path,Material beam)
        {
            var before = SceneManager.GetActiveScene();
            var open = SceneManager.GetSceneByPath(path);
            bool loaded = open.IsValid() && open.isLoaded;
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            string staging = null;
            Scene work = default;
            try
            {
                if (loaded && open.isDirty)
                {
                    // 在磁盘副本上只保存工程修复；用户的未保存内容和撤销记录留在打开的原场景中。
                    staging = TempScenePath();
                    if (!AssetDatabase.CopyAsset(path,staging)) throw new IOException("无法暂存场景 " + path);
                    work = EditorSceneManager.OpenScene(staging,OpenSceneMode.Additive);
                    bool diskChanged = Configure(work,name,beam);
                    if (diskChanged)
                    {
                        Save(work,staging);
                        FileUtil.ReplaceFile(staging,path);
                        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                    }
                    return Configure(open,name,beam) || diskChanged;
                }

                if (loaded) work = open;
                else if (exists) work = EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                else
                {
                    Scene untitled = default;
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var item = SceneManager.GetSceneAt(i);
                        if (item.isLoaded && string.IsNullOrEmpty(item.path)) { untitled = item; break; }
                    }
                    if (!untitled.IsValid()) work = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                    else
                    {
                        // 不复制用户草稿的对象、光照、渲染或导航设置。
                        staging = TempScenePath();
                        work = NewIsolatedScene(staging);
                    }
                }

                bool changed = Configure(work,name,beam) || !exists;
                if (changed) Save(work,path);
                return changed;
            }
            finally
            {
                if (before.IsValid() && before.isLoaded) SceneManager.SetActiveScene(before);
                if (work.IsValid() && work.isLoaded && (!loaded || work != open)) EditorSceneManager.CloseScene(work,true);
                if (staging != null) AssetDatabase.DeleteAsset(staging);
            }
        }

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component) return component;
            }
            return null;
        }

        private static GameObject Root(Scene scene,string name,Component existing,ref bool changed)
        {
            var go = existing ? existing.gameObject : null;
            if (!go)
                foreach (var root in scene.GetRootGameObjects()) if (root.name == name) { go = root; break; }
            if (!go) { go = new GameObject(name); changed = true; }
            Activate(go,ref changed);
            return go;
        }

        private static void Activate(GameObject go,ref bool changed)
        {
            for (var t = go.transform; t && !go.activeInHierarchy; t = t.parent)
                if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); changed = true; }
        }

        private static T Need<T>(GameObject go,ref bool changed) where T : Component
        {
            if (!go.TryGetComponent<T>(out var component))
            {
                component = go.AddComponent<T>();
                changed = true;
            }
            if (component is Behaviour behaviour && !behaviour.enabled)
            {
                behaviour.enabled = true;
                changed = true;
            }
            return component;
        }

        private static Camera MainCameraIn(Scene scene)
        {
            Camera named = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (camera.CompareTag("MainCamera")) return camera;
                    if (!named && camera.name == "Main Camera") named = camera;
                }
            return named;
        }

        private static bool Configure(Scene scene,string name,Material beam)
        {
            SceneManager.SetActiveScene(scene);
            bool changed = false;
            var cam = MainCameraIn(scene);
            var cameraRoot = Root(scene,"Main Camera",cam,ref changed);
            cam = Need<Camera>(cameraRoot,ref changed);
            if (!cameraRoot.CompareTag("MainCamera")) { cameraRoot.tag = "MainCamera"; changed = true; }
            if (cameraRoot.transform.position.z >= 0)
            {
                var p = cameraRoot.transform.position;
                p.z = -10f;
                cameraRoot.transform.position = p;
                changed = true;
            }
            Need<AudioListener>(cameraRoot,ref changed);
            var background = new Color(.025f,.035f,.08f);
            if (!cam.orthographic || cam.orthographicSize != 5.2f || cam.clearFlags != CameraClearFlags.SolidColor ||
                cam.backgroundColor != background)
            {
                cam.orthographic = true;
                cam.orthographicSize = 5.2f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background;
                changed = true;
            }

            if (name == GameFlowManager.MainMenuScene)
            {
                var menu = Root(scene,name,Find<MainMenuUI>(scene),ref changed);
                Need<LevelSelectUI>(menu,ref changed);
                Need<MainMenuUI>(menu,ref changed);
                var audio = Find<ProceduralAudioManager>(scene);
                var audioRoot = audio ? audio.gameObject : menu;
                Activate(audioRoot,ref changed);
                Need<LevelRuleEvaluator>(audioRoot,ref changed);
                Need<LaserSimulationManager>(audioRoot,ref changed);
                Need<ProceduralAudioManager>(audioRoot,ref changed);
                EnsureIndependentFlow(scene,ref changed);
            }
            else
            {
                Component rig = name == GameFlowManager.GameplayScene ? (Component)Find<LevelLoader>(scene) :
                    Find<AlgorithmLabController>(scene);
                if (!rig) rig = Find<SceneVisualStyler>(scene);
                if (!rig) rig = Find<LaserSimulationManager>(scene);
                var go = Root(scene,name,rig,ref changed);
                Need<LevelRuleEvaluator>(go,ref changed);
                Need<LaserSimulationManager>(go,ref changed);
                Need<ProceduralSpriteFactory>(go,ref changed);
                Need<ProceduralAudioManager>(go,ref changed);
                Need<SceneVisualStyler>(go,ref changed);
                Need<LaserBeamRenderer>(go,ref changed);
                Need<OpticalVFXManager>(go,ref changed);
                Need<CGMathOverlayRenderer>(go,ref changed);
                var pool = Need<BeamSegmentPool>(go,ref changed);
                if (pool.SharedBeamMaterial != beam) { pool.SharedBeamMaterial = beam; changed = true; }
                var input = Need<OpticalInputController>(go,ref changed);
                Need<RotationHandleGizmo>(go,ref changed);
                if (input.WorldCamera != cam) { input.WorldCamera = cam; changed = true; }
                if (name == GameFlowManager.GameplayScene)
                {
                    Need<LevelLoader>(go,ref changed);
                    Need<GameplayHUD>(go,ref changed);
                    Need<VictoryPanelUI>(go,ref changed);
                }
                else Need<AlgorithmLabController>(go,ref changed);
            }
            if (changed) EditorSceneManager.MarkSceneDirty(scene);
            return changed;
        }

        private static void EnsureIndependentFlow(Scene scene,ref bool changed)
        {
            GameFlowManager keeper = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var flow in root.GetComponentsInChildren<GameFlowManager>(true))
                {
                    var t = flow.transform;
                    if (!keeper && !t.parent && t.childCount == 0 && flow.GetComponents<Component>().Length == 2)
                        keeper = flow;
                    else
                    {
                        // 单例 Awake 会持久化整个根节点。仅移除错挂的单例，保留菜单组件及用户子树。
                        Object.DestroyImmediate(flow);
                        changed = true;
                    }
                }
            if (keeper)
            {
                Activate(keeper.gameObject,ref changed);
                Need<GameFlowManager>(keeper.gameObject,ref changed);
                return;
            }
            new GameObject("Game Flow",typeof(GameFlowManager));
            changed = true;
        }
    }
}
