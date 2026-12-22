// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Lumina.OpticsCore;
using Lumina.OpticsCore.KineticCity;

namespace Lumina.GameplayLogic.KineticCity
{
    /// <summary>同一外表面在一次追踪中收到的光谱、动量、轴力矩与吸收热通量。</summary>
    public struct OpticalLoad
    {
        public Vector2 Force;
        public float Torque, Heat, Energy;
        public LaserColor Color;
    }

    /// <summary>实验台部件以局部坐标定义，平移与旋转同步作用于所有光学边界。</summary>
    public abstract class KineticDevice
    {
        public string Name { get; }
        public Vector2 Position, Home;
        public float Angle, SolutionAngle;
        public bool Adjustable, Added;
        public readonly List<DynamicKineticSurface> Faces = new List<DynamicKineticSurface>();
        protected readonly KineticWorld World;
        protected KineticDevice(KineticWorld world, string name, Vector2 position, float angle)
        {
            World = world;
            Name = name;
            Home = Position = position;
            SolutionAngle = Angle = angle;
            world.Devices.Add(this);
        }
        public Vector2 Dir(Vector2 local)
        {
            Vector2 x = KineticOptics.Unit(Angle);
            return local.x*x + local.y*KineticOptics.Perp(x);
        }
        public Vector2 At(Vector2 local) => Position + Dir(local);
        protected DynamicKineticSurface Face(OpticalSurfaceType type)
        {
            var face = World.Register(this, type);
            Faces.Add(face);
            return face;
        }
        public OpticalLoad Load(int face = 0) => World.Loads[Faces[face].SurfaceId];
        public abstract void Geometry();
        public abstract void Reset();
        public virtual void Integrate(float dt) => Geometry();
        internal virtual void Write(BinaryWriter w) { w.Write(Position.x); w.Write(Position.y); w.Write(Angle); }
    }

    /// <summary>线段式可调光件或吸光墙。规划导轨经过参考中心，方向为世界水平。</summary>
    public sealed class OpticalPlate : KineticDevice
    {
        public float HalfLength { get; }
        public OpticalPlate(KineticWorld world, string name, Vector2 p, float angle, float half,
            OpticalSurfaceType type, bool adjustable = false) : base(world, name, p, angle)
        {
            Face(type).IsDoubleSided = type == OpticalSurfaceType.BeamSplitter;
            HalfLength = half;
            Adjustable = adjustable;
        }
        public override void Geometry() => Faces[0].Line(Position, Dir(Vector2.right), HalfLength);
        public override void Reset() => Geometry();
    }

    /// <summary>接收器可连续保持、扫射锁存或接入同一个双脉冲计数器。</summary>
    public enum ReceiverRule { ContinuousHold, SweepLatch, AlternatingPulse }

    /// <summary>颜色和能量都满足的固定步才累计持续充能时间。</summary>
    public sealed class KineticReceiver : KineticDevice
    {
        public ReceiverRule Rule;
        public LaserColor Required;
        public float Hold, MinEnergy = .25f, Charge;
        public bool Lit, Illuminated, Latch;
        public int PulseSide;
        private readonly float half;
        public KineticReceiver(KineticWorld world, string name, Vector2 p, float normalAngle, float halfLength,
            LaserColor color, ReceiverRule rule, float hold) : base(world, name, p, normalAngle)
        {
            Face(OpticalSurfaceType.Receiver);
            Required = color; Rule = rule; Hold = hold; half = halfLength;
            Latch = rule == ReceiverRule.SweepLatch;
            world.Receivers.Add(this);
        }
        public override void Geometry() => Faces[0].Line(Position, Dir(Vector2.right), half);
        public override void Reset() { Charge = 0f; Lit = Illuminated = false; Geometry(); }
        public override void Integrate(float dt)
        {
            OpticalLoad light = Load();
            Illuminated = (light.Color & Required) == Required && light.Energy >= MinEnergy;
            Charge = Illuminated ? Mathf.Min(Hold, Charge + dt) : 0f;
            Lit = (Latch && Lit) || Charge >= Hold;
        }
        internal override void Write(BinaryWriter w)
        { base.Write(w); w.Write(Charge); w.Write(Lit); w.Write(Illuminated); }
    }

