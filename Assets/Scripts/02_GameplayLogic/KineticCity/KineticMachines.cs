// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System.IO;
using UnityEngine;
using Lumina.OpticsCore;
using Lumina.OpticsCore.KineticCity;

namespace Lumina.GameplayLogic.KineticCity
{
    /// <summary>沿轨道投影光压的帆车，可装副镜、窗口挡片或带双稳态凸轮的偏转翼。</summary>
    public sealed class SailCart : KineticDevice
    {
        public Vector2 Rail = new Vector2(.94f,.342f), SailNormal = Vector2.left;
        public Vector2 PayloadOffset = new Vector2(0,-1.1f), PayloadNormal = new Vector2(1,-1);
        public float Travel = .9f, Counterweight = 1.5f, Mobility = 9f, Damping = 1.8f;
        public float Distance, Velocity, PayloadHalf = .22f;
        public bool CamClosed { get; private set; }
        public bool Piston { get; }
        public Vector2 Body => At(Rail.normalized * Distance);
        public SailCart(KineticWorld w, Vector2 p, float angle = 0f, bool piston = false,
            bool window = false) : base(w, piston ? "往复活塞" : "太阳帆车", p, angle)
        {
            Piston = piston;
            Face(piston ? OpticalSurfaceType.PlaneMirror : OpticalSurfaceType.Absorber);
            Face(window ? OpticalSurfaceType.Absorber : OpticalSurfaceType.PlaneMirror);
            if (piston)
            {
                Rail = Vector2.up; SailNormal = new Vector2(-1,-1);
                Counterweight = 4.8f; Mobility = 17f; Damping = 2.4f; Travel = .92f;
            }
        }
        public override void Reset() { Distance = Velocity = 0; CamClosed = false; Geometry(); }
        public override void Geometry()
        {
            Faces[0].Line(Body, Dir(SailNormal), Piston ? 1.45f : .68f);
            if (Piston)
            {
                Vector2 wing = Body + Dir(new Vector2(-1.45f, CamClosed ? -.5f : -2.15f));
                Faces[1].Line(wing, Dir(new Vector2(-1,1)), .80f);
            }
            else Faces[1].Line(Body + Dir(PayloadOffset), Dir(PayloadNormal), PayloadHalf);
        }
        /// <summary>半隐式欧拉积分，滚轮触及上下凸轮时翻转挡翼，失光后配重拉回小车。</summary>
        public override void Integrate(float dt)
        {
            Vector2 force = Load().Force;
            if (Piston) force += Load(1).Force;
            float drive = Vector2.Dot(force, Dir(Rail.normalized));
            Velocity += (Mobility * drive - Counterweight - Damping * Velocity) * dt;
            Distance = Mathf.Clamp(Distance + Velocity*dt, 0, Travel);
            if ((Distance == 0 && Velocity < 0) || (Distance == Travel && Velocity > 0)) Velocity = 0;
            if (Distance >= .58f) CamClosed = true;
            else if (Distance <= .12f) CamClosed = false;
        }
        internal override void Write(BinaryWriter w)
        { base.Write(w); w.Write(Distance); w.Write(Velocity); w.Write(CamClosed); }
    }

