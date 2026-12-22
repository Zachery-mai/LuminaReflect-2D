// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>回响录制、双生世界联动与星图翻折。所有分身及变换后的实体都参加当前追踪后端的真实碰撞检测。</summary>
    public sealed partial class VoyageEcho : VoyageMission, IVoyageSkill
    {
        private readonly int index;
        private readonly LaserSimulationManager sim;
        private readonly OpticalInputController input;
        private readonly EchoField field;
        private readonly EchoTrack[] tracks;
        private readonly Transform master,rail;
        private readonly Transform[] driven;
        private readonly Vector2[] origin;
        private readonly float[] originalAngles;
        private int bound;
        private bool aligned, reversed, changed, warning, autoSeal, frozen;
        private float age;
        // 列向量描述碎片当前的局部坐标基，每次操作只执行精确的符号变换或分量交换。
        private Vector2 axisX=Vector2.right,axisY=Vector2.up;
        private float morph;
        private enum Motion { LeftRight, Clockwise, UpDown }
        private Motion motion;
        private const float MorphTime=.46f;

        public VoyageEcho(int index,LaserSimulationManager sim)
        {
            this.index=index;
            this.sim=sim;
            input=sim.GetComponent<OpticalInputController>();
            master=Find(10);
            rail=Find(11);
            tracks=new EchoTrack[index==3 ? 1 : index==4 ? 2 : 0];
            for (int i=0;i<tracks.Length;i++)
            {
                tracks[i]=new EchoTrack();
                tracks[i].Begin(master.eulerAngles.z);
            }
            driven=index==3 ? new[] { Find(20) } : index==6 ? new[] { Find(20),Find(21),Find(40) }
                : new[] { Find(20),Find(21) };
            origin=new Vector2[driven.Length];
            originalAngles=new float[driven.Length];
            for (int i=0;i<driven.Length;i++)
            {
                origin[i]=driven[i].position;
                originalAngles[i]=driven[i].eulerAngles.z;
            }
            field=new EchoField(sim.GetComponent<ProceduralSpriteFactory>(),index);
            Before(0);
        }

        private Transform Find(int id)
        {
            foreach (var s in sim.Surfaces) if (s.SurfaceId==id) return s.transform;
            throw new InvalidOperationException("远征缺少元件 #"+id);
        }

        public int Copies => bound;
        public bool Reversed => reversed;
        public bool Transforming => morph>0;
        private bool Recording => bound<tracks.Length;
        private bool Playing => bound>0 && !tracks[bound-1].Complete;
        private string CurrentColor => bound==0 ? "青" : "品红";

        public string SkillLabel => index==6 ? "上下翻折" : index==5 ? (frozen ? "恢复联动" : "冻结从镜") :
            !Recording ? "封存完成" : autoSeal ? "切回手动" : "自动封存";
        public bool SkillReady => !sim.Rules.IsCleared && !Transforming && (index>=5 || Recording) && !(input && input.HasGesture);
        public string SkillHelp => index==6 ? "沿水平中线翻转金框内的星图。" :
            index==5 ? (frozen ? "恢复后，从镜会跟随主镜。" : "固定左上镜和右下镜。") :
            !Recording ? "撤回后可重新录制。" : autoSeal ? "开关一亮就自动封存。" : "开启后，命中开关就封存。";

        /// <summary>可选操作只改变控制方式，不跳过光路判定。上下翻折与原有操作共用同一套星图变换。</summary>
        public void UseSkill()
        {
            if (!SkillReady) return;
            if (index==6) StartMotion(Motion.UpDown);
            else if (index==5) frozen=!frozen;
            else autoSeal=!autoSeal;
            RefreshControls();
        }

        public override string Status
        {
            get
            {
                if (index==6) return Transforming ? (motion==Motion.Clockwise ? "星图旋转中" :
                    motion==Motion.UpDown ? "上下翻折中" : "左右翻折中") :
                    (reversed ? "背面" : "正面")+"  ·  "+(axisY.y>0 ? "北朝上" : axisY.x>0 ? "北朝右" : axisY.y<0 ? "北朝下" : "北朝左");
                if (index==5 && frozen) return "从镜已冻结  ·  主镜独立";
                if (index==5) return reversed ? "镜像联动  ·  反向旋转" : "平行联动  ·  同向旋转";
                string phase=Recording ? (autoSeal ? "瞄准"+CurrentColor+"色开关" :
                    aligned ? CurrentColor+"色开关已点亮" : "录制"+CurrentColor+"色回响") :
                    Playing ? "同步重演" : "分身守门";
                return $"回响  {bound} / {tracks.Length}  ·  {phase}";
            }
        }

        public override string Primary => index==6 ? "左右翻折" : index==5 ? (reversed ? "平行联动" : "镜像联动") :
            autoSeal ? "" : Recording ? "封存回响" : "同步重演";
        public override string Secondary => index==6 ? "顺时针转 90°" : index==5 ? "" : bound>0 ? "撤回一段" : "重新录制";
        public override string Advice
        {
            get
            {
                if (sim.Receivers.Count>0)
                {
                    bool lit=true;
                    for (int i=0;i<sim.Receivers.Count;i++) lit &= sim.Receivers[i].IsLit;
                    if (lit) return "光路已接通。保持当前布局，等待充能完成。";
                }
                if (index==6) return aligned ? "光束已照到框内双镜。让蓝光沿右侧向上，再向左折回接收器。" :
                    "翻折或旋转金框内的星图。让光从左上方进入，经过两面镜子，再从右下方射出。";
                if (index==5 && frozen) return "金环内的镜子已固定。单独调整左下镜和右侧轨道镜。切换联动方式也会解除冻结。";
                if (index==5) return reversed ? "移动并旋转右侧轨道镜，让两束光分别进入虫洞。再转动出口，对准同色接收器。" :
                    "两束光相向而行。切换联动方式，让下方两面镜子同时将光反射到上方。";
                if (!Recording) return Playing ? "分身正在重演录下的动作。转动左侧主镜，让红光向下反射。" :
                    "分身已停在最后一帧。用左侧主镜将红光引向下方，让红光穿过闸门，再向上反射。";
                if (autoSeal) return "转动左侧主镜，让"+CurrentColor+"色分身点亮同色开关。封存后无需松手，继续转动主镜。";
                if (aligned) return "开关已点亮。点「封存回响」，让分身重演你的动作，持续照亮开关。";
                return (warning ? "还未对准开关。" : "")+"转动左侧主镜，让"+CurrentColor+"色分身点亮同色开关，再点「封存回响」。";
            }
        }

        /// <summary>录制期间只提示必须操控的主镜。录制完成后再引导玩家布设下方通道。</summary>
        public InteractableOptic Hint(LevelLoader loader)
        {
            if (!Recording) return loader.Styler.ShowHint();
            var optic=master.GetComponent<InteractableOptic>();
            loader.Styler.ShowHint(optic,new OpticPose(master.position,bound==0 ? 45f : 120f));
            return optic;
        }

        public override void Act(int action)
        {
            if (sim.Rules.IsCleared || (input && input.HasGesture)) return;
            if (index==6)
            {
                if (Transforming) return;
                StartMotion(action==1 ? Motion.Clockwise : Motion.LeftRight);
            }
            else if (index==5)
            {
                frozen=false;
                reversed=!reversed;
            }
            else
            {
                if (action==1)
                {
                    // 保持在开关角度时撤回也必须有效，防止下一帧自动封回原段。
                    autoSeal=false;
                    if (bound>0) bound--;
                    tracks[bound].Begin(master.eulerAngles.z);
                    ClearRecordingHint();
                }
                else if (!SealOrReplay()) return;
            }
            RefreshControls();
        }

        private void RefreshControls()
        {
            sim.GetComponent<ProceduralAudioManager>()?.Play(LabSound.RotationTick);
            Before(0);
            sim.MarkDirty();
        }

        private void ClearRecordingHint()
        {
            sim.GetComponent<SceneVisualStyler>()?.ClearHint();
            aligned=warning=false;
        }

        /// <summary>手动与自动只封存当前帧实际命中的姿态，失光延迟和两帧间掠过的角度都不算命中。</summary>
        private bool SealOrReplay()
        {
            if (Recording)
            {
                if (!aligned || Mathf.Abs(Mathf.DeltaAngle(tracks[bound].Angle,master.eulerAngles.z))>.001f)
                {
                    warning=true;
                    return false;
                }
                bound++;
                if (Recording) tracks[bound].Begin(master.eulerAngles.z);
                else autoSeal=false;
            }
            for (int i=0;i<bound;i++) tracks[i].Rewind();
            ClearRecordingHint();
            return true;
        }

        private void Place(int i,Vector2 p,float angle)
        {
            Transform t=driven[i];
            if (Vector2.Distance(t.position,p)<.00001f && Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.z,angle))<.0001f) return;
            t.SetPositionAndRotation(new Vector3(p.x,p.y,t.position.z),Quaternion.Euler(0,0,angle));
            changed=true;
        }

        /// <summary>左右世界的两组主从镜。镜像模式下绕竖直轴映射反射法线，并反向传递轨道位移。</summary>
        private void ParallelFrame()
        {
            if (!frozen)
            {
                float sign=reversed ? -1f : 1f;
                Place(0,origin[0],sign*master.eulerAngles.z);
                float offset=rail.position.y-rail.GetComponent<InteractableOptic>().SolutionPose.Position.y;
                // 两种联动围绕滑轨中点交换上下行程，任意合法输入都留在各自世界内。
                float dy=reversed ? -offset : offset-.67f;
                Place(1,origin[1]+Vector2.up*dy,sign*rail.eulerAngles.z);
            }
            field.Twins(age,master.position,driven[0].position,rail.position,driven[1].position,reversed,frozen);
        }

        private void StartMotion(Motion next)
        {
            motion=next;
            morph=MorphTime;
        }

        /// <summary>按屏幕方向左乘正交变换。旋转交换两轴，翻折只反转与折痕垂直的分量。</summary>
        private Vector2 Change(Vector2 a) => motion==Motion.Clockwise ? P(a.y,-a.x) :
            motion==Motion.UpDown ? P(a.x,-a.y) : P(-a.x,a.y);

        /// <summary>折叠以绕相应轴半圈的正交投影预览。端点以正交基重建，连续操作无漂移。</summary>
        private void FoldFrame(float dt)
        {
            float phase=0;
            if (morph>0)
            {
                morph=Mathf.Max(0,morph-dt);
                phase=Mathf.SmoothStep(0,1,1f-morph/MorphTime);
                if (morph<=0)
                {
                    axisX=Change(axisX);
                    axisY=Change(axisY);
                    if (motion!=Motion.Clockwise) reversed=!reversed;
                    phase=0;
                }
            }
            Vector2 Project(Vector2 v)
            {
                var p=axisX*v.x+axisY*v.y;
                if (phase==0) return p;
                float a=phase*Mathf.PI;
                if (motion==Motion.LeftRight) return P(Mathf.Cos(a)*p.x,p.y);
                if (motion==Motion.UpDown) return P(p.x,Mathf.Cos(a)*p.y);
                float s=Mathf.Sin(a*.5f),c=Mathf.Cos(a*.5f);
                return P(c*p.x+s*p.y,c*p.y-s*p.x);
            }
            for (int i=0;i<driven.Length;i++)
            {
                float a=originalAngles[i]*Mathf.Deg2Rad;
                var normal=Project(P(-Mathf.Sin(a),Mathf.Cos(a)));
                Place(i,Project(origin[i]),Mathf.Atan2(-normal.x,normal.y)*Mathf.Rad2Deg);
            }
            field.Fold(age,Project(Vector2.right),Project(Vector2.up),reversed);
        }

        public override void Before(float dt)
        {
            if (sim.Rules.IsCleared) return;
            age+=dt;
            changed=false;
            if (index==5) ParallelFrame();
            else if (index==6) FoldFrame(dt);
            else
            {
                for (int i=0;i<tracks.Length;i++)
                {
                    var track=tracks[i];
                    if (i<bound) track.Play(dt);
                    else if (i==bound) track.Record(master.eulerAngles.z,dt);
                    else track.Begin(originalAngles[i]);
                    Place(i,origin[i],track.Angle);
                }
                field.Echoes(age,master.position,origin,tracks,bound,autoSeal);
            }
            if (changed)
            {
                Physics2D.SyncTransforms();
                sim.MarkDirty();
            }
        }

        protected override bool AdvanceMission(RayTraceResult result,float dt)
        {
            if (result==null) return false;
            if (index==6)
            {
                aligned=result.HitSummaries.ContainsKey(20) && result.HitSummaries.ContainsKey(21);
                return !Transforming && aligned;
            }
            if (index==5) return true;
            if (Recording)
            {
                var color=bound==0 ? LaserColor.Cyan : LaserColor.Magenta;
                aligned=result.HitSummaries.TryGetValue(60+bound,out var hit) && hit.CombinedColor.MatchesRequirement(color);
                if (aligned) warning=false;
                // 当前追踪结果还要供闸门与星砂读取，分身姿态到下一帧 Before 时再更新。
                if (autoSeal && aligned && SealOrReplay())
                    sim.GetComponent<ProceduralAudioManager>()?.Play(LabSound.Charged);
                return false;
            }
            for (int i=0;i<tracks.Length;i++)
                if (!tracks[i].Complete || !sim.IsSwitchActive(60+i)) return false;
            return true;
        }

        protected override void Release()
        {
            field.Dispose();
            // 固定镜与星图墙体不属于撤销栈，重试时必须先恢复初始变换。
            for (int i=0;i<driven.Length;i++) if (driven[i]) Place(i,origin[i],originalAngles[i]);
        }
    }
}
