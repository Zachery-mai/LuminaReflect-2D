// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore.Sanctuary3D
{
    /// <summary>锁存后的跨空间光学耦合，只有入口实际受光才在出口续射。</summary>
    public struct RingLink3D { public bool Locked; public Vector3 Far, Output; }

    /// <summary>有界分支追迹器。工作队列携带介质，处理玻璃内部的连续全反射。</summary>
    public sealed class RayTracer3D
    {
        /// <summary>队列中的下一次传播，包含当前介质及已经历的界面数量。</summary>
        private struct Work { public Beam3D Beam; public Surface3D Medium; public int Depth; }
        private readonly Queue<Work> pending = new Queue<Work>(32);
        public readonly RayTraceResult3D Result = new RayTraceResult3D();

        /// <summary>遍历所有边界，实际最近交点决定遮挡、桥段长度及接收能量。</summary>
        public RayTraceResult3D Trace(List<Surface3D> surfaces, List<Beam3D> sources, RingLink3D link)
        {
            Result.Segments.Clear(); Result.Energy.Clear(); pending.Clear();
            foreach (var source in sources) pending.Enqueue(new Work { Beam=source });
            while (pending.Count>0 && Result.Segments.Count<128)
            {
                var w=pending.Dequeue(); var b=w.Beam;
                if (w.Depth>=24 || b.Energy<.015f) continue;
                float nearest=45f; Surface3D hit=null; Vector3 normal=Vector3.zero;
                foreach (var s in surfaces)
                    if (Intersections3D.Hit(s,b.Origin,b.Direction,out float t,out Vector3 n) && t<nearest)
                    { nearest=t; hit=s; normal=n; }
                var seg=new RaySegment3D { Start=b.Origin, End=b.Origin+nearest*b.Direction,
                    Direction=b.Direction, Energy=b.Energy, Color=b.Color, Polarization=b.Polarization,
                    Hit=hit, Normal=Optics3D.Facing(b.Direction,normal), IsSnapshotEmission=b.Snapshot };
                if (hit!=null)
                {
                    Result.Energy[hit.Id]=Result.At(hit.Id)+b.Energy;
                    seg.IncidentAngle=Vector3.Angle(-b.Direction,seg.Normal);
                    switch (hit.Kind)
                    {
                        case Response3D.Mirror: case Response3D.OctaPrism3D: case Response3D.Splitter:
                            bool split=hit.Kind==Response3D.Splitter;
                            if (split) Continue(w,seg.End,b.Direction,.55f,b.Polarization,w.Medium);
                            seg.Outgoing=Optics3D.Reflect(b.Direction,seg.Normal);
                            seg.ReflectedAngle=Vector3.Angle(seg.Outgoing,seg.Normal);
                            Continue(w,seg.End,seg.Outgoing,split?.55f:.97f,b.Polarization,w.Medium);
                            break;
                        case Response3D.RefractiveMonolith3D:
                            // 快照门也可能直接生成在玻璃内部。出口的外法线与传播方向同向。
                            bool inside=w.Medium==hit || Vector3.Dot(b.Direction,normal)>0;
                            bool transmitted=Optics3D.Refract(b.Direction,seg.Normal,inside?hit.Index:1f,
                                inside?1f:hit.Index,out seg.Outgoing);
                            seg.IsTotalInternalReflection=!transmitted;
                            if (transmitted) seg.RefractedAngle=Vector3.Angle(seg.Outgoing,-seg.Normal);
                            else seg.ReflectedAngle=Vector3.Angle(seg.Outgoing,seg.Normal);
                            Continue(w,seg.End,seg.Outgoing,1f,b.Polarization,transmitted && inside?null:hit);
                            break;
                        case Response3D.Polarizer:
                            seg.Transmission=Optics3D.Malus(b.Polarization,hit.Axis);
                            seg.Outgoing=b.Direction;
                            Continue(w,seg.End,b.Direction,seg.Transmission,hit.Axis,w.Medium);
                            break;
                        case Response3D.Ring:
                            if (link.Locked)
                            {
                                var bridge=seg; bridge.Start=seg.End; bridge.End=link.Far; bridge.Hit=null;
                                bridge.Direction=(bridge.End-bridge.Start).normalized; bridge.IsPerspectiveBridge=true;
                                Result.Segments.Add(seg); seg=bridge;
                                Continue(w,link.Far,link.Output,1,b.Polarization,null);
                            }
                            break;
                    }
                }
                Result.Segments.Add(seg);
            }
            return Result;
        }

        private void Continue(Work w, Vector3 start, Vector3 dir, float scale, float axis, Surface3D medium)
        {
            w.Beam.Direction=dir.normalized; w.Beam.Origin=start+w.Beam.Direction*.002f;
            w.Beam.Energy*=scale; w.Beam.Polarization=axis; w.Medium=medium; w.Depth++;
            pending.Enqueue(w);
        }
    }
}