    /// <summary>六片径向叶片分别求矩，共轴灯塔镜与齿轮卷扬机由同一转角驱动。</summary>
    public sealed class GearMill : KineticDevice
    {
        public Vector2 GateOffset;
        public float Phase, Omega, Torque, GateOpenRatio;
        public bool Ratchet = true;
        public GearMill(KineticWorld w, Vector2 center, Vector2 gate) : base(w,"风车石闸",center,0)
        {
            GateOffset = gate-center;
            for (int i=0;i<6;i++) Face(OpticalSurfaceType.Absorber);
            Face(OpticalSurfaceType.Absorber);
            Face(OpticalSurfaceType.PlaneMirror);
        }
        public override void Reset() { Phase = Omega = Torque = GateOpenRatio = 0; Geometry(); }
        public override void Geometry()
        {
            for (int i=0;i<6;i++)
            {
                Vector2 r = KineticOptics.Unit(Angle + Phase*Mathf.Rad2Deg + i*60f);
                Faces[i].Line(Position + r*.48f, KineticOptics.Perp(r), .43f);
            }
            Faces[6].Line(At(GateOffset + Vector2.up*GateOpenRatio*.94f),Dir(Vector2.left),.36f);
            Faces[7].Line(Position,KineticOptics.Unit(Angle+Phase*Mathf.Rad2Deg+135),.11f);
        }
        /// <summary>角速度积分六叶合矩，棘轮保持卷扬量，可选重力回落。</summary>
        public override void Integrate(float dt)
        {
            Torque = 0f;
            for (int i=0;i<6;i++) Torque += Load(i).Torque;
            Omega += (Torque*18f - 2f*Omega)*dt;
            Phase += Omega*dt;
            float lift = Ratchet ? Mathf.Abs(Omega) : -Omega-.35f;
            GateOpenRatio = Mathf.Clamp01(GateOpenRatio + lift*.65f*dt);
        }
        internal override void Write(BinaryWriter w)
        { base.Write(w); w.Write(Phase); w.Write(Omega); w.Write(Torque); w.Write(GateOpenRatio); }
    }

    /// <summary>折射与受热消融共享同一严格凸冰面，消失质量按比容流入指定水池。</summary>
    public sealed class MeltingIce : KineticDevice
    {
        public const float WaterPerMass = 1.6f;
        private const float LatentHeat = .4f;
        public float InitialMass = 1f, CurrentMass, MeltRate = .55f, TiltSign = 1f;
        public WaterTank Drain;
        public double CollectedRunoff { get; private set; }
        public MeltingIce(KineticWorld w, Vector2 p, float angle = 0f) : base(w,"变角冰晶",p,angle)
        { Face(OpticalSurfaceType.RefractiveBlock).RefractiveIndex = 1.31f; }
        public override void Geometry() => Faces[0].Polygon(KineticOptics.Ice(Position,Dir(Vector2.right),
            CurrentMass/InitialMass,TiltSign));
        public override void Reset() { CurrentMass = InitialMass; CollectedRunoff = 0; Geometry(); }
        /// <summary>用实际质量差计算入池水量，最后一步只转移剩余质量。</summary>
        public override void Integrate(float dt)
        {
            float next = Mathf.Max(0f,CurrentMass - Load().Heat*MeltRate*dt / LatentHeat);
            CollectedRunoff += ((double)CurrentMass-next)*WaterPerMass;
            if (Drain != null && CollectedRunoff>0)
            {
                Drain.Receive(CollectedRunoff);
                CollectedRunoff = 0;
            }
            CurrentMass = next;
        }
        internal override void Write(BinaryWriter w) { base.Write(w); w.Write(CurrentMass); w.Write(CollectedRunoff); }
    }

    /// <summary>等截面双水腔通过底管连通，以总水量和左腔水量为独立状态，右腔取守恒余量。</summary>
    public sealed class WaterTank : KineticDevice
    {
        public double TotalVolume { get; private set; }
        public double LeftVolume { get; private set; }
        public double RightVolume => TotalVolume-LeftVolume;
        public float Separation = 2f, MountHeight, FloatHeight, FloatVelocity;
        public Vector2 FloatNormal = new Vector2(-1,1);
        public float FloatHalf = .48f;
        public WaterTank(KineticWorld w, Vector2 p) : base(w,"连通器浮镜",p,0)
        {
            Face(OpticalSurfaceType.PlaneMirror); Face(OpticalSurfaceType.PlaneMirror);
            Face(OpticalSurfaceType.PlaneMirror);
        }
        public void Receive(double volume) { TotalVolume += volume; LeftVolume += volume; }
        public override void Reset() { TotalVolume = LeftVolume = 0; FloatHeight = FloatVelocity = 0; Geometry(); }
        public override void Geometry()
        {
            Vector2 rightBottom = Position + Vector2.right * Separation;
            KineticOptics.WaterSurface(Faces[0],Position,(float)LeftVolume,1f,.68f);
            KineticOptics.WaterSurface(Faces[1],rightBottom,(float)RightVolume,1f,.65f);
            KineticOptics.FloatingMirror(Faces[2],rightBottom,FloatHeight,MountHeight,Dir(FloatNormal),FloatHalf);
        }
        /// <summary>流量与水头差成正比，浮镜使用临界阻尼弹簧跟踪右腔液位。</summary>
        public override void Integrate(float dt)
        {
            LeftVolume += (RightVolume-LeftVolume)*Mathf.Min(.5f,3.8f*dt);
            float target = (float)RightVolume;
            FloatVelocity += (100f*(target-FloatHeight) - 20f*FloatVelocity)*dt;
            FloatHeight += FloatVelocity*dt;
        }
        internal override void Write(BinaryWriter w)
        { base.Write(w); w.Write(TotalVolume); w.Write(LeftVolume); w.Write(FloatHeight); w.Write(FloatVelocity); }
    }

