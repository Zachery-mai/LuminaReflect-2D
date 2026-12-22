// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>远征终段。航线完全取自当帧激光追踪，噬星者按每次真实反射的入射方向判定弱点。</summary>
    public sealed partial class VoyageClimax : VoyageMission, IVoyageSkill
    {
        private readonly LaserSimulationManager sim;
        private readonly ProceduralAudioManager audio;
        private readonly VoyageArena arena;
        private readonly bool isBoss;
        private readonly Vector2 dock;
        private readonly Vector2[] path = new Vector2[32];
        private readonly float[] lengths = new float[32];
        private readonly Ray2D[] jumpTrail = new Ray2D[17];
        private int points, gates, hits;
        private float age, distance, storm, flash, elapsed, noticeTime;
        private bool linked, airborne, waiting, shield, usedShield, retry, slow, exposed, committed;
        private bool timedShield, skillSpent, jumpQueued, armed, autoFlash;
        private float jumpLife;
        private Vector2 sparkOrigin;
        private float sparks;
        private string notice;
        private const float FlightSeconds=11f;
        private const float WarningSeconds=2.6f;
        private const float StormSeconds=4.3f;
        private const float ShieldWindow=1f;
        private const float CounterWindow=.9f;
        private const float JumpRange=.2f;
        public int Hits => hits;
        public int Gates => gates;
        public bool Exposed => exposed;
        public bool Linked => linked;
        public bool InStorm => storm>0;
        public bool Returning => retry;
        public bool Arrived => distance>=1;
        public bool HasStardust { get; private set; }
        public bool PrecisionWindow => PrecisionLeft>0;
        private float Charge => 4f-hits*.65f;
        private float Window => 3.6f-hits*.55f;
        private float ClockRate => slow ? .38f : 1f;
        private bool CanJumpGate => gates<2 && distance+JumpRange>=NextGate;
        public bool SkillReady => MemoryPhase ? !ShowingNotes && !sim.Rules.IsCleared : !skillSpent && !jumpQueued && linked && !sim.Rules.IsCleared &&
            (isBoss ? hits<3 && !exposed && !committed : airborne && !Arrived);
        public string SkillLabel => MemoryPhase ? "重播星序" : isBoss ? armed ? "已预备" : skillSpent ? "预备已用" : "预备反击" :
            skillSpent ? "跃迁已用" : "光轨跃迁";
        public string SkillHelp => MemoryPhase ? "再次显示三颗星的顺序，保留已校准的镜面，不消耗反击次数。" :
            isBoss ? armed ? "保持锁定，金环亮起时自动反击。" : skillSpent ? "预备次数已用尽，后续需手动反击。" :
            "敌方蓄力时部署，保持锁定可自动反击一次。" : skillSpent ? "跃迁次数已用尽。" :
            "航行或悬停时可跃迁全程的 20%，越过红环。";

        /// <summary>将游戏计时换算为当前速度下的实际剩余秒数，最后不足 0.1 秒仍显示 0.1 秒。</summary>
        private static float SecondsLeft(float seconds) => Mathf.Ceil(Mathf.Max(0,seconds)*10f)/10f;

        private float NextGate => gates==0 ? .32f : .68f;
        private float TimeToGate => (NextGate-distance)*FlightSeconds;

        /// <summary>用光轨剩余弧长计算开盾时机。悬停、提前开盾或预计到达前风暴已结束时均不提示。
        /// 反击沿用敌方蓄力时钟，减速等比例延长精确操作的时间。</summary>
        private float PrecisionLeft
        {
            get
            {
                if (isBoss) return linked && exposed ? Mathf.Max(0,Charge+CounterWindow-elapsed) : 0;
                if (!airborne || waiting || gates>=2 || shield || usedShield) return 0;
                float eta=TimeToGate;
                return eta<=ShieldWindow && storm>eta ? eta : 0;
            }
        }

        public VoyageClimax(int index,LaserSimulationManager sim)
        {
            isBoss=index==8;
            this.sim=sim;
            audio=sim.GetComponent<ProceduralAudioManager>();
            dock=isBoss?new Vector2(1.58f,0):sim.Emitters[0].ToEmitterSpec().Origin;
            arena=new VoyageArena(sim.GetComponent<ProceduralSpriteFactory>(), isBoss);
        }

        public override string Status
        {
            get
            {
                if (isBoss)
                {
                    if (hits==3) return autoFlash ? "自动反击  ·  三层装甲已击破" :
                        sparks>0 ? "完美反击  ·  三层装甲已击破" : "三层装甲已击破";
                    if (ShowSupport) return SupportStatus;
                    string title=$"装甲 {3-hits}/3  ·  "+(linked?"已锁定":"未锁定");
                    if (armed) return title+$"\n自动反击倒计时  {SecondsLeft((Charge-elapsed)/ClockRate):F1} 秒";
                    if (PrecisionWindow) return title+$"\n完美反击剩余  {SecondsLeft(PrecisionLeft/ClockRate):F1} 秒";
                    if (noticeTime>0) return title+"\n"+notice;
                    float left=SecondsLeft(((exposed ? Charge+Window : Charge)-elapsed)/ClockRate);
                    return title+"\n"+ (exposed ? $"反击剩余  {left:F1} 秒" : $"敌方蓄力  {left:F1} 秒");
                }
                if (Arrived) return "星舰已驶入港口";
                if (!linked) return retry ? "光轨中断 · 星舰返航" : "等待青光接通终点";
                if (retry) return gates==0 ? "遭遇风暴 · 已返回起点" : "遭遇风暴 · 已返回中继站";
                string mode=waiting?"悬停":airborne?"航行":"就绪";
                int progress=Mathf.FloorToInt(distance*100f);
                if (noticeTime>0 && storm<=0) return $"{mode}   {progress}%\n"+notice;
                if (PrecisionWindow) return $"{mode}   {progress}%\n精准开盾剩余  {SecondsLeft(PrecisionLeft):F1} 秒";
                if (gates==2) return $"{mode}   {progress}%\n已通过两道光环 · 终点在望";
                string info=storm>0 ? $"风暴剩余 {SecondsLeft(storm):F1} 秒" : $"通过光环 {gates}/2";
                return $"{mode}   {progress}%\n"+info+"  "+(shield?"护盾已开":usedShield?"护盾耗尽":"护盾 ×1");
            }
        }

        public override string Primary => isBoss ? (slow?"恢复常速":"时间减速") :
            Arrived?"已抵港":waiting?"继续航行":airborne?"悬停":retry?"重新出发":"启航";
        public override string Secondary => isBoss ? (armed || hits==3 ? "" : "反击") :
            gates==2 ? "" : shield?"收起护盾":usedShield?"护盾耗尽":"相位护盾";
        public override string Advice
        {
            get
            {
                if (!isBoss)
                {
                    if (Arrived) return "已安全抵港。保持光轨畅通，等待接收器充满能量。";
                    if (!linked) return "用第一面镜子将青光向上反射，绕过两堵隔墙，照亮右上方的接收器。";
                    if (retry) return "点「重新出发」继续航行。红环出现时及时悬停，等它变绿后再通过。";
                    if (gates==2) return waiting ? "前方已安全。点「继续航行」驶向终点。" : "前方已安全，保持光轨畅通即可抵港。";
                    if (SkillReady && CanJumpGate && InStorm && !shield && !PrecisionWindow && (waiting || storm>TimeToGate))
                        return waiting || usedShield || HasStardust ? "现在点「光轨跃迁」可越过红环，也可以悬停等风暴消散。" :
                            "现在点「光轨跃迁」可越过红环。想收集星砂，就等金色星芒亮起时开盾。";
                    if (waiting)
                    {
                        if (storm>0) return shield ? "护盾已开启。点「继续航行」即可穿过风暴。" : "星舰已悬停，等红环变绿。\n再点「继续航行」通过。";
                        return "点「继续航行」恢复飞行。红环表示危险，绿环表示可以安全通过。";
                    }
                    if (storm>0 && storm<=TimeToGate) return "风暴即将消散。保持航行，光环将在星舰抵达前变绿。";
                    if (storm>0 && !shield && usedShield) return "护盾已用尽。立即点「悬停」，等红环变绿后再继续航行。";
                    if (PrecisionWindow) return "金色星芒亮起！现在开启「相位护盾」穿过红环，护盾就会回充。";
                    if (timedShield) return "精准开盾！保持航行，穿过红环即可回充护盾。";
                    if (storm>0 && !shield) return "可悬停等红环变绿，也可等金色星芒亮起后开盾，穿过红环回充护盾。";
                    if (shield) return "护盾已开启。穿过红环时会自动抵挡一次冲击，穿过绿环不会消耗护盾。";
                    if (airborne && !usedShield) return HasStardust ? "星砂已收集。下一道红环出现时，可以直接开盾通过。" :
                        "红环代表风暴。等金色星芒亮起再开盾，穿过红环可获得星砂并回充护盾。";
                    return airborne ? "留意前方光环。光环变红时点「悬停」，等它变绿后再继续航行。" :
                        "光轨已接通。点「启航」开始飞行。遇到红环可悬停等待，也可开启护盾通过。";
                }
                if (hits==3) return "保持红光照射核心，等待充能完成。";
                if (ShowSupport) return SupportAdvice;
                string route=hits==0 ? "让红光经右上方折回，从上方射入核心。" :
                    hits==1 ? "让红光经左下方折回，从下方射入核心。" : "改走右下方，调整底部中央的镜子，让红光向上射入核心。";
                if (!linked) return route+"也可点顶部「星舰支援」，由星舰帮你校准。";
                if (armed) return "保持锁定，金环亮起时自动击破一层装甲。中途失去锁定会浪费这次机会。";
                if (PrecisionWindow) return HasStardust ? "金色星芒亮起！点击核心或「反击」，再次打出完美反击。" :
                    "金色星芒亮起！点击核心或「反击」，击破装甲并收集星砂。";
                if (SkillReady) return HasStardust ? "可点「预备反击」自动出击一次，也可等金环亮起后手动反击。" :
                    "点「预备反击」可自动出击一次。想收集星砂，就等金色星芒亮起后手动反击。";
                return exposed ? "金环已亮！点击核心或「反击」击破一层装甲。" :
                    "金环亮起时可反击。抓住金色星芒闪耀的瞬间，打出完美反击。";
            }
        }

        /// <summary>幽灵提示按阶段只显示当前有用的镜面，互斥的末段姿态不提前泄露。</summary>
        public OpticPose Guide(InteractableOptic optic)
        {
            if (!isBoss) return optic.SolutionPose;
            int id=optic.OpticId;
            if (hits==0 && (id==10 || id==11) || hits==1 && id>=13 && id<=15) return optic.SolutionPose;
            if (hits==2)
            {
                if (id==10 || id==15) return new OpticPose(optic.SolutionPose.Position,id==10?135:-45);
                if (id==16) return optic.SolutionPose;
            }
            return optic.Pose;
        }

        public override void Act(int action)
        {
            if (hits==3 || Arrived || sim.Rules.IsCleared) return;
            if (isBoss)
            {
                if (action==0) slow=!slow;
                else if (!armed) committed=true;
                return;
            }
            if (!linked) return;
            if (action==0)
            {
                if (airborne) waiting=!waiting;
                else { airborne=true; retry=false; }
            }
            else if (!usedShield && gates<2)
            {
                timedShield=PrecisionWindow;
                shield=!shield;
                Play(LabSound.SwitchOn);
            }
        }

        /// <summary>重播星序不消耗技能。跃迁在下一次有效光路上结算，预备反击从部署起持续检查锁定。</summary>
        public void UseSkill()
        {
            if (!SkillReady) return;
            if (MemoryPhase)
            {
                supportAge=0;
                Play(LabSound.SwitchOn);
                return;
            }
            if (!isBoss)
            {
                jumpQueued=true;
                return;
            }
            armed=skillSpent=true;
            Play(LabSound.SwitchOn);
        }

        /// <summary>换侧开炮时同步改变真实发射口与方向，确保双后端使用同一根入射光。</summary>
        public override void Before(float dt)
        {
            if (!isBoss) return;
            var source=sim.Emitters[0];
            int sign=hits==1 ? -1 : 1;
            source.LocalDirection=sign*Vector2.right;
            source.transform.position=dock*sign;
        }

        protected override bool AdvanceMission(RayTraceResult result,float dt)
        {
            if (result==null || sim.Rules.IsCleared) return hits==3 || Arrived;
            age+=dt;
            flash=Mathf.Max(0,flash-dt);
            sparks=Mathf.Max(0,sparks-dt);
            noticeTime-=dt;
            if (isBoss) return Counter(result,dt);
            return Fly(result,dt);
        }

        private void Play(LabSound sound)
        {
            if (audio && audio.isActiveAndEnabled) audio.Play(sound);
        }

        /// <summary>本次远征只收集一份星砂，重复成功仍可触发回充或提前反击。</summary>
        private void Reward(Vector2 origin,string message)
        {
            HasStardust=true;
            sparkOrigin=origin;
            sparks=1;
            notice=message;
            noticeTime=1.32f;
            Play(LabSound.SwitchOn);
        }

        /// <summary>分段弧长参数化。每段从前一个实际碰撞点出发，消除求交偏移引起的跳动。</summary>
        private Vector2 Sample(float fraction,out Vector2 direction)
        {
            float s=lengths[points-1]*fraction;
            int i=1;
            while (i<points-1 && lengths[i]<s) i++;
            direction=(path[i]-path[i-1]).normalized;
            return Vector2.Lerp(path[i-1],path[i],Mathf.InverseLerp(lengths[i-1],lengths[i],s));
        }

        /// <summary>沿真实光轨跃进全程的五分之一。跃迁距离小于两环间距，所以一次最多越过一道环。
        /// 跃过红环没有发生护盾碰撞，不消耗护盾，也不触发精准开盾的奖励。</summary>
        private void Jump()
        {
            skillSpent=true;
            jumpQueued=false;
            jumpLife=1;
            float end=Mathf.Min(1,distance+JumpRange);
            for (int i=0;i<jumpTrail.Length;i++)
            {
                float s=Mathf.Lerp(Mathf.Max(distance,.023f),end,i/(float)(jumpTrail.Length-1));
                Vector2 p=Sample(s,out var tangent);
                jumpTrail[i]=new Ray2D(p,tangent);
            }
            notice="光轨跃迁完成";
            if (CanJumpGate)
            {
                notice=InStorm ? "跃迁成功  ·  已越过红环" : "跃迁成功  ·  已越过绿环";
                gates++;
                if (gates==2) shield=false;
                storm=0;
                timedShield=false;
            }
            distance=end;
            noticeTime=1.2f;
            Play(LabSound.Charged);
        }

        private bool Fly(RayTraceResult trace,float dt)
        {
            linked=trace.HitSummaries.ContainsKey(80) && trace.Segments.Count<path.Length;
            if (!linked)
            {
                retry |= airborne;
                airborne=waiting=shield=usedShield=timedShield=false;
                jumpQueued=false;
                distance=storm=noticeTime=sparks=jumpLife=0;
                gates=0;
                arena.DrawFlight(age,dock+Vector2.right*.68f,Vector2.right,false,Vector2.zero,Vector2.zero,0,false,false,flash);
                return false;
            }
            path[0]=dock;
            points=1;
            foreach (var segment in trace.Segments)
            {
                path[points]=segment.EndPoint;
                lengths[points]=lengths[points-1]+Vector2.Distance(path[points-1],path[points]);
                points++;
            }
            jumpLife=Mathf.Max(0,jumpLife-dt/.85f);
            if (airborne && !Arrived)
            {
                bool precision=PrecisionWindow;
                float before=distance;
                if (jumpQueued) Jump();
                else if (!waiting) distance=Mathf.Min(1,distance+dt/FlightSeconds);
                if (gates<2)
                {
                    // 跃迁可能落在下一道环的预警区内，仍需按落点触发下一场风暴。
                    float trigger=NextGate-WarningSeconds/FlightSeconds;
                    if (before<trigger && distance>=trigger)
                    {
                        storm=StormSeconds;
                        Play(LabSound.HazardAlert);
                    }
                    // 越过光环的这一帧只推进到交点，以免帧尾风暴恰好消散而错判。
                    else storm=Mathf.Max(0,storm-(waiting ? dt : Mathf.Min(dt,(NextGate-before)*FlightSeconds)));
                    if (storm<=0) timedShield=false;
                    if (!precision && PrecisionWindow) Play(LabSound.SwitchOn);
                    if (distance>=NextGate)
                    {
                        if (storm>0 && !shield)
                        {
                            retry=true;
                            airborne=false;
                            distance=gates==0?0:.39f;
                            flash=.65f;
                            Play(LabSound.HazardAlert);
                        }
                        else
                        {
                            if (storm>0)
                            {
                                usedShield=!timedShield;
                                shield=false;
                                if (timedShield) Reward(Sample(NextGate,out _),"精准开盾  ·  护盾已回充");
                            }
                            gates++;
                            Play(LabSound.Charged);
                        }
                        if (usedShield || gates==2) shield=false;
                        timedShield=false;
                        storm=0;
                    }
                }
            }
            var location=Sample(Mathf.Max(distance,.023f),out var dir);
            var ring=Sample(NextGate,out var ahead);
            float warning=distance<NextGate-WarningSeconds/FlightSeconds ? -1f : storm/StormSeconds;
            arena.DrawFlight(age,location,dir,gates<2,ring,ahead,warning,shield,waiting,flash,
                PrecisionLeft/ShieldWindow,timedShield,sparkOrigin,sparks,jumpTrail,jumpLife);
            return Arrived;
        }

        /// <summary>手动与预备反击使用同一层装甲判定。自动出击不获得星砂，也不提前下一次开环。</summary>
        private void BreakArmor()
        {
            autoFlash=armed;
            bool perfect=!armed && PrecisionWindow;
            hits++;
            NextArmor();
            elapsed=perfect && hits<3 ? 1f : 0;
            linked=exposed=armed=false;
            flash=.8f;
            noticeTime=0;
            if (perfect) Reward(Vector2.zero,"完美反击  ·  下次反击提前");
            if (autoFlash)
            {
                notice="自动反击  ·  击破一层装甲";
                noticeTime=1.2f;
            }
            sim.GetComponent<SceneVisualStyler>()?.ClearHint();
            Play(LabSound.Charged);
        }

        /// <summary>反击要求返回光从正确方位进入核心。蓄力期抢攻会让装甲重新闭合，保留已打破的层数。</summary>
        private bool Counter(RayTraceResult trace,float dt)
        {
            if (hits<3)
            {
                linked=false;
                foreach (var segment in trace.Segments)
                    if (segment.HitSurfaceId==80 && segment.Direction.y*(hits==0?-1:1)>.91f) linked=true;
                UpdateSupport(dt);
                if (armed && !linked)
                {
                    armed=false;
                    notice="锁定中断  ·  预备反击失效";
                    noticeTime=1.6f;
                    Play(LabSound.HazardAlert);
                }
                if (committed && dt>0)
                {
                    committed=false;
                    if (linked && exposed) BreakArmor();
                    else
                    {
                        notice=!linked?"上次反击未锁定核心":"反击过早 · 蓄力已重置";
                        noticeTime=1.2f;
                        if (linked) elapsed=0;
                        Play(LabSound.HazardAlert);
                    }
                }
                if (hits<3)
                {
                    elapsed+=dt*ClockRate;
                    if (armed && elapsed>=Charge) BreakArmor();
                    else
                    {
                        if (elapsed>=Charge+Window) elapsed=0;
                        bool open=elapsed>=Charge;
                        if (open && !exposed) Play(LabSound.SwitchOn);
                        exposed=open;
                    }
                }
            }
            float cycle=hits==3?0:exposed ? 1-(elapsed-Charge)/Window : elapsed/Charge;
            arena.DrawBoss(age,hits,cycle,exposed && !ShowSupport,linked,flash,PrecisionLeft/CounterWindow,sparks,armed,autoFlash);
            return hits==3;
        }

        protected override void Release() => arena.Dispose();

        /// <summary>由理想入射点反推厚镜中心，45° 与 135° 共用水平入射轴时横向补偿 0.07√2。</summary>
        private static OpticData Mirror(int id,float x,float y,float angle,float start,float min,float max)
        {
            float a=angle*Mathf.Deg2Rad;
            Vector2 center=new Vector2(x+.07f*Mathf.Sin(a),y-.07f*Mathf.Cos(a));
            if (id==10 && max>=135) center=new Vector2(x+.07f*Mathf.Sqrt(2),y);
            if (id==15 && min<0 && max>0) center=new Vector2(x,y-.07f*Mathf.Sqrt(2));
            return new OpticData {
                id=id,type="PlaneMirror",color="White",interactive=min<max,
                initialPos=center,solutionPos=center,size=new Vector2(1.48f,.14f),
                initialAngleDeg=start,solutionAngleDeg=angle,
                constraints=new MovementData { canRotate=min<max, useAngleLimit=min<max, minAngleDeg=min, maxAngleDeg=max } };
        }

        /// <summary>逃逸的两个墙垛分别迫使光轨从上、下通过。终局三次攻击依次来自右、左、右侧。</summary>
        public static LevelData Read(int index)
        {
            if (index!=7 && index!=8) throw new ArgumentOutOfRangeException(nameof(index));
            bool boss=index==8;
            string color=boss?"Red":"Cyan";
            return new LevelData {
                id=500+index,chapter=boss?"三段反击":"光轨驾驶",title=boss?"噬星者":"星舰逃逸",
                parMoves=boss?8:6,
                tutorial=boss?"手动调镜，或点「星舰支援」拦截星雷、复现星序、追击弱点。锁定后等金环亮起，点击核心反击。":
                    "用青光铺设航线。遇到红环可悬停等它变绿，或开盾穿过风暴。精准开盾可回充护盾。",
                emitters=new[] { new EmitterData {id=1,color=color,direction=Vector2.right,
                    position=boss?new Vector2(1.58f,0):new Vector2(-6.7f,-2.55f)} },
                receivers=new[] { new ReceiverData {id=80,requiredColor=color,exactColor=true,
                    position=boss?Vector2.zero:new Vector2(6.65f,2.55f),size=Vector2.one*.74f} },
                gates=Array.Empty<GateData>(),switches=Array.Empty<SwitchData>(),hazards=Array.Empty<HazardData>(),
                obstacles=boss ? Array.Empty<ObstacleData>() : new[]{
                    new ObstacleData {id=40,position=new Vector2(-2.4f,-1.1f),size=new Vector2(.32f,5.2f)},
                    new ObstacleData {id=41,position=new Vector2(2.4f,1.1f),size=new Vector2(.32f,5.2f)}},
                optics=boss?new[] {
                    Mirror(10,5.35f,0,45,75,20,155), Mirror(11,5.35f,2.72f,135,110,100,165),
                    Mirror(12,0,2.72f,-135,-135,0,0),
                    Mirror(13,-5.35f,0,-135,-105,-165,-100), Mirror(14,-5.35f,-2.72f,-45,-20,-75,-10),
                    Mirror(15,0,-2.72f,45,15,-65,65), Mirror(16,5.35f,-2.72f,45,20,10,75)
                }:new[] {
                    Mirror(10,-4.85f,-2.55f,45,25,15,70), Mirror(11,-4.85f,2.55f,-135,-110,-160,-105),
                    Mirror(12,0,2.55f,135,155,105,165), Mirror(13,0,-2.55f,-45,-65,-75,-15),
                    Mirror(14,4.85f,-2.55f,45,65,15,75), Mirror(15,4.85f,2.55f,-135,-115,-165,-105)
                }
            };
        }
    }
}
