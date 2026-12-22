// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore.FluidCraft;
using UnityEngine;

namespace Lumina.GameplayLogic.FluidCraft
{
    /// <summary>五种墨水工具。</summary>
    public enum CraftTool { Quartz, Water, Fog, Silver, Eraser }

    /// <summary>一笔的原始轨迹与可退墨成本；重做复用完全相同的几何。</summary>
    public sealed class InkStroke
    {
        public readonly CraftTool Tool;
        public readonly Vector2[] Points;
        public readonly float Radius,Cost;
        internal readonly int Id;
        internal SilverCoating Coating;
        internal int OriginalDrops;
        internal readonly List<WaterDroplet> Drops=new List<WaterDroplet>();
        internal InkStroke(int id,CraftTool tool,Vector2[] points,float radius,float cost)
        { Id=id; Tool=tool; Points=points; Radius=radius; Cost=cost; }
    }

    /// <summary>画笔事务、墨量账本、固定步长重力及目标持续照射计时。</summary>
    public sealed class FluidWorkbench
    {
        public const float Tick=1f/60f;
        public readonly FluidOptics World=new FluidOptics();
        private readonly List<InkStroke> strokes=new List<InkStroke>();
        private readonly List<WaterDroplet> seeds=new List<WaterDroplet>();
        private readonly List<Vector2> releasePoints=new List<Vector2>();
        private Stack<Edit> undo=new Stack<Edit>(),redo=new Stack<Edit>();
        public IReadOnlyList<InkStroke> Strokes=>strokes;
        public readonly float Budget;
        public bool Gravity;
        public bool Sandbox => float.IsPositiveInfinity(Budget);
        public float RemainingInkRatio => Sandbox ? 1f : Mathf.Clamp01((Budget-Spent)/Budget);
        public float Spent { get; private set; }
        public int StrokeCount => undo.Count;
        public bool Cleared { get; private set; }
        public int Stars { get; private set; }
        public bool UsedHint { get; private set; }
        public int Revision { get; private set; }
        private int nextId, litTicks;
        private double remainder;
        private bool dirty=true;
        private struct Edit
        {
            internal InkStroke Stroke;
            internal int Index;
            internal bool Added;
            internal WaterDroplet RemovedDrop;
            internal Artwork Before,After;
        }

        /// <summary>保留笔触和水核的身份，供早先的橡皮擦命令和镀银绑定继续使用；可变状态按值保存。</summary>
        private sealed class Artwork
        {
            private readonly InkStroke[] strokes;
            private readonly List<(InkStroke stroke, WaterDroplet drop, Vector2 center, Vector2 velocity)> water =
                new List<(InkStroke,WaterDroplet,Vector2,Vector2)>();
            private readonly List<(CraftSource source, Vector2 position)> lights;
            private readonly bool gravity;
            private readonly int nextId;
            private readonly double remainder;

            internal Artwork(FluidWorkbench board)
            {
                strokes=board.strokes.ToArray();
                foreach (var stroke in strokes)
                    foreach (var drop in stroke.Drops) water.Add((stroke,drop,drop.Center,drop.Velocity));
                lights=board.World.Sources.ConvertAll(source=>(source,source.Position));
                gravity=board.Gravity;
                nextId=board.nextId;
                remainder=board.remainder;
            }

            internal void Restore(FluidWorkbench board)
            {
                board.strokes.Clear();
                board.strokes.AddRange(strokes);
                foreach (var stroke in strokes) stroke.Drops.Clear();
                foreach (var item in water)
                {
                    item.drop.Center=item.center;
                    item.drop.Velocity=item.velocity;
                    item.stroke.Drops.Add(item.drop);
                }
                board.World.Sources.Clear();
                foreach (var light in lights)
                {
                    light.source.Position=light.position;
                    board.World.Sources.Add(light.source);
                }
                board.Gravity=gravity;
                board.nextId=nextId;
                board.remainder=remainder;
                board.RebuildMedia();
            }
        }
        public FluidWorkbench(float budget) { Budget=budget; }

