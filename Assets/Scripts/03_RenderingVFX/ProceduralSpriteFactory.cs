// Module 3: 光束渲染与场景美术 (翟子璇)
using System.Collections.Generic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    public enum LabSprite
    {
        Grid, Glow, Star, Mirror, Splitter, Filter, Glass, Emitter, Switch, Gate, Receiver, HandleRing, RailNode, Wall, Hazard,
        Portal, GravityWell, CurvedMirror, Amplifier
    }

    /// <summary>按需栅格化解析距离场，缓存本关的纹理、精灵和共享材质，在离场时统一释放。</summary>
    [DisallowMultipleComponent]
    public sealed class ProceduralSpriteFactory : MonoBehaviour
    {
        private readonly Dictionary<(LabSprite,LaserColor),Sprite> sprites = new Dictionary<(LabSprite,LaserColor),Sprite>();
        private readonly Dictionary<(LabSprite,LaserColor),Material> inks = new Dictionary<(LabSprite,LaserColor),Material>();
        private readonly List<Object> owned = new List<Object>();
        private Material beam, additive, solid, backdrop;
        public const string BeamShaderName = "Lumina/LaserBeam2D";
        public const string BackdropShaderName = "Lumina/AstralBackdrop2D";
        public Material BeamMaterial => beam ? beam : (beam = MaterialFor(BeamShaderName));
        public Material SolidMaterial => solid ? solid : (solid = MaterialFor("Sprites/Default"));
        public Material BackdropMaterial
        {
            get
            {
                if (backdrop) return backdrop;
                var shader = Shader.Find(BackdropShaderName);
                backdrop = shader ? MaterialFor(BackdropShaderName) : SolidMaterial;
                return backdrop;
            }
        }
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
            bool bar = kind == LabSprite.Mirror || kind == LabSprite.Splitter || kind == LabSprite.Filter ||
                       kind == LabSprite.Gate || kind == LabSprite.Portal || kind == LabSprite.CurvedMirror;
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

        private static readonly Color Ink = new Color(.035f,.050f,.11f);
        private static readonly Color Steel = new Color(.19f,.26f,.40f);
        private static readonly Color Gold = new Color(.91f,.75f,.47f);
        private static readonly Color Ice = new Color(.48f,.95f,1f);
        private static readonly Color Amber = new Color(1f,.70f,.28f);
        private static float Fill(float signedDistance,float aa) => Mathf.Clamp01(.5f - signedDistance/aa);
        private static float Stroke(float d,float width,float aa) => Fill(Mathf.Abs(d)-width,aa);
        private static float RepeatLine(float t) => Mathf.Abs(Mathf.Repeat(t+.5f,1)-.5f);
        private static Color Alpha(Color color,float a) { color.a = a; return color; }
        private static Color Paint(LabSprite kind,float x,float y,float aa,Color tint)
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), r = Mathf.Sqrt(x*x+y*y);
            if (kind == LabSprite.Grid)
            {
                // 星穹天文台全屏背景由 AstralBackdrop2D Shader 实时绘制；此处保留纯白像素作为无缝 Quad 载体。
                return Color.white;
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
                return Alpha(Gold,mask);
            }
            if (kind == LabSprite.GravityWell)
            {
                // 中心深黑事件视界 + 香槟金爱因斯坦吸积环 + 渐变紫色引力透镜晕圈
                float horizon = Fill(r - .22f, aa);
                float accretion = Stroke(r - .27f, .048f, aa * 1.4f);
                float outerWave = Stroke(r - .62f, .016f, aa) * .35f + Stroke(r - .92f, .018f, aa) * .45f;
                float halo = Mathf.Exp(-4.2f * Mathf.Max(0f, r - .24f)) * Mathf.Clamp01((1f - r) * 3.5f);
                Color violet = new Color(.56f, .38f, 1f);
                Color c = Color.Lerp(violet * .55f, Gold, Mathf.Clamp01(accretion * 1.2f + outerWave));
                c = Color.Lerp(c, Color.white, Stroke(r - .255f, .018f, aa));
                c = Color.Lerp(c, new Color(.01f, .01f, .03f), horizon);
                float alpha = Mathf.Clamp01(Mathf.Max(horizon, Mathf.Max(accretion, Mathf.Max(outerWave, halo * .42f))));
                return Alpha(c, alpha);
            }
            if (kind == LabSprite.Amplifier)
            {
                float dia = (ax + ay) * .76f;
                var c = Color.Lerp(Ink, Color.Lerp(Ice, Gold, .5f), Fill(dia - .88f, aa) * .65f);
                c = Color.Lerp(c, Gold, Stroke(dia - .82f, .045f, aa));
                c = Color.Lerp(c, Color.white, Mathf.Max(Stroke(ax, .04f, aa) * Fill(ay - .48f, aa), Stroke(ay, .04f, aa) * Fill(ax - .48f, aa)));
                c = Color.Lerp(c, Ice, Fill(r - .22f, aa));
                return Alpha(c, Fill(dia - .95f, aa) * (.42f + .58f * Mathf.Max(Stroke(dia - .82f, .05f, aa), Fill(r - .45f, aa))));
            }
            if (kind == LabSprite.Hazard)
            {
                float oct = Mathf.Max((ax+ay)*.72f,Mathf.Max(ax,ay));
                Color crimson = new Color(1f,.22f,.32f);
                var c = Color.Lerp(new Color(.14f,.02f,.06f),new Color(.42f,.07f,.13f),Fill(oct-.94f,aa));
                float warnStripe = Stroke(RepeatLine((x+y)*3.2f),.14f,aa*3f);
                c = Color.Lerp(c,Gold,warnStripe*.45f*Fill(oct-.82f,aa)*(1f-Fill(r-.44f,aa)));
                c = Color.Lerp(c,crimson,Stroke(oct-.86f,.045f,aa));
                float crossX = Stroke(Mathf.Abs(ax-ay),.065f,aa)*Fill(r-.50f,aa);
                c = Color.Lerp(c,Color.Lerp(crimson,Color.white,.42f),Mathf.Max(crossX,Stroke(r-.52f,.032f,aa)));
                c = Color.Lerp(c,Color.white,Fill(r-.14f,aa));
                return Alpha(c,Fill(oct-.96f,aa));
            }
            if (kind == LabSprite.Receiver || kind == LabSprite.Switch)
            {
                float shape = kind == LabSprite.Switch ? Mathf.Max((ax+ay)*.74f,Mathf.Max(ax,ay)) : r;
                var c = Color.Lerp(Ink,Gold,Fill(shape-.93f,aa)*.72f);
                c = Color.Lerp(c,Ink,Fill(shape-.82f,aa));
                c = Color.Lerp(c,Color.Lerp(tint,Color.white,.28f),Stroke(shape-.70f,.038f,aa));
                c = Color.Lerp(c,tint,Stroke(r-.40f,.030f,aa));
                c = Color.Lerp(c,Color.Lerp(tint,Color.white,.65f),Fill(r-.17f,aa));
                float ticks = Stroke(Mathf.Min(ax,ay),.024f,aa)*Stroke(r-.84f,.085f,aa);
                return Alpha(Color.Lerp(c,Gold,ticks),Fill(shape-.96f,aa));
            }
            float frame = Mathf.Max(ax,ay);
            float stripe = Stroke(RepeatLine(x*5+y*1.2f),.12f,aa*4);
            float bolts = Fill(Mathf.Sqrt((ax-.89f)*(ax-.89f)*6+(ay-.67f)*(ay-.67f))-.075f,aa);
            var body = Color.Lerp(Ink,Steel,(y+1)*.38f);
            switch (kind)
            {
                case LabSprite.CurvedMirror:
                    float arch = y - (.32f - .46f * x * x);
                    float archFace = Stroke(arch, .18f, aa * 1.6f);
                    body = Color.Lerp(Ink, Gold, Fill(y + .1f, aa) * .35f);
                    body = Color.Lerp(body, Ice, archFace * .88f);
                    body = Color.Lerp(body, Color.white, Stroke(arch - .12f, .05f, aa * 1.4f));
                    body = Color.Lerp(body, Gold, Stroke(y + .82f, .06f, aa) * .9f);
                    return Alpha(body, Fill(frame - .99f, aa));
                case LabSprite.Portal:
                    Color pViolet = new Color(.66f, .44f, 1f);
                    float swirl = Stroke(RepeatLine(x * 4f - y * .8f), .18f, aa * 4f);
                    body = Color.Lerp(new Color(.12f, .06f, .28f), pViolet, .52f + .40f * swirl);
                    body = Color.Lerp(body, Gold, Stroke(ay - .78f, .10f, aa) + Stroke(ax - .92f, .06f, aa));
                    body = Color.Lerp(body, Color.white, Stroke(y - .72f, .06f, aa));
                    return Alpha(body, Fill(frame - .99f, aa) * .92f);
                case LabSprite.Mirror:
                    body = Color.Lerp(body,Gold,stripe*.24f*Fill(y+.10f,aa));
                    body = Color.Lerp(body,new Color(.18f,.58f,.78f),Fill(.38f-y,aa));
                    body = Color.Lerp(body,Ice,Fill(.68f-y,aa));
                    body = Color.Lerp(body,Color.white,Stroke(y-.90f,.040f,aa));
                    body = Color.Lerp(body,Gold,Stroke(y+.88f,.045f,aa)*.78f);
                    break;
                case LabSprite.Splitter:
                case LabSprite.Filter:
                case LabSprite.Glass:
                    Color glass = kind == LabSprite.Filter ? tint : Color.Lerp(Ice,Gold,.18f);
                    float lattice = Stroke(RepeatLine(x*5-y*1.2f),.035f,aa*4);
                    float detail = kind == LabSprite.Filter ? Mathf.Max(lattice,stripe*.65f) :
                        kind == LabSprite.Glass ? Stroke(x+.58f*y+.14f,.028f,aa) : stripe;
                    body = Color.Lerp(Ink,glass,.48f + .44f*detail);
                    float rim = Mathf.Max(Stroke(ax-.965f,.022f,aa),Stroke(ay-.91f,.055f,aa));
                    body = Color.Lerp(body,Color.Lerp(glass,Gold,.35f),rim);
                    return Alpha(body,Fill(frame-.995f,aa)*(.34f+.63f*Mathf.Max(rim,detail*.64f)));
                case LabSprite.Emitter:
                    float bevel = Mathf.Max(ay-.64f,ax+.57f*ay-1.12f);
                    body = Color.Lerp(body,Gold,Stroke(bevel+.07f,.058f,aa)*.85f);
                    body = Color.Lerp(body,tint,Fill(.45f-x,aa)*Stroke(ay,.34f,aa));
                    body = Color.Lerp(body,Gold,Stroke(x-.82f,.045f,aa)*Fill(ay-.45f,aa));
                    body = Color.Lerp(body,Steel,stripe*.35f*Fill(x+.1f,aa));
                    return Alpha(body,Fill(Mathf.Max(bevel,ax-.96f),aa));
                case LabSprite.Gate:
                    body = Color.Lerp(body,Gold,stripe*Fill(ay-.64f,aa)*.85f);
                    body = Color.Lerp(body,Amber,Stroke(frame-.92f,.032f,aa)*.8f);
                    break;
                case LabSprite.Wall:
                    body = Color.Lerp(body,Gold,Stroke(frame-.94f,.028f,aa)*.62f);
                    break;
            }
            return Alpha(Color.Lerp(body,Gold,bolts*.9f),Fill(frame-.99f,aa));
        }

        private void OnDestroy()
        {
            for (int i = owned.Count-1; i >= 0; i--)
                if (owned[i]) Destroy(owned[i]);
            owned.Clear();
        }
    }
}
