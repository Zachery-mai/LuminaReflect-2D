// Module 3: 光束渲染与场景美术 (翟子璇)
using System;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    /// <summary>用共享粒子系统和可复用光斑、环形指示器表现当前光路；缓存帧也推进充能显示。</summary>
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    [RequireComponent(typeof(ProceduralSpriteFactory),typeof(LaserSimulationManager))]
    public sealed class OpticalVFXManager : MonoBehaviour
    {
        private sealed class Indicator
        {
            internal LineRenderer Track, Progress, Orbit;
        }
        private sealed class Pulse
        {
            internal LineRenderer Ring, Echo;
            internal Vector2 Center;
            internal Color Color;
            internal float Radius, StartTime;
        }
        private readonly List<SpriteRenderer> spots=new List<SpriteRenderer>();
        private readonly List<Indicator> rings=new List<Indicator>();
        private readonly List<LineRenderer> hazardRings=new List<LineRenderer>();
        private readonly List<Pulse> pulses=new List<Pulse>();
        private readonly Dictionary<TargetReceiver,Action<bool>> listeners=new Dictionary<TargetReceiver,Action<bool>>();
        private LaserSimulationManager simulation;
        private LaserBeamRenderer beams;
        private ProceduralAudioManager audioManager;
        private StrokePool waveRings;
        private ProceduralSpriteFactory art;
        private Transform root;
        private ParticleSystem sparks,embers,bursts,dust;
        private RayTraceResult trace;
        private int used,sequence;
        private float nextEmission,nextDust,lastDistance=-1f;
        private bool suppressed;

        private void OnEnable()
        {
            simulation=GetComponent<LaserSimulationManager>();
            beams=GetComponent<LaserBeamRenderer>();
            audioManager=GetComponent<ProceduralAudioManager>();
            art=GetComponent<ProceduralSpriteFactory>();
            if (!root)
            {
                root=VisualGeometry.Child(transform,"Optical effects");
                waveRings=new StrokePool(root,art.BeamMaterial,LuminaSorting.VFX);
                sparks=Particles("Mirror sparks",LabSprite.Star);
                embers=Particles("Absorption embers",LabSprite.Glow);
                bursts=Particles("Charge burst",LabSprite.Star);
                dust=Particles("Ambient dust",LabSprite.Glow);
            }
            root.gameObject.SetActive(true);
            sparks.Play(); embers.Play(); bursts.Play(); dust.Play();
            simulation.OnRayTraceUpdated+=SetTrace;
            simulation.LevelRestored+=ResetEffects;
            simulation.OnLevelCleared+=FinalBurst;
            simulation.PartRegistrationChanged+=Registration;
            for (int i=0;i<simulation.Receivers.Count;i++) Registration(simulation.Receivers[i],true);
            SetTrace(simulation.LastResult);
        }
        private void SetTrace(RayTraceResult result)
        {
            if (result==null) ResetEffects();
            else trace=result;
        }
        private void ResetEffects()
        {
            trace=null;
            if (sparks) sparks.Clear();
            if (embers) embers.Clear();
            if (bursts) bursts.Clear();
            if (dust) dust.Clear();
            foreach (var pulse in pulses)
            {
                if (pulse.Ring) pulse.Ring.enabled=false;
                if (pulse.Echo) pulse.Echo.enabled=false;
            }
            foreach (var spot in spots) if (spot) spot.enabled=false;
            foreach (var ring in rings)
            {
                if (ring.Track) ring.Track.enabled=false;
                if (ring.Progress) ring.Progress.enabled=false;
                if (ring.Orbit) ring.Orbit.enabled=false;
            }
            foreach (var h in hazardRings) if (h) h.enabled=false;
            waveRings.Begin();
            waveRings.End();
            lastDistance=-1f;
            nextEmission=0;
            nextDust=0;
        }
        private void OnDisable()
        {
            simulation.OnRayTraceUpdated-=SetTrace;
            simulation.LevelRestored-=ResetEffects;
            simulation.OnLevelCleared-=FinalBurst;
            simulation.PartRegistrationChanged-=Registration;
            foreach (var entry in listeners)
                if (entry.Key) entry.Key.ChargeStateChanged-=entry.Value;
            listeners.Clear();
            ResetEffects();
            if (root) root.gameObject.SetActive(false);
        }
        private void OnDestroy() { if (root) Destroy(root.gameObject); }

        private void Registration(LevelPart part,bool added)
        {
            if (!(part is TargetReceiver target)) return;
            if (added)
            {
                Action<bool> charge=full => { if (full) Burst(target); };
                listeners.Add(target,charge);
                target.ChargeStateChanged+=charge;
            }
            else if (listeners.TryGetValue(target,out var listener))
            {
                target.ChargeStateChanged-=listener;
                listeners.Remove(target);
            }
        }
        private static void ReceiverGeometry(TargetReceiver target,out Vector2 center,out float radius,out Color color)
        {
            var shape=target.Surface.Shape;
            center=shape ? (Vector2)shape.bounds.center : (Vector2)target.transform.position;
            radius=shape ? Mathf.Max(shape.bounds.extents.x,shape.bounds.extents.y)+.13f : .5f;
            color=target.RequiredColor==LaserColor.None ? Color.cyan : target.RequiredColor.ToUnityColor();
        }
        private void FinalBurst(LevelClearStats stats)
        {
            foreach (var r in simulation.Receivers)
                Spray(bursts,r.transform.position,Vector2.up,new Color(1f,.86f,.48f),28,360);
        }

        /// <summary>各支路按自身父链光程绘制星芒和尾迹，反射、分光、瞬移后不跨空白区补线。</summary>
        private void AnimateWave()
        {
            var wave=beams.Wave;
            float distance=wave.Distance;
            if (distance<0f || distance<lastDistance) lastDistance=-1f;
            if (distance<0f) return;
            bool replay=beams.IsReplaying;
            var gold=new Color(1f,.79f,.36f);
            for (int i=0;i<wave.Count;i++)
            {
                var step=wave[i];
                if (distance<step.Start) continue;
                var s=step.Segment;
                var color=Color.Lerp(s.Color.ToUnityColor(),gold,.25f);
                var core=Color.Lerp(color,Color.white,.64f);
                if (distance<step.End)
                {
                    float t=Mathf.InverseLerp(step.Start,step.End,distance);
                    var pos=Vector2.Lerp(s.StartPoint,s.EndPoint,t);
                    if (!beams.OnBoard(pos)) continue;
                    Spot(pos,1.16f,new Color(color.r,color.g,color.b,.41f),LabSprite.Glow);
                    Spot(pos,.8f,core,LabSprite.Star);
                    Spot(pos,.3f,Color.white,LabSprite.Glow);
                    // 双脉冲外框使头部在同色长光束上也容易辨认。
                    var ring=waveRings.Take(gold,.037f);
                    VisualGeometry.Arc(ring,pos,.18f,0,360,28);
                }
                if (distance-step.End<.84f)
                {
                    for (int n=1;n<=6;n++)
                    {
                        float d=distance-n*.14f;
                        if (d<step.Start || d>=step.End) continue;
                        var p=Vector2.Lerp(s.StartPoint,s.EndPoint,Mathf.InverseLerp(step.Start,step.End,d));
                        if (!beams.OnBoard(p)) continue;
                        color.a=(7-n)*.11f;
                        Spot(p,.078f*(7-n),color,LabSprite.Glow);
                    }
                }
                if (!s.DidHit || distance<step.End || !beams.OnBoard(s.EndPoint)) continue;
                bool target=s.HitSurfaceType==OpticalSurfaceType.Receiver;
                if (replay && lastDistance<step.End && audioManager)
                    audioManager.PlayContact(s.BounceIndex,target);
                float age=Mathf.Clamp01((distance-step.End)/(target?3.5f:2.2f));
                if (age<1f)
                {
                    color.a=.85f*(1f-age);
                    var echo=waveRings.Take(color,.058f-.042f*age);
                    VisualGeometry.Arc(echo,s.EndPoint,.1f+(target?.64f:.33f)*age,0,360,36);
                    Spot(s.EndPoint,.9f,color,LabSprite.Glow);
                }
                if (replay) Spot(s.EndPoint,.35f+.38f*(1f-age),target?gold:core,LabSprite.Star);
            }
            lastDistance=distance;
        }
        private void Burst(TargetReceiver target)
        {
            ReceiverGeometry(target,out var center,out var radius,out var color);
            Spray(bursts,center,Vector2.up,Color.Lerp(color,Color.white,.3f),42,360);
            Pulse slot=null;
            foreach (var p in pulses) if (!p.Ring.enabled) { slot=p; break; }
            if (slot==null)
            {
                slot=new Pulse {
                    Ring=VisualGeometry.Line(root,"Charge wave",art.BeamMaterial,LuminaSorting.VFX,2),
                    Echo=VisualGeometry.Line(root,"Charge echo",art.BeamMaterial,LuminaSorting.VFX,1)
                };
                pulses.Add(slot);
            }
            slot.Center=center; slot.Radius=radius; slot.Color=color;
            slot.StartTime=Time.time; slot.Ring.enabled=true; slot.Echo.enabled=true;
        }
        private void AnimatePulses()
        {
            foreach (var p in pulses)
            {
                if (!p.Ring.enabled) continue;
                float t=(Time.time-p.StartTime)/.52f;
                if (t>=1f) { p.Ring.enabled=false; if (p.Echo) p.Echo.enabled=false; continue; }
                var color=Color.Lerp(p.Color,Color.white,.45f);
                color.a=(1f-t)*(1f-t*.35f);
                p.Ring.startColor=p.Ring.endColor=color;
                p.Ring.widthMultiplier=.115f*(1f-.62f*t);
                VisualGeometry.Arc(p.Ring,p.Center,p.Radius+.95f*t,0,360,64);
                if (p.Echo)
                {
                    float e=Mathf.Clamp01((t-.14f)/.86f);
                    p.Echo.enabled=e>0f;
                    if (e>0f)
                    {
                        var ec=p.Color; ec.a=(1f-e)*.62f;
                        p.Echo.startColor=p.Echo.endColor=ec;
                        p.Echo.widthMultiplier=.068f*(1f-.55f*e);
                        VisualGeometry.Arc(p.Echo,p.Center,p.Radius+.58f*e,0,360,48);
                    }
                }
            }
        }

        private ParticleSystem Particles(string name,LabSprite texture)
        {
            var ps=VisualGeometry.Child(root,name).gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false;
            main.loop=true;
            main.maxParticles=512;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=ps.emission;
            emission.enabled=false;
            var shape=ps.shape;
            shape.enabled=false;
            var fade=ps.colorOverLifetime;
            var gradient=new Gradient();
            gradient.SetKeys(new[] {new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[] {new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
            fade.color=gradient; fade.enabled=true;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=art.AdditiveMaterial;
            var block=new MaterialPropertyBlock();
            block.SetTexture("_MainTex",art.GetTexture(texture));
            renderer.SetPropertyBlock(block);
            renderer.sortingLayerName=LuminaSorting.VFX;
            renderer.sortingOrder=3;
            return ps;
        }

        private void Spot(Vector2 center,float diameter,Color color,LabSprite kind)
        {
            if (used==spots.Count)
            {
                var s=VisualGeometry.Child(root,"Glow").gameObject.AddComponent<SpriteRenderer>();
                s.sharedMaterial=art.AdditiveMaterial;
                s.sortingLayerName=LuminaSorting.VFX;
                spots.Add(s);
            }
            var spot=spots[used++];
            spot.enabled=true;
            spot.sprite=art.GetSprite(kind);
            spot.color=color;
            spot.transform.position=center;
            spot.transform.localScale=Vector3.one*diameter;
        }
        private void Spray(ParticleSystem system,Vector2 point,Vector2 axis,Color color,int count,float spread)
        {
            float baseAngle=VisualGeometry.Angle(axis);
            for (int i=0;i<count;i++)
            {
                float noise=Mathf.Repeat(++sequence*.618034f,1f);
                Vector2 velocity=VisualGeometry.Unit(baseAngle+(noise-.5f)*spread)*(.33f+noise*1.5f);
                system.Emit(new ParticleSystem.EmitParams {
                    position=point,velocity=velocity,startColor=color,startLifetime=.15f+.22f*noise,
                    startSize=.035f+.07f*noise },1);
            }
        }
        private void LateUpdate()
        {
            used=0;
            bool mask=beams && beams.MaskLiveHits;
            if (mask && !suppressed)
            {
                // 暂停下的粒子不会自行消退，进入回放或盲光布阵时需主动消除旧命中。
                sparks.Clear();
                embers.Clear();
                bursts.Clear();
                foreach (var p in pulses) p.Ring.enabled=p.Echo.enabled=false;
            }
            suppressed=mask;
            bool emit=Time.time>=nextEmission;
            if (emit) nextEmission=Time.time+.09f;
            if (simulation.isActiveAndEnabled)
            {
                if (Time.time>=nextDust)
                {
                    nextDust=Time.time+.24f;
                    float nx=Mathf.Repeat(++sequence*.618034f,1f)*16f-8f;
                    float ny=Mathf.Repeat(++sequence*.381966f,1f)*9f-4.5f;
                    Color mote=sequence%3==0 ? new Color(.55f,.42f,1f,.26f) : new Color(.26f,.92f,1f,.24f);
                    dust.Emit(new ParticleSystem.EmitParams {
                        position=new Vector3(nx,ny,0),
                        velocity=new Vector3((Mathf.Repeat(sequence*.17f,1f)-.5f)*.16f,.08f+Mathf.Repeat(sequence*.29f,1f)*.14f,0),
                        startColor=mote,startLifetime=2.4f,startSize=.075f+Mathf.Repeat(sequence*.43f,1f)*.08f },1);
                }
                for (int i=0;i<simulation.Emitters.Count;i++)
                {
                    var e=simulation.Emitters[i];
                    if (!e.IsOn || e.Color==LaserColor.None || e.InitialEnergy<=0) continue;
                    var spec=e.ToEmitterSpec();
                    var color=spec.Color.ToUnityColor();
                    color.a=.55f+.18f*Mathf.Sin(Time.time*5.5f);
                    Spot(spec.Origin,.62f+.22f*Mathf.Clamp01(spec.Energy),color,LabSprite.Glow);
                    Spot(spec.Origin,.28f,Color.Lerp(color,Color.white,.6f),LabSprite.Star);
                }
                for (int i=0;!mask && i<simulation.Switches.Count;i++)
                {
                    var sw=simulation.Switches[i];
                    if (!sw.IsActive) continue;
                    Color c=sw.RequiredColor==LaserColor.None ? new Color(.25f,1f,.85f) : sw.RequiredColor.ToUnityColor();
                    c.a=.48f+.16f*Mathf.Sin(Time.time*6f);
                    Spot(sw.transform.position,.92f,c,LabSprite.Glow);
                }
                if (trace!=null && !mask) foreach (var s in trace.Segments)
                {
                    if (!s.DidHit) continue;
                    Color color=s.Color.ToUnityColor();
                    if (s.IsTotalInternalReflection || s.HitSurfaceType==OpticalSurfaceType.PlaneMirror ||
                        s.HitSurfaceType==OpticalSurfaceType.BeamSplitter || s.HitSurfaceType==OpticalSurfaceType.CurvedMirror)
                    {
                        Spot(s.EndPoint,.32f+.14f*Mathf.Clamp01(s.Energy),Color.Lerp(color,Color.white,.35f),LabSprite.Star);
                        Spot(s.EndPoint,.48f,.55f*color,LabSprite.Glow);
                        if (emit) Spray(sparks,s.EndPoint,OpticalMath.Reflect(s.Direction,s.HitNormal),color,3,72);
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.Portal)
                    {
                        Color pv=new Color(.68f,.44f,1f,.92f);
                        Spot(s.EndPoint,.46f,pv,LabSprite.Glow);
                        Spot(s.EndPoint,.30f,new Color(1f,.86f,.52f,1f),LabSprite.Star);
                        if (emit) Spray(sparks,s.EndPoint,s.HitNormal,pv,3,120);
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.GravityWell)
                    {
                        Color gold=new Color(1f,.78f,.38f,.85f);
                        Spot(s.EndPoint,.42f,gold,LabSprite.Glow);
                        if (emit) Spray(sparks,s.EndPoint,-s.Direction,gold,3,140);
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.EnergyAmplifier)
                    {
                        Color ampC=Color.Lerp(color,new Color(1f,.92f,.55f),.55f);
                        Spot(s.EndPoint,.44f,ampC,LabSprite.Star);
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.RefractiveBlock || s.HitSurfaceType==OpticalSurfaceType.ColorFilter)
                    {
                        Spot(s.EndPoint,.26f,Color.Lerp(color,Color.white,.4f),LabSprite.Glow);
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.Hazard)
                    {
                        Color danger=new Color(1f,.18f,.24f,.95f);
                        Spot(s.EndPoint,.58f+.18f*Mathf.Sin(Time.time*16f),danger,LabSprite.Glow);
                        Spot(s.EndPoint,.38f,new Color(1f,.72f,.42f,1f),LabSprite.Star);
                        if (emit) Spray(embers,s.EndPoint,s.HitNormal,danger,5,150);
                    }
                    else if (s.HitSurfaceType==OpticalSurfaceType.Absorber)
                    {
                        Color hot=Color.Lerp(color,new Color(1,.45f,.08f),.68f);
                        Spot(s.EndPoint,.30f,hot,LabSprite.Glow);
                        if (emit) Spray(embers,s.EndPoint,s.HitNormal,hot,3,115);
                    }
                }
            }
            waveRings.Begin();
            if (beams && beams.isActiveAndEnabled) AnimateWave();
            waveRings.End();
            for (int i=used;i<spots.Count;i++) spots[i].enabled=false;
            UpdateRings();
            UpdateHazardRings();
            if (!mask) AnimatePulses();
        }
        private void UpdateRings()
        {
            var receivers=simulation.Receivers;
            for (int i=0;i<receivers.Count;i++)
            {
                var target=receivers[i];
                if (i==rings.Count)
                    rings.Add(new Indicator {
                        Track=VisualGeometry.Line(root,"Charge track",art.BeamMaterial,LuminaSorting.VFX),
                        Progress=VisualGeometry.Line(root,"Charge progress",art.BeamMaterial,LuminaSorting.VFX,1),
                        Orbit=VisualGeometry.Line(root,"Target orbit",art.BeamMaterial,LuminaSorting.VFX,1) });
                var ring=rings[i];
                ReceiverGeometry(target,out var center,out float radius,out var color);
                ring.Track.enabled=true;
                Color trackColor=suppressed ? Color.Lerp(new Color(.24f,.48f,.68f,.48f),color,.32f) :
                    target.IsBlockedByHazard ? new Color(1f,.22f,.28f,.78f) :
                    target.IsWrongColorLit ? new Color(1f,.66f,.18f,.75f) :
                    Color.Lerp(new Color(.24f,.48f,.68f,.48f),color,.32f);
                ring.Track.startColor=ring.Track.endColor=trackColor;
                ring.Track.widthMultiplier=.045f;
                VisualGeometry.Arc(ring.Track,center,radius,90,-360,64);

                ring.Orbit.enabled=true;
                bool charged=!suppressed && target.IsCharged;
                float spin=Time.time*(charged ? 120f : !suppressed && target.IsLit ? 85f : 28f);
                Color orbitTint=charged ? Color.Lerp(color,Color.white,.55f) :
                    !suppressed && target.IsWrongColorLit ? new Color(1f,.58f,.18f,.8f) :
                    new Color(color.r,color.g,color.b,.52f);
                ring.Orbit.startColor=ring.Orbit.endColor=orbitTint;
                ring.Orbit.widthMultiplier=charged ? .038f : .026f;
                VisualGeometry.Arc(ring.Orbit,center,radius+.11f,spin,110,24);

                ring.Progress.enabled=!suppressed && target.ChargeProgress>0f;
                if (ring.Progress.enabled)
                {
                    ring.Progress.startColor=ring.Progress.endColor=Color.Lerp(color,Color.white,.28f);
                    ring.Progress.widthMultiplier=.085f;
                    VisualGeometry.Arc(ring.Progress,center,radius,90,-360*target.ChargeProgress,
                        Mathf.Max(1,Mathf.CeilToInt(64*target.ChargeProgress)));
                }
            }
            for (int i=receivers.Count;i<rings.Count;i++)
            {
                rings[i].Progress.enabled=rings[i].Track.enabled=rings[i].Orbit.enabled=false;
            }
        }
        private void UpdateHazardRings()
        {
            var hazards=simulation.Hazards;
            for (int i=0;i<hazards.Count;i++)
            {
                var h=hazards[i];
                if (i==hazardRings.Count)
                    hazardRings.Add(VisualGeometry.Line(root,"Hazard ring",art.BeamMaterial,LuminaSorting.VFX,1));
                var line=hazardRings[i];
                var shape=h.Surface.Shape;
                Vector2 center=shape ? (Vector2)shape.bounds.center : (Vector2)h.transform.position;
                float radius=shape ? Mathf.Max(shape.bounds.extents.x,shape.bounds.extents.y)+.12f : .45f;
                line.enabled=true;
                bool triggered=!suppressed && h.IsTriggered;
                float pulse=triggered ? .75f+.25f*Mathf.Sin(Time.time*18f) : .42f+.18f*Mathf.Sin(Time.time*4f);
                line.startColor=line.endColor=new Color(1f,triggered ? .28f : .18f,.25f,pulse);
                line.widthMultiplier=triggered ? .072f : .034f;
                float spin=Time.time*(triggered ? -140f : -36f);
                VisualGeometry.Arc(line,center,radius+(triggered ? .06f*Mathf.Sin(Time.time*18f) : 0f),spin,360,8);
            }
            for (int i=hazards.Count;i<hazardRings.Count;i++) hazardRings[i].enabled=false;
        }
    }
}
