// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>噬星者的星舰支援。拦截、复现星序和追击只负责校准镜面，装甲仍由当帧真实光路判定。</summary>
    public sealed partial class VoyageClimax
    {
        private static readonly int[][] MirrorOrder={new[]{10,11},new[]{13,14,15},new[]{10,16,15}};
        private static readonly int[] Chase={4,2,1,3};
        private readonly int[] sequence={1,2,3,4};
        private float supportAge, pulseLife, cooldown;
        private bool missed, anticipate;
        private Vector2 aim=new Vector2(-3.5f,.85f), corrected;
        private const float NoteLength=1.05f;
        private const float ChasePeriod=1.32f;
        public bool SupportActive { get; private set; }
        public int SupportHits { get; private set; }
        internal bool ShowSupport => SupportActive && !linked && hits<3 && SupportHits<MirrorOrder[hits].Length;
        private bool MemoryPhase => ShowSupport && hits==1;
        internal bool ShowingNotes => MemoryPhase && supportAge<NoteLength*3;
        internal int Note => ShowingNotes ? sequence[Mathf.FloorToInt(supportAge/NoteLength)] : 0;
        internal float ChaseLeft => 1-Mathf.Repeat(supportAge/ChasePeriod,1);
        internal int SupportMiss => missed && pulseLife>0 && !ShowingNotes ? lastPad : 0;
        private int lastPad;

        /// <summary>旋转镜的手柄与四颗星点分处不同区域。索引由左上开始，按行编号。</summary>
        internal static Vector2 PadPosition(int pad) => new Vector2(pad%2==1 ? -4.12f : 4.12f,pad<=2 ? 1.7f : -1.7f);

        public int SupportTarget
        {
            get
            {
                if (!ShowSupport || ShowingNotes || cooldown>0) return 0;
                if (hits==0) return SupportHits==0 ? 2 : 3;
                if (hits==1) return sequence[SupportHits];
                return Chase[Mathf.FloorToInt(supportAge/ChasePeriod)%4];
            }
        }

        private string SupportStatus
        {
            get
            {
                string task=hits==0 ? "拦截星雷" : hits==1 ? "回响星序" : "弱点追击";
                string state=ShowingNotes ? $"记住顺序   ·   {Mathf.FloorToInt(supportAge/NoteLength)+1} / 3" :
                    missed && pulseLife>0 ? "未命中   ·   请再试一次" :
                    $"已校准   {SupportHits} / {MirrorOrder[hits].Length}   ·   装甲 {3-hits}/3";
                return "星舰支援  ·  "+task+"\n"+state;
            }
        }

        private string SupportAdvice => hits==0 ?
            "点击带红色准星的星雷。每拦截一颗，星舰就会校准一面镜子。锁定后等金环亮起，再点核心反击。" :
            hits==1 ? ShowingNotes ? "记住星点亮起的顺序。等三颗星都闪过后，再按顺序点击。点错会重播，已校准的镜子会保留。" :
            $"从第 {SupportHits+1} 颗开始，按刚才的顺序点星。忘了顺序？点击顶部「重播星序」。已校准的镜子会保留。" :
            "追击四处转移的金色弱点。外圈耗尽时弱点会转移。命中三次后，等核心亮起金环再反击。可用「时间减速」。";

        internal void ToggleSupport()
        {
            if (!isBoss || hits>=3 || sim.Rules.IsCleared) return;
            SupportActive=!SupportActive;
            sim.Select(null);
            supportAge=cooldown=pulseLife=0;
            aim=new Vector2(-3.5f,.85f);
            corrected=Vector2.zero;
            missed=anticipate=false;
            CountCalibrated();
            Play(LabSound.SwitchOn);
        }

        private void NextArmor()
        {
            supportAge=cooldown=0;
            SupportHits=0;
            anticipate=missed=false;
            if (hits==1)
            {
                // 使用局内独立随机源，避免改变其他模式的种子；同一层的重播和切换始终沿用原序。
                var random=new System.Random();
                for(int i=0;i<3;i++)
                {
                    int j=random.Next(i,4);
                    (sequence[i],sequence[j])=(sequence[j],sequence[i]);
                }
            }
            if (hits==3)
            {
                SupportActive=false;
                arena.Support(false,default,default,0,false,age);
            }
        }

        /// <summary>按各镜面的实际姿态重新计数，手调、支援、撤销和重做可以任意交替。</summary>
        private InteractableOptic CountCalibrated()
        {
            SupportHits=0;
            InteractableOptic next=null;
            foreach(int id in MirrorOrder[hits])
            {
                foreach(var mirror in sim.Optics)
                {
                    if (mirror.OpticId!=id) continue;
                    if (Mathf.Abs(Mathf.DeltaAngle(mirror.Pose.AngleDeg,Guide(mirror).AngleDeg))<.01f)
                        SupportHits++;
                    else if (!next) next=mirror;
                    break;
                }
            }
            return next;
        }

        /// <summary>命中星点只旋转一个可操作的元件，走原有的角度约束、防穿透和历史栈。</summary>
        internal void FireAt(int pad)
        {
            if (pad<1 || pad>4 || SupportTarget==0 || sim.Rules.IsCleared) return;
            var mirror=CountCalibrated();
            if (!mirror) return;
            lastPad=pad;
            aim=PadPosition(pad);
            missed=pad!=SupportTarget;
            pulseLife=1;
            cooldown=.43f;
            if (missed)
            {
                if (hits==1) supportAge=0;
                Play(LabSound.HazardAlert);
                return;
            }
            var pose=mirror.Pose;
            corrected=pose.Position;
            sim.Select(null);
            if (!mirror.TryRotateTo(Guide(mirror).AngleDeg)) return;
            sim.History.Record(mirror,pose);
            anticipate=!CountCalibrated();
            // 击中后弱点立即转移，下一枚有完整的响应时间。
            if (hits==2) supportAge=(Mathf.Floor(supportAge/ChasePeriod)+1)*ChasePeriod+.001f;
            Play(LabSound.Charged);
        }

        /// <summary>演练与暂停时模拟器不前进。时间减速对记忆预览和追击窗口也有效。</summary>
        private void UpdateSupport(float dt)
        {
            if (SupportActive && hits<3)
            {
                CountCalibrated();
                if (anticipate && linked && !armed)
                {
                    // 星舰完成校准，为玩家预留一次看清红光、再点击核心的准备时间。
                    elapsed=Charge-.86f;
                    exposed=false;
                }
                anticipate=false;
                if (cooldown<=0 || hits!=2) supportAge+=dt*ClockRate;
                cooldown=Mathf.Max(0,cooldown-dt);
                pulseLife=Mathf.Max(0,pulseLife-dt/.75f);
            }
            arena.Support(SupportActive,aim,corrected,pulseLife,missed,age);
        }
    }
}
