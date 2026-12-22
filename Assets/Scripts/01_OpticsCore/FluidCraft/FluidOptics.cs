// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.FluidCraft
{
    /// <summary>传播历史，用于区分真实的导光、漏光、聚焦和分色路径。</summary>
    [Flags]
    public enum LightPath { Air=0, Fiber=1, TIR=2, CriticalLeak=4, Retained=8, Water=16, Silver=32, Mirage=64, Spectrum=128 }

    /// <summary>笔刷扫过的镀银带，只在实际光学界面的交点生效。</summary>
    public sealed class SilverCoating
    {
        public const float Reflectivity=.97f;
        public readonly Vector2[] Path;
        public readonly float Radius;
        public SilverCoating(Vector2[] path,float radius) { Path=path; Radius=radius; }
        private readonly HashSet<int> fibers=new HashSet<int>();
        private readonly Dictionary<WaterDroplet,Vector2> drops=new Dictionary<WaterDroplet,Vector2>();

        /// <summary>落笔时记录被捕获的介质；水滴移动后在随体坐标内判定原来的镀膜弧。</summary>
        public bool Bind(FluidOptics world)
        {
            foreach (var f in world.Fibers)
                for (int i=0;i<f.Center.Count;i++)
                    if (Covers(f.LeftWall[i]) || Covers(f.RightWall[i])) { fibers.Add(f.Id); break; }
            foreach (var loop in world.Water.Contours()) foreach (var p in loop)
            {
                if (!Covers(p)) continue;
                var d=world.Water.Owner(p);
                drops[d]=d.Center;
            }
            return fibers.Count+drops.Count>0;
        }

        public bool Coated(Vector2 p,QuartzFiber fiber,WaterField water)
        {
            if (fiber!=null) return fibers.Contains(fiber.Id) && Covers(p);
            var drop=water.Owner(p);
            return drop!=null && drops.TryGetValue(drop,out var origin) && Covers(p-drop.Center+origin);
        }

        public bool Covers(Vector2 p)
        {
            for (int i=0;i<Path.Length;i++)
                if ((CraftGeometry.Closest(p,Path[Mathf.Max(0,i-1)],Path[i])-p).sqrMagnitude<=Radius*Radius) return true;
            return false;
        }
    }

    /// <summary>有限宽的平行光源；每条采样光线携带总功率的相同份额。</summary>
    public sealed class CraftSource
    {
        public Vector2 Position;
        public readonly Vector2 Direction;
        public readonly LaserColor Color;
        public readonly int Samples;
        public readonly float Aperture;
        public CraftSource(Vector2 p,Vector2 d,LaserColor color,int samples=1,float aperture=0)
        { Position=p; Direction=d.normalized; Color=color; Samples=samples; Aperture=aperture; }
    }

    /// <summary>吸收式圆形探测器，按入射光谱与光功率累计；开关控制光闸。</summary>
    public sealed class CraftReceiver
    {
        public readonly Vector2 Center;
        public readonly float Radius, Threshold;
        public readonly LaserColor Color;
        public readonly bool Switch;
        public float Power;
        public bool Lit => Power>=Threshold;
        public CraftReceiver(Vector2 center,float radius,LaserColor color,float threshold,bool isSwitch=false)
        { Center=center; Radius=radius; Color=color; Threshold=threshold; Switch=isSwitch; }
    }

    /// <summary>圆形危险核、静态挡板或由开关控制的门。</summary>
    public sealed class CraftBarrier
    {
        public readonly Vector2 Center;
        public readonly float Radius;
        public readonly bool Gate;
        public CraftBarrier(Vector2 center,float radius,bool gate=false) { Center=center; Radius=radius; Gate=gate; }
    }

    /// <summary>一段真实光路及末端碰撞诊断，角度由入射方向和壁面法线计算。</summary>
    public struct CraftBeam
    {
        public Vector2 A,B,Normal;
        public LaserColor Color;
        public LightPath Path;
        public float Energy,Angle;
        public int FiberId;
        public bool IsTIR, IsCriticalLeak;
    }

    /// <summary>共享的画板几何与光路求解器。介质标识随分支复制，跨管不会换轨。</summary>
    public sealed class FluidOptics
    {
        public readonly List<QuartzFiber> Fibers=new List<QuartzFiber>();
        public readonly WaterField Water=new WaterField();
        public readonly List<MirageFog> Fog=new List<MirageFog>();
        public readonly List<SilverCoating> Silver=new List<SilverCoating>();
        public readonly List<CraftSource> Sources=new List<CraftSource>();
        public readonly List<CraftReceiver> Receivers=new List<CraftReceiver>();
        public readonly List<CraftBarrier> Barriers=new List<CraftBarrier>();
        public readonly List<CraftBeam> Beams=new List<CraftBeam>();
        public bool GateOpen { get; private set; }
        public bool AllLit => Receivers.Count>0 && Receivers.TrueForAll(t=>t.Lit);
        private const float Offset=.0008f;
        private struct Ray
        {
            internal Vector2 P,D;
            internal LaserColor Color;
            internal float Energy, Travel;
            internal QuartzFiber Fiber;
            internal bool Wet;
            internal LightPath Path;
            internal int Events;
        }
        private enum Surface { Free, Fiber, Water, Receiver, Barrier }
        private readonly Queue<Ray> rays=new Queue<Ray>();

        public bool IsSilver(Vector2 p, QuartzFiber fiber=null) => Silver.Exists(s=>s.Coated(p,fiber,Water));

        /// <summary>第一遍求开关，打开闸门后重新追踪整束光，光照状态不依赖队列顺序。</summary>
        public void Trace()
        {
            GateOpen=false; TracePass();
            if (Receivers.Exists(r=>r.Switch && r.Lit))
            { GateOpen=true; TracePass(); }
        }

        private void TracePass()
        {
            Beams.Clear(); rays.Clear();
            foreach (var t in Receivers) t.Power=0;
            foreach (var s in Sources)
            {
                for (int i=0;i<s.Samples;i++)
                {
                    float u=s.Samples==1 ? 0 : (float)i/(s.Samples-1)-.5f;
                    Vector2 p=s.Position+CraftGeometry.Left(s.Direction)*(s.Aperture*u);
                    rays.Enqueue(new Ray { P=p,D=s.Direction,Color=s.Color,Energy=1f/s.Samples,Wet=Water.Field(p)>=1 });
                }
            }
            while (rays.Count>0 && Beams.Count<8192) Propagate(rays.Dequeue());
        }

        /// <summary>按最近碰撞推进单支光线；雾中每个 RK4 子步都对障碍、接收器和介质作截断。</summary>
        private void Propagate(Ray r)
        {
            while (r.Energy>=.004f && r.Travel<36 && r.Events<48 && Beams.Count<8192)
            {
                float remaining=36-r.Travel, span=remaining;
                Vector2 d=r.D, endD=d;
                bool curved=false;
                if (r.Fiber==null && !r.Wet && Fog.Count>0)
                {
                    foreach (var f in Fog)
                    {
                        if ((r.P-f.Center).sqrMagnitude<=(f.Radius+.001f)*(f.Radius+.001f)) curved=true;
                        else span=Mathf.Min(span,CraftGeometry.Circle(r.P,d,f.Center,f.Radius)+.0004f);
                    }
                    if (curved)
                    {
                        MirageFog.Step(Fog,r.P,d,Mathf.Min(.075f,span),out var end,out endD);
                        Vector2 chord=end-r.P;
                        span=chord.magnitude;
                        if (span<.00001f) break;
                        d=chord/span; r.Path|=LightPath.Mirage;
                    }
                }
                Surface kind=Surface.Free;
                QuartzFiber struck=null; CraftReceiver receiver=null;
                Vector2 n=default; bool cap=false;
                foreach (var b in Barriers)
                {
                    if (b.Gate && GateOpen) continue;
                    float t=CraftGeometry.Circle(r.P,d,b.Center,b.Radius);
                    if (t<span) { span=t; kind=Surface.Barrier; }
                }
                foreach (var t in Receivers)
                {
                    float a=CraftGeometry.Circle(r.P,d,t.Center,t.Radius);
                    if (a<span) { span=a; receiver=t; kind=Surface.Receiver; }
                }
                foreach (var f in Fibers)
                {
                    if (r.Wet || (r.Fiber!=null && r.Fiber!=f)) continue;
                    if (!f.Intersect(r.P,d,span,out float a,out var fn,out bool fc)) continue;
                    span=a; n=fn; cap=fc; struck=f; kind=Surface.Fiber;
                }
                if (r.Fiber==null && Water.Intersect(r.P,d,span,out float wt,out var wn))
                { span=wt; n=wn; kind=Surface.Water; }
                Vector2 p=r.P+span*d;
                var beam=new CraftBeam { A=r.P,B=p,Color=r.Color,Path=r.Path,Energy=r.Energy,FiberId=r.Fiber?.Id ?? -1 };
                r.Travel+=span;
                if (kind==Surface.Free)
                {
                    Beams.Add(beam);
                    if (!curved && span>=remaining-.0001f) break;
                    if (span<.00001f) break;
                    r.P=p; r.D=endD; continue;
                }
                if (kind==Surface.Receiver || kind==Surface.Barrier)
                {
                    if (kind==Surface.Receiver && (receiver.Color==LaserColor.None || receiver.Color==r.Color))
                        receiver.Power+=r.Energy;
                    Beams.Add(beam); break;
                }
                if (curved) MirageFog.Step(Fog,r.P,r.D,span,out _,out d);
                if (Vector2.Dot(d,n)>0) n=-n;
                beam.Normal=n;
                beam.Angle=Mathf.Acos(Mathf.Clamp01(-Vector2.Dot(d,n)))*Mathf.Rad2Deg;
                r.Events++;
                if (IsSilver(p,kind==Surface.Fiber ? struck : null))
                {
                    r.D=OpticalMath.Reflect(d,n); r.Energy*=SilverCoating.Reflectivity; r.Path|=LightPath.Silver;
                }
                else if (kind==Surface.Fiber)
                {
                    bool inside=r.Fiber!=null;
                    bool transmits=OpticalMath.TryRefract(d,n,inside?QuartzFiber.Index:1,
                        inside?1:QuartzFiber.Index,out var transmitted,out _);
                    if (!transmits || (inside && beam.Angle>=QuartzFiber.CriticalAngle))
                    {
                        r.D=OpticalMath.Reflect(d,n); r.Path|=LightPath.TIR;
                        beam.IsTIR=true;
                    }
                    else if (inside && !cap)
                    {
                        // 接近临界角时内反射增强。吸收 2%，其余功率严格分配给两条独立光线。
                        float reflect=Mathf.Lerp(.38f,.65f,Mathf.Pow(beam.Angle/QuartzFiber.CriticalAngle,4));
                        Ray leak=r;
                        leak.Fiber=null; leak.D=transmitted; leak.P=p+Offset*transmitted;
                        leak.Path|=LightPath.CriticalLeak; leak.Energy*=.98f-reflect; rays.Enqueue(leak);
                        r.D=OpticalMath.Reflect(d,n); r.Path|=LightPath.Retained; r.Energy*=reflect;
                        beam.IsCriticalLeak=true;
                    }
                    else { r.D=transmitted; r.Fiber=inside?null:struck; r.Path|=LightPath.Fiber; }
                }
                else
                {
                    bool multi=(((int)r.Color & ((int)r.Color-1))!=0);
                    if (!r.Wet && multi && (Water.Disperse || Water.IsFused(p)))
                    {
                        var primaries=OpticalMath.SplitPrimaries(r.Color);
                        foreach (var color in primaries)
                        {
                            Ray child=r; child.Color=color; child.Energy/=primaries.Length;
                            child.Path|=LightPath.Spectrum;
                            CrossWater(ref child,d,n); child.P=p+Offset*child.D; rays.Enqueue(child);
                        }
                        Beams.Add(beam); break;
                    }
                    CrossWater(ref r,d,n);
                }
                Beams.Add(beam); r.P=p+Offset*r.D;
            }
        }

        /// <summary>以水核的当前光谱折射率求斯涅尔出入射；发生全反射时保持介质标志。</summary>
        private void CrossWater(ref Ray r,Vector2 d,Vector2 n)
        {
            float index=WaterDroplet.Index(r.Color,Water.DispersionScale);
            if (OpticalMath.TryRefract(d,n,r.Wet?index:1,r.Wet?1:index,out r.D,out _))
            { r.Wet=!r.Wet; r.Path|=LightPath.Water; }
            else { r.D=OpticalMath.Reflect(d,n); r.Path|=LightPath.TIR; }
        }
    }
}