        /// <summary>只给仍在挑战的计分画板记录提示，不更改已经结算的成绩。</summary>
        public void MarkHintUsed()
        {
            if(!Sandbox && !Cleared) UsedHint=true;
        }

        public void SeedWater(Vector2 p,float radius)
        {
            var d=new WaterDroplet(p,radius);
            seeds.Add(d); releasePoints.Add(p); World.Water.Drops.Add(d); Invalidate();
        }

        /// <summary>保留玩家画好的托槽，让关卡原有的水珠从原释放点再落下一次。</summary>
        public void ReleaseWater()
        {
            World.Water.Drops.RemoveAll(d=>seeds.Contains(d));
            for (int i=0;i<seeds.Count;i++) { seeds[i].Center=releasePoints[i]; seeds[i].Velocity=Vector2.zero; }
            World.Water.Drops.InsertRange(0,seeds);
            litTicks=0; Invalidate();
        }

        public static float DefaultRadius(CraftTool tool)
        {
            switch (tool)
            {
                case CraftTool.Quartz:return .26f;
                case CraftTool.Water:return .65f;
                case CraftTool.Fog:return 2f;
                default:return .32f;
            }
        }

        /// <summary>按笔迹弧长和半径计价；单击水滴与雾团按单个印记计价。</summary>
        public bool Draw(CraftTool tool,IReadOnlyList<Vector2> path,float radius)
        {
            if (path==null || path.Count==0 || !(radius>=.1f && radius<=3.5f)) return false;
            if (tool==CraftTool.Eraser) return Erase(path,radius);
            var points=new List<Vector2> { path[0] };
            float length=0;
            for (int i=1;i<path.Count;i++)
            {
                float step=Vector2.Distance(points[points.Count-1],path[i]);
                if (step<.035f) continue;
                points.Add(path[i]); length+=step;
            }
            if (tool==CraftTool.Quartz && length<.12f) return false;

            float cost=(.4f+length)*(.55f+radius);
            if (cost>Budget-Spent+.00001f) return false;
            var s=new InkStroke(++nextId,tool,points.ToArray(),radius,cost);
            if (tool==CraftTool.Silver)
            {
                s.Coating=new SilverCoating(s.Points,radius);
                if (!s.Coating.Bind(World)) return false;
            }
            if (tool==CraftTool.Water)
                foreach (var p in Stamps(s)) s.Drops.Add(new WaterDroplet(p,radius));
            s.OriginalDrops=s.Drops.Count;
            Commit(new Edit { Stroke=s,Index=strokes.Count,Added=true });
            return true;
        }

        // 连续移动鼠标的密度不应改变雾核或水珠的个数。
        private static IEnumerable<Vector2> Stamps(InkStroke s)
        {
            yield return s.Points[0];
            float spacing=s.Radius*1.45f, until=spacing;
            for (int i=1;i<s.Points.Length;i++)
            {
                Vector2 a=s.Points[i-1],v=s.Points[i]-a;
                float length=v.magnitude;
                for (;until<=length;until+=spacing) yield return a+v*(until/length);
                until-=length;
            }
        }