    /// <summary>一次时间量子的顺序为求交与外部载荷汇总、机关积分、接收器锁存、刷新新几何。</summary>
    public sealed class KineticWorld
    {
        public const float Dt = .02f;
        public readonly List<KineticDevice> Devices = new List<KineticDevice>();
        public readonly List<KineticReceiver> Receivers = new List<KineticReceiver>();
        public readonly List<EmitterSpec> Emitters = new List<EmitterSpec>();
        public readonly List<OpticalLoad> Loads = new List<OpticalLoad>();
        private readonly List<IOpticalSurface> surfaces = new List<IOpticalSurface>();
        private readonly List<KineticDevice> owners = new List<KineticDevice>();
        private readonly AnalyticalRayTracer2D tracer;
        private readonly RayTraceSettings settings = new RayTraceSettings { MaxBounces = 28, MaxTotalSegments = 128 };
        public RayTraceResult Trace { get; private set; }
        public int Tick { get; private set; }
        public int ClearTick { get; private set; }
        public int Pulses { get; private set; }
        private int previousSide;
        public bool Sandbox { get; }
        public KineticWorld(bool sandbox = false)
        { Sandbox = sandbox; tracer = new AnalyticalRayTracer2D(surfaces); }

        internal DynamicKineticSurface Register(KineticDevice device, OpticalSurfaceType type)
        {
            var face = new DynamicKineticSurface(surfaces.Count, type);
            owners.Add(device); surfaces.Add(face); Loads.Add(default);
            return face;
        }

        public void ClearAdditions()
        {
            if (!Sandbox) return;
            // 生成器只在尾部追加整组元件，移除后仍可复用连续表面编号。
            int first = owners.FindIndex(d => d.Added);
            if (first < 0) return;
            int count = owners.Count - first;
            owners.RemoveRange(first,count); surfaces.RemoveRange(first,count); Loads.RemoveRange(first,count);
            Devices.RemoveAll(d => d.Added);
            Preview();
        }

        public void Reset()
        {
            Tick = ClearTick = Pulses = 0;
            previousSide = -1;
            foreach (var device in Devices) device.Reset();
            Preview();
        }

        public void Reference()
        {
            foreach (var d in Devices)
                if (d.Adjustable) { d.Position = d.Home; d.Angle = d.SolutionAngle; }
            Reset();
        }

        /// <summary>只更新位姿与追踪读数，规划态无积分、副作用或虚拟充能。</summary>
        public void Preview()
        {
            foreach (var d in Devices) d.Geometry();
            Trace = tracer.TraceAll(Emitters, settings);
            for (int i = 0; i < Loads.Count; i++) Loads[i] = default;
            foreach (var s in Trace.Segments)
            {
                if (!s.DidHit || s.IsInternalRefraction) continue;
                int id = s.HitSurfaceId;
                float reflect = KineticOptics.EffectiveReflection(s.HitSurfaceType, surfaces[id].Reflectivity,
                    settings.SplitterEnergyFactor);
                Vector2 force = KineticOptics.Pressure(s.Direction, s.HitNormal, s.Energy, reflect);
                var load = Loads[id];
                load.Energy += s.Energy; load.Color |= s.Color; load.Force += force;
                load.Torque += KineticOptics.Torque(s.EndPoint, owners[id].Position, force);
                load.Heat += KineticOptics.Heat(s.Color, s.Energy, ((DynamicKineticSurface)surfaces[id]).Absorptivity);
                Loads[id] = load;
            }
        }

        /// <summary>所有机关读取同一帧光载荷，水池先接收本步的实际消融差额。</summary>
        public void Step()
        {
            Tick++;
            foreach (var d in Devices) if (d is MeltingIce ice) ice.Integrate(Dt);
            foreach (var d in Devices) if (!(d is MeltingIce)) d.Integrate(Dt);
            bool complete = Receivers.Count > 0;
            int side = -1, bright = 0;
            foreach (var r in Receivers)
            {
                if (r.Rule != ReceiverRule.AlternatingPulse) complete &= r.Lit;
                else if (r.Lit) { side = r.PulseSide; bright++; }
            }
            if (bright == 1 && previousSide != side && side == Pulses % 2)
            { Pulses++; previousSide = side; }
            foreach (var r in Receivers)
                if (r.Rule == ReceiverRule.AlternatingPulse) complete &= Pulses >= 5;
            if (!Sandbox && complete && ClearTick == 0) ClearTick = Tick;
            Preview();
        }

        /// <summary>逐字段小端序快照含全部机械自由度、充能状态、边界与外载荷，排除追踪耗时。</summary>
        public byte[] Snapshot()
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Tick); w.Write(ClearTick); w.Write(Pulses); w.Write(previousSide);
                foreach (var d in Devices)
                {
                    d.Write(w);
                    foreach (var face in d.Faces)
                    {
                        var vertices = face.GetWorldConvexPolygon();
                        w.Write(vertices.Length);
                        foreach (var p in vertices) { w.Write(p.x); w.Write(p.y); }
                        var l = Loads[face.SurfaceId];
                        w.Write(l.Force.x); w.Write(l.Force.y); w.Write(l.Torque); w.Write(l.Heat);
                        w.Write(l.Energy); w.Write((int)l.Color); w.Write(face.CurvatureRadius);
                    }
                }
                return stream.ToArray();
            }
        }
    }
}