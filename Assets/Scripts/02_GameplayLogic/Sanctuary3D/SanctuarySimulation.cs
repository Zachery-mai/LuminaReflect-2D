// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System.Collections.Generic;
using Lumina.OpticsCore.Sanctuary3D;
using UnityEngine;

namespace Lumina.GameplayLogic.Sanctuary3D
{
    /// <summary>第一人称双手工具、行走、遮挡与充能。帧输入与参考解共享这些操作。</summary>
    public sealed class SanctuarySimulation
    {
        public const float WalkSpeed=4f;
        public readonly TempleLayout3D Layout;
        public readonly List<Surface3D> Tripods=new List<Surface3D>(2);
        public readonly float[] Charge;
        public Vector3 FeetPos { get; private set; }
        public Vector3 SafePoint { get; private set; }
        public Vector3 OpticalEyePos => FeetPos+Vector3.up*1.50f;
        public Vector3 Forward => Optics3D.DirectionFromYawPitch(Yaw,Pitch);
        public Quaternion ViewRotation => Quaternion.Euler(-Pitch,Yaw,0);
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float FallSpeed { get; private set; }
        public float Eyepiece { get; private set; }
        public float BarrierTransmission => Optics3D.Malus(Eyepiece,Layout.BarrierAngle);
        public bool Holding { get; private set; }
        public Surface3D HeldPrism => Holding ? hand : null;
        public bool Linked { get; private set; }
        public bool Captured { get; private set; }
        public bool HasPortal { get; private set; }
        public bool Charged { get; private set; }
        public int Actions { get; private set; }
        public Beam3D Portal { get; private set; }
        public Quaternion PortalRotation { get; private set; }
        public RayTraceResult3D Trace => tracer.Result;
        private readonly RayTracer3D tracer=new RayTracer3D();
        private readonly List<Surface3D> surfaces=new List<Surface3D>();
        private readonly List<Beam3D> beams=new List<Beam3D>();
        public readonly Surface3D PlayerBodyOccluder3D=new Surface3D { Id=-1,Kind=Response3D.Body,
            Shape=Shape3D.VerticalCapsule,Half=new Vector3(.35f,.575f,.35f) };
        private readonly Surface3D hand=Mirror(-2);
        private int tripodId=-3;
        private Beam3D stored;
        public SanctuarySimulation(TempleLayout3D layout)
        {
            Layout=layout; Charge=new float[layout.Receivers.Count];
            SafePoint=layout.Spawn; SetPose(SafePoint,layout.SpawnYaw,0); Refresh();
        }
        private static Surface3D Mirror(int id) => new Surface3D { Id=id,Kind=Response3D.Mirror,
            Shape=Shape3D.DiskQuad,Half=new Vector3(.65f,.65f,.035f) };

        public void SetPose(Vector3 feet,float yaw,float pitch)
        { FeetPos=feet; Yaw=Mathf.Repeat(yaw,360); Pitch=Mathf.Clamp(pitch,-85,85); }
        public void Look(float yaw,float pitch) => SetPose(FeetPos,Yaw+yaw,Pitch+pitch);
        public void SetEyepiece(float degrees)
        {
            float value=Mathf.Clamp(degrees,0,180);
            if (!Mathf.Approximately(value,Eyepiece)) { Eyepiece=value; Actions++; }
        }
        public void ToggleHand() { Holding=!Holding; Actions++; Refresh(); }
        public void ToggleTripod()
        {
            Actions++;
            int nearby=Tripods.FindIndex(t=>(t.Center-OpticalEyePos).sqrMagnitude<.75f*.75f);
            if (nearby>=0) Tripods.RemoveAt(nearby);
            else
            {
                if (Tripods.Count==2) Tripods.RemoveAt(0);
                var t=Mirror(tripodId--); t.Center=OpticalEyePos; t.Rotation=ViewRotation; Tripods.Add(t);
            }
            Refresh();
        }
        public bool SetStarNormal(float yaw,float pitch)
        {
            if (Layout.Star==null) return false;
            Layout.Star.Rotation=Quaternion.Euler(-pitch,yaw,0); Actions++; Refresh(); return true;
        }
        /// <summary>在眼空间做透视除法，并以解析墙体求交拒绝被挡住的环。</summary>
        public bool TryLockPerspectiveBridge(float aspect=1.777778f)
        {
            var ring=Layout.NearRing;
            if (ring==null || Linked) return false;
            var view=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(OpticalEyePos,ViewRotation,Vector3.one).inverse;
            if (!Optics3D.Aligned(view,Matrix4x4.Perspective(68,aspect,.08f,180),OpticalEyePos,Forward,
                ring.Center,Layout.FarRing,out _,out _,out _) || !Visible(ring.Center) || !Visible(Layout.FarRing)) return false;
            Linked=true; Actions++; Refresh(); return true;
        }
        private bool Visible(Vector3 point)
        {
            Vector3 ray=point-OpticalEyePos;
            foreach (var s in Layout.Surfaces)
                if (s.Kind==Response3D.Wall && Intersections3D.Hit(s,OpticalEyePos,ray,out float t,out _) && t<ray.magnitude-.002f)
                    return false;
            return true;
        }

