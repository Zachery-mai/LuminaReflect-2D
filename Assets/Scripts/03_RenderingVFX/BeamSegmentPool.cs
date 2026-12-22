// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>按历史峰值保留三层光束、点缓冲、宽度曲线和沿程能量纹理。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ProceduralSpriteFactory))]
    public sealed class BeamSegmentPool : MonoBehaviour
    {
        internal sealed class Chain
        {
            private readonly List<Vector2> points = new List<Vector2>();
            private readonly List<float> energies = new List<float>();
            private readonly List<float> distances = new List<float>();
            private readonly LineRenderer[] lines;
            private readonly AnimationCurve widths = new AnimationCurve();
            private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            private readonly Transform root;
            private Texture2D profile;
            private Color32[] samples;
            private float length;
            private int firstId, lastId;
            private LaserColor color;
            private bool inside;

            internal Chain(Transform parent,Material ink)
            {
                root=VisualGeometry.Child(parent,"Beam chain");
                lines=new[] {
                    VisualGeometry.Line(root,"Outer Glow",ink,LuminaSorting.LaserGlow),
                    VisualGeometry.Line(root,"Main Beam",ink,LuminaSorting.LaserCore),
                    VisualGeometry.Line(root,"Hot Core",ink,LuminaSorting.LaserCore,1)
                };
                foreach (var line in lines)
                {
                    line.numCornerVertices=4;
                    line.numCapVertices=4;
                    line.textureMode=LineTextureMode.Stretch;
                }
            }
            internal bool Connects(RaySegment s) => s.ParentSegmentId==lastId && color==s.Color &&
                inside==s.IsInternalRefraction && (points[points.Count-1]-s.StartPoint).sqrMagnitude<1e-9f;
            internal void Begin(RaySegment s)
            {
                points.Clear(); distances.Clear(); energies.Clear();
                firstId=s.SegmentId; length=0; color=s.Color; inside=s.IsInternalRefraction;
                points.Add(s.StartPoint); distances.Add(0f);
                root.gameObject.SetActive(true);
            }
            internal void Add(RaySegment s)
            {
                length+=Vector2.Distance(s.StartPoint,s.EndPoint);
                points.Add(s.EndPoint);
                distances.Add(length);
                energies.Add(Mathf.Lerp(.55f,1f,Mathf.Clamp01(s.Energy)));
                lastId=s.SegmentId;
            }
            internal void Hide() => root.gameObject.SetActive(false);
            /// <summary>回放时只改变已抵达的顶点和未走完的末段，不重复上传宽度曲线和能量纹理。</summary>
            internal void Reveal(BeamWavefront wave)
            {
                float distance=wave.Distance-wave[firstId].Start;
                if (distance<=0f)
                {
                    foreach (var line in lines) line.positionCount=0;
                    return;
                }
                int end=1;
                while (end<points.Count-1 && distances[end]<distance) end++;
                float t=Mathf.InverseLerp(distances[end-1],distances[end],distance);
                Vector2 tip=Vector2.Lerp(points[end-1],points[end],t);
                foreach (var line in lines)
                {
                    int changed=Mathf.Max(0,line.positionCount-1);
                    line.positionCount=end+1;
                    for (int i=changed;i<end;i++) line.SetPosition(i,points[i]);
                    line.SetPosition(end,tip);
                }
            }
            internal void SetMaterial(Material material)
            {
                foreach (var line in lines) line.sharedMaterial=material;
            }
            internal void Dispose()
            {
                if (profile) Destroy(profile);
                if (root) Destroy(root.gameObject);
            }

            internal void Draw(Vector2 visibleHalfSize)
            {
                // 宽度沿弧长插值。单独的线性纹理让超过八个拐点的链也能保留各段透明度。
                int n=points.Count;
                while (widths.length>0) widths.RemoveKey(widths.length-1);
                for (int i=0;i<n;i++)
                {
                    float value=Energy(i);
                    float left=i==0 ? 0 : Slope(i-1,i);
                    float right=i==n-1 ? 0 : Slope(i,i+1);
                    widths.AddKey(new Keyframe(distances[i]/length,value,left,right));
                }
                int size=Mathf.Clamp(Mathf.NextPowerOfTwo(n*8),64,2048);
                if (!profile || size>profile.width)
                {
                    if (profile) Destroy(profile);
                    profile=new Texture2D(size,1,TextureFormat.RGBA32,false,true) {
                        name="Beam energy",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
                    samples=new Color32[size];
                    properties.SetTexture("_EnergyTex",profile);
                }
                int edge=0;
                for (int i=0;i<samples.Length;i++)
                {
                    float distance=length*i/(samples.Length-1);
                    while (edge<n-2 && distance>distances[edge+1]) edge++;
                    float t=Mathf.InverseLerp(distances[edge],distances[edge+1],distance);
                    byte channel=(byte)Mathf.RoundToInt(255*Mathf.Lerp(Energy(edge),Energy(edge+1),t));
                    samples[i]=new Color32(channel,channel,channel,255);
                }
                profile.SetPixelData(samples,0);
                profile.Apply(false);
                properties.SetFloat("_PulseDensity",Mathf.Max(1f,length*1.7f));
                properties.SetFloat("_FlowSpeed",.75f/Mathf.Max(.5f,length));
                properties.SetVector("_VisibleHalfSize",new Vector4(visibleHalfSize.x,visibleHalfSize.y,0,0));
                Color rgb=color.ToUnityColor();
                Layer(0,.36f,rgb,.23f);
                Layer(1,.12f,rgb,.9f);
                Layer(2,.045f,Color.Lerp(rgb,Color.white,.86f),1f);
            }
            private float Energy(int i) => energies[Mathf.Min(i,energies.Count-1)];
            private float Slope(int a,int b) => (Energy(b)-Energy(a))*length/(distances[b]-distances[a]);
            private void Layer(int index,float width,Color tint,float alpha)
            {
                var line=lines[index];
                line.positionCount=points.Count;
                for (int i=0;i<points.Count;i++) line.SetPosition(i,points[i]);
                line.widthCurve=widths;
                line.widthMultiplier=width;
                tint.a=alpha;
                line.startColor=line.endColor=tint;
                line.SetPropertyBlock(properties);
            }
        }

        private readonly List<Chain> chains=new List<Chain>();
        [SerializeField] private Material sharedBeamMaterial;
        /// <summary>构建场景使用工程材质。独立创建的光束池仍可使用程序化工厂提供的材质。</summary>
        public Material SharedBeamMaterial
        {
            get => sharedBeamMaterial;
            set
            {
                if (sharedBeamMaterial==value) return;
                sharedBeamMaterial=value;
                if (chains.Count==0) return;
                var current=ResolveMaterial();
                foreach (var chain in chains) chain.SetMaterial(current);
            }
        }
        private Material ResolveMaterial() => sharedBeamMaterial ? sharedBeamMaterial : GetComponent<ProceduralSpriteFactory>().BeamMaterial;
        private int used;
        /// <summary>以世界原点为中心的显示半宽高。零值保持全屏显示，独立光学实验不裁切。</summary>
        public Vector2 VisibleHalfSize { get; set; }
        internal void Begin() => used=0;
        internal Chain Take(RaySegment segment)
        {
            if (used==chains.Count) chains.Add(new Chain(transform,ResolveMaterial()));
            var chain=chains[used++];
            chain.Begin(segment);
            return chain;
        }
        internal void End()
        {
            for (int i=0;i<used;i++) chains[i].Draw(VisibleHalfSize);
            for (int i=used;i<chains.Count;i++) chains[i].Hide();
        }
        internal void Reveal(BeamWavefront wave)
        {
            for (int i=0;i<used;i++) chains[i].Reveal(wave);
        }
        public int Capacity => chains.Count;
        public int ActiveChains => used;
        private void OnDestroy() { foreach (var chain in chains) chain.Dispose(); }
    }
}
