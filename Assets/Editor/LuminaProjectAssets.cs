// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lumina.Editor
{
    /// <summary>在独立预览场景中组装元件模板；已存在的有效资产保留原 GUID 与作者配置。</summary>
    public static class LuminaProjectAssets
    {
        public const string BeamMaterialPath = "Assets/Materials/LaserBeamMat.mat";
        private const string PrefabDirectory = "Assets/Prefabs";

        /// <summary>在物理层配置完成后补齐共享材质与十种预制体，返回正式场景使用的光束材质。</summary>
        public static Material EnsureAssets()
        {
            int opticalLayer = ResolveLayer(LuminaPhysicsLayers.OpticalSurface);
            int obstacleLayer = ResolveLayer(LuminaPhysicsLayers.Obstacle);
            int interactableLayer = ResolveLayer(LuminaPhysicsLayers.Interactable);
            EnsureFolder("Materials");
            EnsureFolder("Prefabs");
            var material = EnsureBeamMaterial();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                EnsurePrefab(preview, "LaserEmitter", opticalLayer, t =>
                    t.Component<LaserEmitter>(emitter => emitter.MuzzleOffset = Vector2.right * .33f));
                EnsurePrefab(preview, "PlaneMirror", interactableLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.PlaneMirror, 1.3f, .12f);
                    t.Interactive(MoveConstraintMode.Area);
                });
                EnsurePrefab(preview, "FixedMirror", opticalLayer, t =>
                    t.BoxSurface(OpticalSurfaceType.PlaneMirror, 1.3f, .12f));
                EnsurePrefab(preview, "BeamSplitter", interactableLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.BeamSplitter, 1.3f, .14f);
                    t.Interactive(MoveConstraintMode.Locked);
                });
                EnsurePrefab(preview, "ColorFilter", opticalLayer, t =>
                    t.BoxSurface(OpticalSurfaceType.ColorFilter, 1.3f, .15f, s => s.SurfaceColor = LaserColor.Red));
                EnsurePrefab(preview, "RefractiveBlock", interactableLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.RefractiveBlock, 1.8f, .9f, s => s.RefractiveIndex = 1.5f);
                    t.Interactive(MoveConstraintMode.Locked);
                });
                EnsurePrefab(preview, "Obstacle", obstacleLayer, t =>
                    t.BoxSurface(OpticalSurfaceType.Absorber, 1.6f, .36f));
                EnsurePrefab(preview, "TargetReceiver", opticalLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.Receiver, .55f, .55f);
                    t.Component<TargetReceiver>(receiver => receiver.RequiredColor = LaserColor.Red);
                });
                EnsurePrefab(preview, "OpticalSwitch", opticalLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.OpticalSwitch, .5f, .5f);
                    t.Component<OpticalSwitch>(opticalSwitch => opticalSwitch.RequiredColor = LaserColor.Red);
                });
                EnsurePrefab(preview, "LaserGate", obstacleLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.Absorber, 1.4f, .26f);
                    // 未绑定的门保持关闭。关卡组装器设置本关的开关 ID。
                    t.Component<LaserGate>();
                });
                EnsurePrefab(preview, "HazardNode", opticalLayer, t =>
                {
                    t.BoxSurface(OpticalSurfaceType.Hazard, .58f, .58f);
                    t.Component<HazardNode>();
                });
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            return material;
        }

        private static int ResolveLayer(string name)
        {
            int layer = LayerMask.NameToLayer(name);
            if (layer < 0) throw new InvalidOperationException("请先通过项目构建器注册物理层 " + name);
            return layer;
        }

        private static void EnsureFolder(string name)
        {
            if (AssetDatabase.IsValidFolder("Assets/" + name)) return;
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", name)))
                throw new IOException("无法创建工程目录 Assets/" + name);
        }

        private static Material EnsureBeamMaterial()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/LaserBeam2D.shader");
            if (!shader) throw new InvalidOperationException("未导入光束 Shader");
            var existing = AssetDatabase.LoadMainAssetAtPath(BeamMaterialPath);
            if (existing)
            {
                if (!(existing is Material material)) throw new IOException("材质路径被其他资产占用 " + BeamMaterialPath);
                if (material.shader != shader)
                {
                    material.shader = shader;
                    EditorUtility.SetDirty(material);
                    AssetDatabase.SaveAssetIfDirty(material);
                }
                return material;
            }
            var beam = new Material(shader) { name = "LaserBeamMat" };
            AssetDatabase.CreateAsset(beam, BeamMaterialPath);
            return beam;
        }

        private static void EnsurePrefab(Scene scene, string name, int layer, Action<Template> assemble)
        {
            string path = PrefabDirectory + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing && !PrefabUtility.IsPartOfPrefabAsset(existing))
                throw new IOException("预制体路径被其他资产占用 " + path);

            var root = existing ? PrefabUtility.LoadPrefabContents(path)
                : EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave);
            try
            {
                if (!existing)
                {
                    SceneManager.MoveGameObjectToScene(root, scene);
                    root.hideFlags = HideFlags.None;
                }
                var template = new Template(root, layer);
                assemble(template);
                if (existing && !template.Changed) return;
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved) throw new IOException("无法保存预制体 " + path);
            }
            finally
            {
                if (existing) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>仅补缺少的组件，并修复表面类型、物理层等结构要求；健康组件保留作者设置。</summary>
        private sealed class Template
        {
            private readonly GameObject root;
            public bool Changed { get; private set; }

            public Template(GameObject root, int layer)
            {
                this.root = root;
                if (root.layer == layer) return;
                root.layer = layer;
                Changed = true;
            }

            public T Component<T>(Action<T> initialize = null) where T : Component
            {
                var component = root.GetComponent<T>();
                if (component) return component;
                component = root.AddComponent<T>();
                initialize?.Invoke(component);
                Changed = true;
                return component;
            }

            public void BoxSurface(OpticalSurfaceType type, float width, float height,
                Action<OpticalSurfaceBehaviour> initialize = null)
            {
                // 两个追踪后端都接受自定义凸多边形；只在没有这种碰撞器时补齐默认盒。
                if (!root.GetComponent<PolygonCollider2D>())
                    Component<BoxCollider2D>(box => box.size = new Vector2(width, height));
                var surface = Component<OpticalSurfaceBehaviour>(initialize);
                if (surface.SurfaceType != type || surface.SurfaceId != surface.GetInstanceID())
                {
                    // 模板的 ID 0 由各实例生成唯一 ID。JSON 布局可随后通过 Configure 独立赋值。
                    surface.Configure(0, type);
                    Changed = true;
                }
            }

            public void Interactive(MoveConstraintMode movement)
            {
                Component<Rigidbody2D>(body => body.bodyType = RigidbodyType2D.Kinematic);
                Component<InteractableOptic>(optic =>
                {
                    // Awake 会使用拖入场景后的位姿作为初始位姿。
                    optic.Constraints.MoveMode = movement;
                    optic.Constraints.CanRotate = true;
                });
            }
        }
    }
}
