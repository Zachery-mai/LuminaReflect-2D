// Module 3: 光束渲染与场景美术 (翟子璇) — 真实相机和运行时池化验证
using System;
using System.Collections;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lumina.Tests.PlayMode
{
    public sealed class RenderingIntegrationTests
    {
        private GameObject root;
        [SetUp] public void Create() => root=new GameObject("Rendering test");
        [TearDown] public void Cleanup() => Object.DestroyImmediate(root);

        private static RaySegment Segment(int id,int parent,int chain,Vector2 a,Vector2 b,float energy)
        {
            return new RaySegment { SegmentId=id,ParentSegmentId=parent,ChainId=chain,StartPoint=a,
                EndPoint=b,Direction=(b-a).normalized,Color=LaserColor.Red,Energy=energy };
        }
        private static RayTraceResult Interleaved()
        {
            var r=new RayTraceResult();
            r.Segments.Add(Segment(0,-1,8,Vector2.left,Vector2.zero,1));
            r.Segments.Add(Segment(1,-1,9,Vector2.down,Vector2.right,1));
            r.Segments.Add(Segment(2,0,8,Vector2.zero,Vector2.up,.6f));
            return r;
        }
        [Test]
        public void BeamPoolMergesInterleavedBfsWithoutManagedAllocationsAfterWarmup()
        {
            var beams=root.AddComponent<LaserBeamRenderer>();
            var pool=root.GetComponent<BeamSegmentPool>();
            var r=Interleaved();
            for (int i=0;i<4;i++) beams.Render(r);
            Assert.AreEqual(2,pool.ActiveChains);
            var lines=root.GetComponentsInChildren<LineRenderer>();
            Assert.AreEqual(6,lines.Length);
            Assert.AreEqual(3,lines.Count(l=>l.positionCount==3));
            Assert.IsTrue(lines.All(l=>l.numCornerVertices==4 && l.numCapVertices==4));
            var outer=lines.First(l=>l.sortingLayerName=="LaserGlow" && l.positionCount==3);
            Assert.AreEqual(.36f,outer.widthMultiplier);
            Assert.Greater(outer.widthCurve.Evaluate(0),outer.widthCurve.Evaluate(1));
            Assert.AreEqual(4,lines.Count(l=>l.sortingLayerName=="LaserCore"));
            long before=GC.GetAllocatedBytesForCurrentThread();
            for (int i=0;i<32;i++) beams.Render(r);
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            Assert.AreEqual(0,bytes,"热路径托管分配");
            beams.Render(null);
            Assert.AreEqual(0,pool.ActiveChains);
            beams.Render(r);
            Assert.AreEqual(2,pool.Capacity);
            Assert.AreSame(outer,root.GetComponentsInChildren<LineRenderer>().First(l=>l==outer));
        }

        [UnityTest]
        public IEnumerator StylerRespondsToInputSelectionHintAndCharge()
        {
            var styler=root.AddComponent<SceneVisualStyler>();
            var sim=root.GetComponent<LaserSimulationManager>();
            var input=root.AddComponent<OpticalInputController>();
            var optic=new GameObject("mirror");
            optic.transform.SetParent(root.transform,false);
            optic.AddComponent<BoxCollider2D>().size=new Vector2(2,.15f);
            var mirror=optic.AddComponent<InteractableOptic>();
            mirror.Configure(20,new OpticPose(Vector2.zero,0),new OpticPose(Vector2.right,20),
                new OpticConstraints {MoveMode=MoveConstraintMode.Rail,RailStart=Vector2.left,RailEnd=Vector2.right,
                    UseAngleLimit=true,MinAngleDeg=-30,MaxAngleDeg=30});
            var emitter=new GameObject("emitter");
            emitter.transform.SetParent(root.transform,false); emitter.transform.position=Vector2.up*2;
            emitter.AddComponent<LaserEmitter>().LocalDirection=Vector2.down;
            var receiver=new GameObject("receiver");
            receiver.transform.SetParent(root.transform,false); receiver.transform.position=Vector2.one*3;
            receiver.AddComponent<BoxCollider2D>();
            var target=receiver.AddComponent<TargetReceiver>();
            yield return null;
            sim.Select(mirror); sim.Tick(.01f);
            var overlay=root.GetComponent<CGMathOverlayRenderer>();
            input.ProcessInput(new OpticalInputFrame {Tab=true});
            Assert.IsTrue(overlay.IsVisible);
            Assert.IsTrue(root.GetComponentsInChildren<TextMesh>().Any(t=>t.text.Contains("θi=") && t.text.Contains("θr=")));
            input.ProcessInput(new OpticalInputFrame {Tab=true});
            Assert.IsEmpty(root.GetComponentsInChildren<TextMesh>());
            Assert.AreSame(mirror,styler.ShowHint());
            Assert.IsTrue(sim.Rules.UsedHint);
            yield return null;
            Assert.IsTrue(root.GetComponentsInChildren<MeshRenderer>().Any(m=>m.sortingLayerName=="Optics"));
            var vfx=root.GetComponent<OpticalVFXManager>();
            Assert.IsTrue(vfx.GetComponentsInChildren<ParticleSystemRenderer>().All(p=>p.sortingLayerName=="VFX"));
            target.Advance(LaserColor.White,1);
            var audio=root.GetComponent<ProceduralAudioManager>();
            foreach (LabSound type in Enum.GetValues(typeof(LabSound)))
            {
                var clip=audio.GetClip(type);
                float[] data=new float[clip.samples];
                clip.GetData(data,0);
                Assert.That(data.Max(),Is.GreaterThan(.1f));
                Assert.Less(data.Max(),1f);
                Assert.AreSame(clip,audio.GetClip(type));
            }
            audio.Muted=true; audio.Volume=.35f;
            var source=root.GetComponentInChildren<AudioSource>();
            Assert.IsTrue(source.mute);
            Assert.AreEqual(.35f,source.volume);
            sim.ResetAllOpticsToInitial();
            Assert.IsFalse(sim.Rules.UsedHint);
        }

        [UnityTest]
        public IEnumerator TirNormalAndReceiverPulsesFollowActualEvents()
        {
            var manager=root.AddComponent<LaserSimulationManager>();
            var overlay=root.AddComponent<CGMathOverlayRenderer>();
            root.AddComponent<OpticalVFXManager>();
            var prism=new GameObject("Prism"); prism.transform.SetParent(root.transform,false);
            prism.AddComponent<PolygonCollider2D>().points=new[] {Vector2.zero,Vector2.right*3,Vector2.up*3};
            prism.AddComponent<OpticalSurfaceBehaviour>().SurfaceType=OpticalSurfaceType.RefractiveBlock;
            var emitter=new GameObject("Blue source"); emitter.transform.SetParent(root.transform,false);
            emitter.transform.position=new Vector2(-2,1);
            emitter.AddComponent<LaserEmitter>().Color=LaserColor.Blue;
            var t=new GameObject("Target"); t.transform.SetParent(root.transform,false);
            t.transform.position=new Vector2(2,-2);
            t.AddComponent<BoxCollider2D>().size=Vector2.one*.3f;
            var receiver=t.AddComponent<TargetReceiver>();
            receiver.RequiredColor=LaserColor.Blue;
            overlay.SetVisible(true);
            manager.Tick(.6f);
            yield return null;
            Assert.IsTrue(receiver.IsCharged);
            Assert.IsTrue(root.GetComponentsInChildren<TextMesh>().Any(l=>l.text.Contains("TIR!")));
            var waves=root.GetComponentsInChildren<LineRenderer>().Where(l=>l.name=="Charge wave").ToArray();
            Assert.AreEqual(1,waves.Length);
            Assert.AreEqual("VFX",waves[0].sortingLayerName);
            Assert.IsTrue(waves[0].enabled);
            manager.ResetAllOpticsToInitial();
            Assert.IsFalse(waves[0].enabled);
            manager.Tick(.6f);
            Assert.IsTrue(waves[0].enabled);
            Assert.AreEqual(1,root.GetComponentsInChildren<LineRenderer>().Count(l=>l.name=="Charge wave"));
        }

        [UnityTest]
        public IEnumerator InvalidatingTheManagerClearsItsPooledVisualsAndTheyCanBeReused()
        {
            root.AddComponent<SceneVisualStyler>();
            var sim=root.GetComponent<LaserSimulationManager>();
            var overlay=root.GetComponent<CGMathOverlayRenderer>();
            var pool=root.GetComponent<BeamSegmentPool>();
            var vfx=root.GetComponent<OpticalVFXManager>();

            var emitter=new GameObject("Source");
            emitter.transform.SetParent(root.transform,false);
            emitter.transform.position=Vector2.left*2;
            emitter.AddComponent<LaserEmitter>();
            var receiver=new GameObject("Receiver");
            receiver.transform.SetParent(root.transform,false);
            receiver.AddComponent<BoxCollider2D>();
            receiver.AddComponent<TargetReceiver>();
            overlay.SetVisible(true);
            sim.Tick(.6f);
            yield return null;
            Assert.Greater(pool.ActiveChains,0);
            Assert.IsNotEmpty(root.GetComponentsInChildren<TextMesh>());
            Assert.IsTrue(vfx.transform.Find("Optical effects").GetComponentsInChildren<SpriteRenderer>().Any(s=>s.enabled));

            sim.enabled=false;
            Assert.AreEqual(0,pool.ActiveChains);
            Assert.IsEmpty(root.GetComponentsInChildren<TextMesh>());
            var effects=vfx.transform.Find("Optical effects");
            Assert.IsFalse(effects.GetComponentsInChildren<SpriteRenderer>().Any(s=>s.enabled));
            Assert.IsFalse(effects.GetComponentsInChildren<LineRenderer>().Any(l=>l.enabled));
            Assert.IsFalse(effects.GetComponentsInChildren<ParticleSystem>().Any(p=>p.particleCount>0));

            root.SetActive(false);
            overlay.SetVisible(true);
            Assert.IsFalse(overlay.IsVisible);
            root.SetActive(true);
            sim.enabled=true;
            overlay.SetVisible(true);
            sim.Tick(0);
            Assert.Greater(pool.ActiveChains,0);
            Assert.IsNotEmpty(root.GetComponentsInChildren<TextMesh>());
            Object.Destroy(root);
            yield return null;
            Assert.IsFalse(root);
        }

        [Test]
        public void EveryArtKindHasACachedProceduralTexture()
        {
            var factory=root.AddComponent<ProceduralSpriteFactory>();
            foreach (LabSprite kind in Enum.GetValues(typeof(LabSprite)))
            {
                var sprite=factory.GetSprite(kind);
                Assert.GreaterOrEqual(sprite.texture.width,256);
                Assert.AreSame(sprite.texture,factory.GetTexture(kind));
                Assert.AreSame(sprite,factory.GetSprite(kind));
                Assert.Greater(sprite.texture.mipmapCount,1);
            }
            Assert.AreNotSame(factory.GetSprite(LabSprite.Filter,LaserColor.Red),factory.GetSprite(LabSprite.Filter,LaserColor.Cyan));
        }

        [UnityTest]
        public IEnumerator CameraDrawsBeamInUrp2DAndBuiltin()
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) Assert.Ignore("像素回读需要图形设备");
            var quality=QualitySettings.renderPipeline;
            var global=GraphicsSettings.defaultRenderPipeline;
            var rt=new RenderTexture(256,128,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(256,128,TextureFormat.RGB24,false);
            var camObject=new GameObject("Beam camera");
            camObject.transform.SetParent(root.transform,false);
            var cam=camObject.AddComponent<Camera>();
            cam.transform.position=Vector3.back*10;
            cam.orthographic=true; cam.orthographicSize=2; cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=Color.black; cam.targetTexture=rt; cam.allowMSAA=false;
            var beams=root.AddComponent<LaserBeamRenderer>();
            root.GetComponent<LaserSimulationManager>().enabled=false;
            var beamShader=root.GetComponent<ProceduralSpriteFactory>().BeamMaterial.shader;
            Assert.AreEqual(ProceduralSpriteFactory.BeamShaderName,beamShader.name);
            Assert.IsTrue(beamShader.isSupported);
            var r=new RayTraceResult();
            r.Segments.Add(Segment(0,-1,1,Vector2.left*3,Vector2.right*3,1));
            beams.Render(r);
            try
            {
                for (int pass=quality || global ? 0 : 1;pass<2;pass++)
                {
                    if (pass==1) { QualitySettings.renderPipeline=null; GraphicsSettings.defaultRenderPipeline=null; }
                    yield return null; yield return null;
                    Assert.AreEqual(pass==1,GraphicsSettings.currentRenderPipeline==null);
                    var previous=RenderTexture.active;
                    try
                    {
                        RenderTexture.active=rt;
                        image.ReadPixels(new Rect(0,0,256,128),0,0);
                    }
                    finally { RenderTexture.active=previous; }
                    var pixels=image.GetPixels32();
                    int red=0, pink=0;
                    foreach (var p in pixels)
                    {
                        if (p.r>32 && p.r>p.g+20 && p.r>p.b+20) red++;
                        if (p.r>160 && p.b>160 && p.g<45) pink++;
                    }
                    TestContext.WriteLine($"{(pass==0 ? "URP" : "Built-in")} | {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceType} | {red} red pixels, {pink} pink pixels");
                    Assert.Greater(red,160,"未绘制红色光束，管线序号 "+pass);
                    Assert.AreEqual(0,pink);
                    Assert.Less(pixels[16*256+128].r,12);
                }
            }
            finally
            {
                cam.targetTexture=null;
                GraphicsSettings.defaultRenderPipeline=global; QualitySettings.renderPipeline=quality;
                rt.Release(); Object.Destroy(rt); Object.Destroy(image);
            }
        }
    }
}
