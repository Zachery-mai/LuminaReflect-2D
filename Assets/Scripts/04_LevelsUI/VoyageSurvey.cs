// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>前两段航行用光束探索遗迹并描绘星座。记录实际线段经过的星点，未穿越的星点不能被扫描或提示激活。</summary>
    public sealed class VoyageSurvey : VoyageMission
    {
        private readonly bool night;
        private readonly LaserSimulationManager sim;
        private readonly SurveyField field;
        private readonly ProceduralAudioManager sound;
        private readonly Vector2[] stars;
        private static readonly int[] Angles={30,155,15,170,5};
        private float timer, wave, hold, reject;
        private bool preview, onStar;
        public int Found { get; private set; }
        public bool OnStar => onStar;
        private int Required => night ? 1 : 4;

        public VoyageSurvey(int index,LaserSimulationManager sim)
        {
            night=index==1;
            this.sim=sim;
            sound=sim.GetComponent<ProceduralAudioManager>();
            stars=night ? new[]{new Vector2(-3.8f,-2.55f)} : LineStars();
            field=new SurveyField(sim.GetComponent<ProceduralSpriteFactory>(),stars,night);
        }
        private bool TargetLit => Found==Required && sim.Receivers.Count>0 && sim.Receivers[0].IsLit;
        private bool UpperLit => night && Found>0 && sim.LastResult!=null &&
            sim.LastResult.Segments.Count>1 && sim.LastResult.Segments[1].HitSurfaceId==11;
        public override string Status => night ? Found==0 ? (onStar ? "信标充能中" : "遗迹信标    0 / 1") :
            (TargetLit ? "信标已点亮  ·  接收器充能中" : UpperLit ? "瞄准右侧接收器" : "信标已点亮  ·  瞄准上方镜面") :
            TargetLit ? "星点  5 / 5  ·  终星充能中" :
            $"星点  {Found} / 5  ·  " + (Found==4 ? "点亮终星" : onStar ? "可刻下星点" : reject>0 ? "尚未对准" : "对准金环");
        public override string Primary => night ? "扫描遗迹" : Found<4 ? "刻下星点" : "";
        public override string Secondary => night ? "" : preview ? "关闭预览" : "预览星座";
        public override string Advice => TargetLit ? "保持光路，等待接收器充满能量。" : night ? Found==0 ?
            (onStar ? "保持光路，等信标亮起。" : "点「扫描遗迹」驱散星雾，再点下方的信标。也可以手动转镜瞄准。") :
            UpperLit ? "点右侧接收器，让上方的镜子把青光反射过去。" :
            "点两面镜子之间的空白处，让青光竖直向上，照到上方的镜子。" :
            Found==4 ? "最后一笔！点右侧第五颗星，保持光路即可点亮仙后座。" :
            onStar ? $"已瞄准第 {Found+1} 颗星。点「刻下星点」确认这一笔。" :
            $"点第 {Found+1} 颗星的金环，或转镜瞄准。环变绿后点「刻下星点」。";

        /// <summary>点击只转动一面镜子。是否照到信标、星点或接收器，统一由下一帧的实际光路判断。</summary>
        public bool AimAt(Vector2 point)
        {
            if (!sim || sim.Mission!=this || sim.Rules.IsCleared || sim.Emitters.Count==0) return false;
            var source=sim.Emitters[0].ToEmitterSpec();
            var origin=source.Origin;
            var direction=source.Direction;
            InteractableOptic mirror=null, upper=null;
            foreach(var optic in sim.Optics)
            {
                if (optic.OpticId==10) mirror=optic;
                if (optic.OpticId==11) upper=optic;
            }
            if (!mirror) return false;
            if (Found<stars.Length && (point-stars[Found]).sqrMagnitude<=.48f*.48f)
                point=stars[Found];
            if (night && Found>0 && upper && point.y>mirror.Pose.Position.y)
            {
                // 两镜之间的点击沿信标所在的竖直光路吸附。点下方仍可转动下镜寻找星砂。
                if (point.y<=upper.Pose.Position.y && Mathf.Abs(point.x-stars[0].x)<.55f)
                    point=new Vector2(stars[0].x,upper.Pose.Position.y);
                else if (UpperLit)
                {
                    var incoming=sim.LastResult.Segments[1];
                    origin=incoming.StartPoint;
                    direction=incoming.Direction;
                    mirror=upper;
                }
            }
            var before=mirror.Pose;
            if (!TryAimAngle(mirror,origin,direction,point,out float angle) || !mirror.TryRotateTo(angle))
                return false;
            onStar=false;
            reject=0;
            sim.History.Record(mirror,before);
            return true;
        }

        /// <summary>由反射公式反求迎光法线 N ∥ R − D。反射点位于有厚度的镀膜面，
        /// 每轮将入射线与该平面相交，再从新交点更新出射方向。掠射或落在镜边外时放弃本次瞄准。</summary>
        internal static bool TryAimAngle(InteractableOptic mirror,Vector2 origin,Vector2 direction,
            Vector2 point,out float angle)
        {
            angle=0;
            if (!(mirror.Shape is BoxCollider2D box)) return false;
            var center=mirror.Pose.Position;
            var half=box.size*.5f;
            var hit=center;
            Vector2 normal=default;
            for(int i=0;i<8;i++)
            {
                var outgoing=(point-hit).normalized;
                if (outgoing==Vector2.zero) return false;
                normal=(outgoing-direction).normalized;
                float projection=Vector2.Dot(direction,normal);
                if (projection>=-1e-5f) return false;
                float travel=(Vector2.Dot(center-origin,normal)+half.y)/projection;
                if (travel<=0) return false;
                hit=origin+direction*travel;
            }
            if ((hit-center).sqrMagnitude>half.sqrMagnitude) return false;
            angle=Mathf.Atan2(-normal.x,normal.y)*Mathf.Rad2Deg;
            return true;
        }
        public override void Act(int action)
        {
            if (night)
            {
                if (action==0) { wave=3.8f; sound?.Play(LabSound.SwitchOn); }
                return;
            }
            if (action==1) { preview=!preview; return; }
            if (Found>=Required) return;
            if (!onStar) { reject=1.1f; return; }
            Pin();
        }
        private void Pin()
        {
            Found++;
            onStar=false;
            sound?.Play(LabSound.Charged);
            sim.GetComponent<SceneVisualStyler>()?.ClearHint();
        }
        public override void Before(float dt)
        {
            timer+=dt;
            wave=Mathf.Max(0,wave-dt);
            reject=Mathf.Max(0,reject-dt);
        }
        /// <summary>将星点正交投影在线段上，边界钳制避免把光线延长线当作探索轨迹。</summary>
        private static bool Touch(Vector2 p,RayTraceResult trace)
        {
            foreach (var line in trace.Segments)
            {
                var a=line.StartPoint;
                var v=line.EndPoint-a;
                var t=Mathf.Clamp01(Vector2.Dot(p-a,v)/Mathf.Max(1e-7f,v.sqrMagnitude));
                if ((a+v*t-p).sqrMagnitude<=.42f*.42f) return true;
            }
            return false;
        }
        protected override bool AdvanceMission(RayTraceResult trace,float dt)
        {
            onStar=Found<Required && Touch(stars[Found],trace);
            if (night)
            {
                hold=onStar?hold+dt:0f;
                if (hold>=.22f) Pin();
            }
            field.Refresh(trace,timer,wave,Found,preview,onStar);
            return Found==Required;
        }
        protected override void Release() => field.Dispose();

        public OpticPose Guide(InteractableOptic o)
        {
            if (o.OpticId!=10) return night && Found==0 ? o.Pose : o.SolutionPose;
            return new OpticPose(o.Pose.Position,night ? (Found==0 ? 135:45) : Angles[Found]);
        }

        /// <summary>水平入射时，镀膜前表面相对镜心沿 x 偏移 −h/sin(a)，反射方向角为 2a。
        /// 由四次落笔加一次终点命中反推仙后座的五个锚点。</summary>
        internal static Vector2[] LineStars()
        {
            var p=new Vector2[5];
            float[] xs={-3.58f,-3.06f,-.52f,2.21f,6.2f};
            for(int i=0;i<p.Length;i++)
            {
                float a=Angles[i]*Mathf.Deg2Rad;
                float x=-4.86f-.05f/Mathf.Sin(a);
                p[i]=new Vector2(xs[i],(xs[i]-x)*Mathf.Tan(2*a));
            }
            return p;
        }
        public static LevelData Read(int index)
        {
            bool night=index==1;
            var a=new Vector2(-3.8f+.07f*Mathf.Sqrt(2),0);
            var b=new Vector2(-3.8f-.07f/Mathf.Sqrt(2),2.46f+.07f/Mathf.Sqrt(2));
            OpticData Mirror(int id,Vector2 pos,float initial,float angle,float thickness) => new OpticData {
                id=id,type="PlaneMirror",color="White",interactive=true,size=new Vector2(1.45f,thickness),
                constraints=new MovementData{canRotate=true},initialPos=pos,solutionPos=pos,
                initialAngleDeg=initial,solutionAngleDeg=angle
            };
            return new LevelData {
                id=500+index,title=night?"微光初现":"星座遗迹",chapter=night?"暗域探索":"星座重构",
                parMoves=night?3:5,
                tutorial=night?"扫描遗迹，点下方信标。等它亮起后，点两镜之间的空白处，再点右侧接收器。":
                    "点金环瞄准，等它变绿后点「刻下星点」。刻下前四颗星后，点第五颗星，点亮仙后座。",
                emitters=new[]{new EmitterData{id=1,position=new Vector2(-6.65f,0),direction=Vector2.right,color="Cyan"}},
                optics=night?new[]{Mirror(10,a,20,45,.14f),Mirror(11,b,-95,-135,.14f)}:
                    new[]{Mirror(10,new Vector2(-4.86f,0),45,5,.1f)},
                obstacles=night?new[]{
                    new ObstacleData{id=41,position=new Vector2(-.75f,-.17f),size=new Vector2(.31f,3.68f)},
                    new ObstacleData{id=42,position=new Vector2(3,-1.95f),size=new Vector2(2.7f,.28f)}
                }:System.Array.Empty<ObstacleData>(),
                receivers=new[]{new ReceiverData{id=80,requiredColor="Cyan",exactColor=true,size=Vector2.one*.85f,
                    position=night?new Vector2(5.56f,2.46f):LineStars()[4]}}
            };
        }
    }
}