        private bool Erase(IReadOnlyList<Vector2> path,float radius)
        {
            for (int i=strokes.Count-1;i>=0;i--)
            {
                var s=strokes[i];
                for (int k=0;k<path.Count;k++)
                {
                    Vector2 a=path[Mathf.Max(k-1,0)],b=path[k];
                    bool Near(Vector2 p) => (CraftGeometry.Closest(p,a,b)-p).magnitude<=radius+s.Radius;
                    bool hit=false;
                    if (s.Tool==CraftTool.Water)
                    {
                        int drop=s.Drops.FindIndex(d=>Near(d.Center));
                        hit=drop>=0;
                        if (hit && s.Drops.Count>1)
                        {
                            Commit(new Edit { Stroke=s,Index=drop,RemovedDrop=s.Drops[drop] }); return true;
                        }
                    }
                    else
                    {
                        for (int j=0;j<s.Points.Length && !hit;j++)
                        {
                            Vector2 c=s.Points[Mathf.Max(0,j-1)],d=s.Points[j];
                            hit=Near(c) || Near(d) || (CraftGeometry.Closest(a,c,d)-a).magnitude<=radius+s.Radius
                                || (CraftGeometry.Closest(b,c,d)-b).magnitude<=radius+s.Radius
                                || (OpticsCore.OpticalMath.IntersectRaySegment(a,b-a,c,d,out float t,out _) && t<=(b-a).magnitude);
                        }
                    }
                    if (!hit) continue;
                    Commit(new Edit { Stroke=s,Index=i,Added=false }); return true;
                }
            }
            return false;
        }

        private void Commit(Edit edit) { Apply(edit,true); undo.Push(edit); redo.Clear(); }
        public void Undo() { if (undo.Count>0) { var e=undo.Pop(); Apply(e,false); redo.Push(e); } }
        public void Redo() { if (redo.Count>0) { var e=redo.Pop(); Apply(e,true); undo.Push(e); } }

        /// <summary>在沙盒内整幅换画。展演落笔使用临时历史，成功后只提交一条记录，失败则归还原作。</summary>
        public void ReplaceSandboxArt(Action<FluidWorkbench> paint)
        {
            if (!Sandbox) throw new InvalidOperationException("只有自由沙盒支持整幅换画");
            if (paint==null) throw new ArgumentNullException(nameof(paint));
            var before=new Artwork(this);
            var playerUndo=undo;
            var playerRedo=redo;
            undo=new Stack<Edit>();
            redo=new Stack<Edit>();
            Artwork after;
            try
            {
                strokes.Clear();
                World.Sources.Clear();
                Gravity=false;
                nextId=0;
                remainder=0;
                RebuildMedia();
                paint(this);
                after=new Artwork(this);
            }
            catch
            {
                before.Restore(this);
                throw;
            }
            finally
            {
                undo=playerUndo;
                redo=playerRedo;
            }
            undo.Push(new Edit { Before=before, After=after });
            redo.Clear();
        }

        private void Apply(Edit e,bool forward)
        {
            if (e.Before!=null)
            {
                (forward ? e.After : e.Before).Restore(this);
                return;
            }
            if (e.RemovedDrop!=null)
            {
                if (forward) e.Stroke.Drops.RemoveAt(e.Index); else e.Stroke.Drops.Insert(e.Index,e.RemovedDrop);
            }
            else if (e.Added==forward) strokes.Insert(e.Index,e.Stroke); else strokes.RemoveAt(e.Index);
            RebuildMedia();
        }

        private void RebuildMedia()
        {
            World.Fibers.Clear(); World.Water.Drops.Clear(); World.Water.Drops.AddRange(seeds.FindAll(d=>d.Center.y>=-8));
            World.Fog.Clear(); World.Silver.Clear(); Spent=0;
            foreach (var s in strokes)
            {
                Spent+=s.Tool==CraftTool.Water ? s.Cost*s.Drops.Count/s.OriginalDrops : s.Cost;
                switch(s.Tool)
                {
                    case CraftTool.Quartz:World.Fibers.Add(new QuartzFiber(s.Id,s.Points,s.Radius)); break;
                    case CraftTool.Water:World.Water.Drops.AddRange(s.Drops.FindAll(d=>d.Center.y>=-8)); break;
                    case CraftTool.Fog:
                        foreach (var p in Stamps(s)) World.Fog.Add(new MirageFog(p,s.Radius,.65f));
                        break;
                    case CraftTool.Silver:World.Silver.Add(s.Coating); break;
                }
            }
            Invalidate();
        }

        public void Invalidate() { dirty=true; Revision++; }
        public void Refresh() { if (dirty) { World.Trace(); dirty=false; } }