        /// <summary>求光段到准星射线的最近点，捕获当前可见且对准的光段。</summary>
        public bool CaptureSpatialSnapshot()
        {
            Refresh();
            float best=.035f; bool found=false;
            foreach (var s in Trace.Segments)
            {
                Vector3 edge=s.End-s.Start, offset=s.Start-OpticalEyePos, sight=Forward;
                Vector3 perp=edge-sight*Vector3.Dot(edge,sight);
                float u=perp.sqrMagnitude>1e-8f ? Mathf.Clamp01(-Vector3.Dot(offset,perp)/perp.sqrMagnitude) : .5f;
                Vector3 p=s.Start+edge*u, v=p-OpticalEyePos;
                float depth=Vector3.Dot(v,sight);
                if (depth<.1f) continue;
                float error=(v-sight*depth).magnitude/depth;
                if (error>=best || !Visible(p)) continue;
                best=error; found=true;
                stored=new Beam3D(Vector3.zero,Quaternion.Inverse(ViewRotation)*s.Direction,s.Energy,s.Color);
                stored.Polarization=s.Polarization;
            }
            if (found) { Captured=true; Actions++; }
            return found;
        }
        public bool DeploySpatialSnapshot()
        {
            if (!Captured) return false;
            var b=stored; b.Origin=OpticalEyePos+Forward*.80f;
            b.Direction=(ViewRotation*stored.Direction).normalized; b.Snapshot=true;
            Portal=b; PortalRotation=ViewRotation; HasPortal=true; Actions++; Refresh(); return true;
        }

        /// <summary>组装实际场景，先追迹，再根据光束实际端点重建晶桥。</summary>
        public void Refresh()
        {
            surfaces.Clear(); surfaces.AddRange(Layout.Surfaces); surfaces.AddRange(Tripods);
            PlayerBodyOccluder3D.Center=FeetPos+Vector3.up*.625f; surfaces.Add(PlayerBodyOccluder3D);
            if (Holding) { hand.Center=OpticalEyePos; hand.Rotation=ViewRotation; surfaces.Add(hand); }
            beams.Clear(); beams.AddRange(Layout.Sources); if (HasPortal) beams.Add(Portal);
            tracer.Trace(surfaces,beams,new RingLink3D { Locked=Linked,Far=Layout.FarRing,Output=Layout.Output });
            Layout.Span?.Rebuild(Trace);
        }
        /// <summary>小步积分避免穿墙。先在候选脚位计算人体遮挡，再检查该位置是否仍有桥板。</summary>
        public void Step(float seconds,Vector2 movement)
        {
            movement=Vector2.ClampMagnitude(movement,1);
            while (seconds>0)
            {
                float dt=Mathf.Min(seconds,1f/45f); seconds-=dt;
                Vector3 f=Optics3D.DirectionFromYawPitch(Yaw,0);
                Vector3 delta=(f*movement.y+Vector3.Cross(Vector3.up,f)*movement.x)*WalkSpeed*dt;
                MoveHorizontal(new Vector3(delta.x,0,0)); MoveHorizontal(new Vector3(0,0,delta.z));
                Refresh();
                float ground=float.NegativeInfinity;
                foreach (var floor in Layout.Floors)
                {
                    float y=floor.Height(FeetPos.z);
                    if (floor.Contains(FeetPos) && y<=FeetPos.y+.32f) ground=Mathf.Max(ground,y);
                }
                bool permanent=true;
                var span=Layout.Span;
                if (span!=null && span.Start.y>ground && span.Start.y<=FeetPos.y+.32f && span.Supports(FeetPos))
                { ground=span.Start.y; permanent=false; }
                FallSpeed-=18f*dt;
                float nextY=FeetPos.y+FallSpeed*dt;
                if (nextY<=ground)
                {
                    nextY=ground; FallSpeed=0;
                    if (permanent) SafePoint=new Vector3(FeetPos.x,ground,FeetPos.z);
                }
                FeetPos=new Vector3(FeetPos.x,nextY,FeetPos.z);
                if (FeetPos.y < -4f) { FeetPos=SafePoint; FallSpeed=0; }
                Refresh();
                bool all=Charge.Length>0;
                for (int i=0;i<Charge.Length;i++)
                {
                    Charge[i]=Trace.At(Layout.Receivers[i].Id)>=.25f ? Mathf.Min(.35f,Charge[i]+dt) : 0;
                    all &= Charge[i]>=.35f;
                }
                Charged |= all;
            }
        }
        private void MoveHorizontal(Vector3 delta)
        {
            if (delta.sqrMagnitude==0) return;
            Vector3 p=FeetPos+delta;
            if (Layout.HasBarrier && BarrierTransmission>=.08f &&
                (p.z-Layout.BarrierZ)*(FeetPos.z-Layout.BarrierZ)<=0 && p.z!=FeetPos.z) return;
            foreach (var s in Layout.Surfaces)
            {
                if (s.Kind!=Response3D.Wall) continue;
                Vector3 q=Quaternion.Inverse(s.Rotation)*(p+Vector3.up*.8f-s.Center);
                if (Mathf.Abs(q.x)<s.Half.x+.25f && Mathf.Abs(q.z)<s.Half.z+.25f && Mathf.Abs(q.y)<s.Half.y+.7f) return;
            }
            FeetPos=p;
        }
    }
}
