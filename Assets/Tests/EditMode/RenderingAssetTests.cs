// Module 3: 光束渲染与场景美术 (翟子璇) — 工程资源回归
using System.Linq;
using Lumina.RenderingVFX;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lumina.Tests.EditMode
{
    public sealed class RenderingAssetTests
    {
        [Test]
        public void SortingLayerNamesAndOrderMatchDesign()
        {
            var names=SortingLayer.layers.Select(l=>l.name).ToList();
            var expected="Background Constraints Obstacles Optics LaserGlow LaserCore VFX MathOverlay InteractionGizmos WorldUI".Split(' ');
            CollectionAssert.AreEqual(expected,LuminaSorting.Ordered);
            CollectionAssert.AreEqual(expected,names.Where(expected.Contains));
        }
        [Test]
        public void BeamShaderImportsAndIsRetainedForPlayer()
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/LaserBeam2D.shader");
            Assert.IsNotNull(shader);
            Assert.AreEqual(ProceduralSpriteFactory.BeamShaderName,shader.name);
            if (SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var material=new Material(shader);
                try { ShaderUtil.CompilePass(material,0,true); }
                finally { Object.DestroyImmediate(material); }
            }
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var entries=settings.FindProperty("m_AlwaysIncludedShaders");
            Assert.IsTrue(Enumerable.Range(0,entries.arraySize).Any(i=>entries.GetArrayElementAtIndex(i).objectReferenceValue==shader));
            foreach (var path in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(shader)))
                Assert.IsFalse(path.StartsWith("Packages/"));
        }
    }
}