    /// <summary>吸收热通量与环境散热竞争，温度唯一决定镜面类型与凹面焦距。</summary>
    public sealed class ThermalMirror : KineticDevice
    {
        public float Temperature, HeatCapacityFactor = 1450f;
        public ThermalMirror(KineticWorld w, Vector2 p, float normalAngle) : base(w,"热弯聚光镜",p,normalAngle)
        { Face(OpticalSurfaceType.PlaneMirror); }
        public override void Reset() { Temperature = 20f; Geometry(); }
        public override void Geometry()
        {
            Faces[0].SurfaceType = Temperature <= 32f ? OpticalSurfaceType.PlaneMirror : OpticalSurfaceType.CurvedMirror;
            Faces[0].CurvatureRadius = KineticOptics.ThermalRadius(Temperature);
            Faces[0].Line(Position,Dir(Vector2.right),.72f);
        }
        /// <summary>热通量加热镜背复合层，以牛顿冷却律散热；无光时温度回归环境值。</summary>
        public override void Integrate(float dt)
        {
            Temperature += (Load().Heat*HeatCapacityFactor - .78f*(Temperature-20f))*dt;
        }
        internal override void Write(BinaryWriter w) { base.Write(w); w.Write(Temperature); }
    }

    /// <summary>焦斑连续超过阈值烧断吊索，重棱镜沿导向架自由落下，由底座止动。</summary>
    public sealed class FusePrism : KineticDevice
    {
        public const float Threshold = 1.15f;
        public Vector2 RestOffset = new Vector2(1.15f,-.42f);
        public float Drop = 2f, Burn, Fall, FallSpeed;
        public bool Broken;
        public Vector2 LandedPosition => At(RestOffset + Vector2.down*Drop);
        public Vector2 PrismPosition => At(RestOffset + Vector2.down*Fall);
        public FusePrism(KineticWorld w, Vector2 cord) : base(w,"熔断落棱",cord,0)
        {
            Face(OpticalSurfaceType.Absorber);
            Face(OpticalSurfaceType.RefractiveBlock).RefractiveIndex = 1.52f;
        }
        public override void Reset() { Burn = Fall = FallSpeed = 0; Broken = false; Geometry(); }
        public override void Geometry()
        {
            if (Broken) Faces[0].Hide();
            else Faces[0].Line(Position,Dir(Vector2.up),.075f);
            Vector2 p = PrismPosition;
            Faces[1].Polygon(new[] {p+Dir(new Vector2(-.3f,-.34f)),p+Dir(new Vector2(.08f,.42f)),
                p+Dir(new Vector2(-.3f,.42f))});
        }
        /// <summary>连续高能命中积累烧蚀时间，断光清零；触底时直接钳制位移和速度。</summary>
        public override void Integrate(float dt)
        {
            if (!Broken)
            {
                Burn = Load().Energy >= Threshold ? Burn+dt : 0f;
                Broken = Burn >= .26f;
            }
            if (!Broken || Fall >= Drop) return;
            FallSpeed += 8.5f*dt;
            Fall = Mathf.Min(Drop,Fall + FallSpeed*dt);
            if (Fall >= Drop) FallSpeed = 0f;
        }
        internal override void Write(BinaryWriter w)
        { base.Write(w); w.Write(Burn); w.Write(Broken); w.Write(Fall); w.Write(FallSpeed); }
    }
}