        /// <summary>同一固定时钟驱动玩家和参考解；静止几何沿用上次真实追踪结果。</summary>
        public void Step(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            remainder+=Math.Max(0,seconds);
            while (remainder+1e-7>=Tick)
            {
                remainder-=Tick;
                if (Gravity && Fall()) Invalidate();
                Refresh();
                if (Sandbox || Cleared) continue;
                litTicks=World.AllLit ? litTicks+1 : 0;
                if (litTicks<12) continue;
                Cleared=true;
                Stars=RemainingInkRatio>=.45f ? 3 : RemainingInkRatio>=.2f ? 2 : 1;
                if(UsedHint) Stars=Math.Min(Stars,2);
            }
            Refresh();
        }

        /// <summary>检查珠心下方是否有接触的管壁或静态挡板。</summary>
        private bool Supported(WaterDroplet d)
        {
            foreach (var f in World.Fibers)
                for (int i=1;i<f.Center.Count;i++)
                {
                    var p=CraftGeometry.Closest(d.Center,f.Center[i-1],f.Center[i]);
                    if (p.y<d.Center.y && (p-d.Center).magnitude<=d.Radius+f.Radius+.008f) return true;
                }
            return World.Barriers.Exists(b=>(!b.Gate || !World.GateOpen) && b.Center.y<d.Center.y &&
                (b.Center-d.Center).magnitude<=b.Radius+d.Radius+.008f);
        }

        /// <summary>半隐式欧拉积分加非穿透位置约束：去掉向内速度，保留受摩擦的切向滑动。</summary>
        private bool Fall()
        {
            var drops=World.Water.Drops;
            bool moved=false;
            foreach (var d in drops)
            {
                // 接触的水珠在固体托槽上由表面张力定型；撤掉托槽会立即解除约束。
                if (Supported(d) && drops.Exists(other=>other!=d &&
                    (other.Center-d.Center).sqrMagnitude<=Mathf.Pow(other.Radius+d.Radius+.006f,2) && Supported(other)))
                { d.Velocity=Vector2.zero; continue; }
                Vector2 old=d.Center;
                d.Velocity+=Vector2.down*(9.81f*Tick);
                d.Velocity=Vector2.ClampMagnitude(d.Velocity,6);
                d.Center+=d.Velocity*Tick;
                void Contact(Vector2 point,float separation)
                {
                    Vector2 v=d.Center-point;
                    float dist=v.magnitude;
                    if (dist>=separation) return;
                    Vector2 n=dist>.0001f ? v/dist : Vector2.up;
                    d.Center=point+n*separation;
                    float vn=Vector2.Dot(d.Velocity,n);
                    if (vn<0) d.Velocity=(d.Velocity-vn*n)*.92f;
                }
                foreach (var f in World.Fibers)
                    for (int i=1;i<f.Center.Count;i++)
                        Contact(CraftGeometry.Closest(d.Center,f.Center[i-1],f.Center[i]),f.Radius+d.Radius);
                foreach (var b in World.Barriers)
                    if (!b.Gate || !World.GateOpen) Contact(b.Center,b.Radius+d.Radius);
                moved|=(d.Center-old).sqrMagnitude>1e-14f;
            }
            for (int i=0;i<drops.Count;i++) for (int j=i+1;j<drops.Count;j++)
            {
                var a=drops[i]; var b=drops[j];
                Vector2 v=b.Center-a.Center;
                float dist=v.magnitude, overlap=a.Radius+b.Radius-dist;
                if (overlap<=.00001f) continue;
                Vector2 n=dist>.00001f?v/dist:Vector2.right;
                a.Center-=n*(overlap*.5f); b.Center+=n*(overlap*.5f);
                float closing=Vector2.Dot(b.Velocity-a.Velocity,n);
                if (closing<0) { a.Velocity+=n*(closing*.5f); b.Velocity-=n*(closing*.5f); }
                moved=true;
            }
            return drops.RemoveAll(d=>d.Center.y < -8)>0 || moved;
        }
    }
}
