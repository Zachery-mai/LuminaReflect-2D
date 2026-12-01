// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    public enum LabSprite
    {
        Grid, Glow, Star, Mirror, Splitter, Filter, Glass, Emitter, Switch, Gate, Receiver, HandleRing, RailNode, Wall
    }

    /// <summary>按需栅格化解析距离场，缓存本关的纹理、精灵和共享材质，在离场时统一释放。</summary>
    [DisallowMultipleComponent]
    public sealed class ProceduralSpriteFactory : MonoBehaviour
    {
        private readonly Dictionary<(LabSprite,LaserColor),Sprite> sprites = new Dictionary<(LabSprite,LaserColor),Sprite>();
        private readonly Dictionary<(LabSprite,LaserColor),Material> inks = new Dictionary<(LabSprite,LaserColor),Material>();
        private readonly List<Object> owned = new List<Object>();
        private Material beam, additive, solid;
        public const string BeamShaderName = "Lumina/LaserBeam2D";
        public Material BeamMaterial => beam ? beam : (beam = MaterialFor(BeamShaderName));
        public Material SolidMaterial => solid ? solid : (solid = MaterialFor("Sprites/Default"));
        public Material AdditiveMaterial
        {
            get
            {
                if (additive) return additive;
                additive = MaterialFor(BeamShaderName);
                additive.SetFloat("_Textured",1);
                return additive;
            }
        }

        private Material MaterialFor(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (!shader) throw new System.InvalidOperationException("缺少项目 Shader " + shaderName);
            var material = new Material(shader) { name = shaderName + " (runtime)" };
            owned.Add(material);
            return material;
        }

        private static LaserColor Palette(LabSprite kind,LaserColor color) =>
            kind == LabSprite.Filter || kind == LabSprite.Emitter || kind == LabSprite.Receiver || kind == LabSprite.Switch
                ? color : LaserColor.White;

        public Texture2D GetTexture(LabSprite kind,LaserColor color = LaserColor.White) => GetSprite(kind,color).texture;

        public Sprite GetSprite(LabSprite kind,LaserColor color = LaserColor.White)
        {
            color = Palette(kind,color);
            if (sprites.TryGetValue((kind,color),out var sprite)) return sprite;
            bool bar = kind == LabSprite.Mirror || kind == LabSprite.Splitter || kind == LabSprite.Filter || kind == LabSprite.Gate;
            int w = bar ? 384 : 256, h = bar ? 96 : 256;
            var texture = new Texture2D(w,h,TextureFormat.RGBA32,true) {
                name = kind + " " + color, wrapMode = kind == LabSprite.Grid ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            var pixels = new Color32[w*h];
            Color tint = color == LaserColor.None ? Ice : color.ToUnityColor();
            float aa = 2f / Mathf.Min(w,h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y*w+x] = Paint(kind,(x+.5f)*2/w-1,(y+.5f)*2/h-1,aa,tint);
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            sprite = Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*.5f,h,0,SpriteMeshType.FullRect);
            sprite.name = texture.name;
            owned.Add(texture);
            owned.Add(sprite);
            sprites.Add((kind,color),sprite);
            return sprite;
        }

        internal Material SurfaceInk(LabSprite kind,LaserColor color)
        {
            color = Palette(kind,color);
            if (inks.TryGetValue((kind,color),out var ink)) return ink;
            ink = MaterialFor("Sprites/Default");
            ink.mainTexture = GetTexture(kind,color);
            inks.Add((kind,color),ink);
            return ink;
        }

        private static readonly Color Ink = new Color(.045f,.065f,.14f);
        private static readonly Color Steel = new Color(.22f,.32f,.46f);
        private static readonly Color Ice = new Color(.53f,.95f,1f);
        private static readonly Color Amber = new Color(1f,.66f,.22f);
        private static float Fill(float signedDistance,float aa) => Mathf.Clamp01(.5f - signedDistance/aa);
        private static float Stroke(float d,float width,float aa) => Fill(Mathf.Abs(d)-width,aa);
        private static float RepeatLine(float t) => Mathf.Abs(Mathf.Repeat(t+.5f,1)-.5f);
        private static Color Alpha(Color color,float a) { color.a = a; return color; }
        private static Color Paint(LabSprite kind,float x,float y,float aa,Color tint)
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), r = Mathf.Sqrt(x*x+y*y);
            if (kind == LabSprite.Grid)
            {
                float minor = Stroke(Mathf.Min(RepeatLine(x*2),RepeatLine(y*2)),.009f,aa*2);
                float major = Stroke(1-Mathf.Max(ax,ay),.008f,aa);
                var paper = Color.Lerp(new Color(.029f,.039f,.105f),new Color(.10f,.145f,.25f),minor*.67f);
                paper = Color.Lerp(paper,new Color(.16f,.24f,.36f),major*.75f);
                return Color.Lerp(paper,Steel,Fill(Mathf.Max(1-ax,1-ay)-.023f,aa));
            }
            if (kind == LabSprite.Glow || kind == LabSprite.Star)
            {
                float light = Mathf.Exp(-5.5f*r*r)*Mathf.Clamp01((1-r)*5);
                if (kind == LabSprite.Star)
                    light = Mathf.Clamp01(.52f*light + Mathf.Exp(-32*ay-3*ax) + Mathf.Exp(-32*ax-3*ay))
                        * Mathf.Clamp01((1-r)*8);
                return Alpha(Color.white,light);
            }
            if (kind == LabSprite.HandleRing || kind == LabSprite.RailNode)
            {
                float mask = kind == LabSprite.RailNode ? Mathf.Max(Stroke(r-.65f,.085f,aa),Fill(r-.25f,aa))
                    : Mathf.Max(Stroke(r-.85f,.035f,aa),Fill(Mathf.Sqrt((x-.84f)*(x-.84f)+y*y)-.14f,aa));
                return Alpha(Ice,mask);
            }
            if (kind == LabSprite.Receiver || kind == LabSprite.Switch)
            {
                float shape = kind == LabSprite.Switch ? Mathf.Max((ax+ay)*.74f,Mathf.Max(ax,ay)) : r;
                var c = Color.Lerp(Ink,Steel,Fill(shape-.92f,aa));
                c = Color.Lerp(c,Ink,Fill(shape-.80f,aa));
                c = Color.Lerp(c,Color.Lerp(tint,Color.white,.28f),Stroke(shape-.70f,.035f,aa));
                c = Color.Lerp(c,tint,Stroke(r-.39f,.025f,aa));
                c = Color.Lerp(c,Ice,Fill(r-.14f,aa));
                float ticks = Stroke(Mathf.Min(ax,ay),.024f,aa)*Stroke(r-.83f,.085f,aa);
                return Alpha(Color.Lerp(c,Ice,ticks),Fill(shape-.96f,aa));
            }
            float frame = Mathf.Max(ax,ay);
            float stripe = Stroke(RepeatLine(x*5+y*1.2f),.12f,aa*4);
            float bolts = Fill(Mathf.Sqrt((ax-.89f)*(ax-.89f)*6+(ay-.67f)*(ay-.67f))-.07f,aa);
            var body = Color.Lerp(Ink,Steel,(y+1)*.42f);
            switch (kind)
            {
                case LabSprite.Mirror:
                    body = Color.Lerp(body,Steel,stripe*.27f*Fill(y+.12f,aa));
                    body = Color.Lerp(body,new Color(.12f,.55f,.72f),Fill(.37f-y,aa));
                    body = Color.Lerp(body,Ice,Fill(.68f-y,aa));
                    body = Color.Lerp(body,Color.white,Stroke(y-.90f,.035f,aa));
                    break;
                case LabSprite.Splitter:
                case LabSprite.Filter:
                case LabSprite.Glass:
                    Color glass = kind == LabSprite.Filter ? tint : Ice;
                    float lattice = Stroke(RepeatLine(x*5-y*1.2f),.035f,aa*4);
                    float detail = kind == LabSprite.Filter ? Mathf.Max(lattice,stripe*.65f) :
                        kind == LabSprite.Glass ? Stroke(x+.58f*y+.14f,.025f,aa) : stripe;
                    body = Color.Lerp(Ink,glass,.48f + .42f*detail);
                    float rim = Mathf.Max(Stroke(ax-.965f,.021f,aa),Stroke(ay-.91f,.052f,aa));
                    body = Color.Lerp(body,Color.Lerp(glass,Color.white,.55f),rim);
                    return Alpha(body,Fill(frame-.995f,aa)*(.32f+.63f*Mathf.Max(rim,detail*.64f)));
                case LabSprite.Emitter:
                    float bevel = Mathf.Max(ay-.64f,ax+.57f*ay-1.12f);
                    body = Color.Lerp(body,Steel,Stroke(bevel+.07f,.055f,aa));
                    body = Color.Lerp(body,tint,Fill(.45f-x,aa)*Stroke(ay,.34f,aa));
                    body = Color.Lerp(body,Ice,Stroke(x-.82f,.045f,aa)*Fill(ay-.45f,aa));
                    body = Color.Lerp(body,Steel,stripe*.35f*Fill(x+.1f,aa));
                    return Alpha(body,Fill(Mathf.Max(bevel,ax-.96f),aa));
                case LabSprite.Gate:
                    body = Color.Lerp(body,Amber,stripe*Fill(ay-.64f,aa)*.83f);
                    break;
                case LabSprite.Wall:
                    body = Color.Lerp(body,Steel,Stroke(frame-.94f,.025f,aa));
                    break;
            }
            return Alpha(Color.Lerp(body,Ice,bolts),Fill(frame-.99f,aa));
        }

        private void OnDestroy()
        {
            for (int i = owned.Count-1; i >= 0; i--)
                if (owned[i]) Destroy(owned[i]);
            owned.Clear();
        }
    }
}
