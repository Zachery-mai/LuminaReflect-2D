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
            internal LineRenderer Track, Progress;
        }
        private sealed class Pulse
        {
            internal LineRenderer Ring;
            internal Vector2 Center;
            internal Color Color;
            internal float Radius, StartTime;
        }
        private readonly List<SpriteRenderer> spots=new List<SpriteRenderer>();
        private readonly List<Indicator> rings=new List<Indicator>();
        private readonly List<Pulse> pulses=new List<Pulse>();
        private readonly Dictionary<TargetReceiver,Action<bool>> listeners=new Dictionary<TargetReceiver,Action<bool>>();
        private LaserSimulationManager simulation;
        private ProceduralSpriteFactory art;
        private Transform root;
        private ParticleSystem sparks,embers,bursts;
        private RayTraceResult trace;
        private int used,sequence;
        private float nextEmission;

        private void OnEnable()
        {
            simulation=GetComponent<LaserSimulationManager>();
            art=GetComponent<ProceduralSpriteFactory>();
            if (!root)
            {
                root=VisualGeometry.Child(transform,"Optical effects");
                sparks=Particles("Mirror sparks",LabSprite.Star);
                embers=Particles("Absorption embers",LabSprite.Glow);
                bursts=Particles("Charge burst",LabSprite.Star);
            }
            root.gameObject.SetActive(true);
            sparks.Play(); embers.Play(); bursts.Play();
            simulation.OnRayTraceUpdated+=SetTrace;
            simulation.LevelRestored+=ResetEffects;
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
            foreach (var pulse in pulses) if (pulse.Ring) pulse.Ring.enabled=false;
            foreach (var spot in spots) if (spot) spot.enabled=false;
            foreach (var ring in rings)
            {
                if (ring.Track) ring.Track.enabled=false;
                if (ring.Progress) ring.Progress.enabled=false;
            }
            nextEmission=0;
        }
        private void OnDisable()
        {
            simulation.OnRayTraceUpdated-=SetTrace;
            simulation.LevelRestored-=ResetEffects;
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
        private void Burst(TargetReceiver target)
        {
            ReceiverGeometry(target,out var center,out var radius,out var color);
            Spray(bursts,center,Vector2.up,color,32,360);
            Pulse slot=null;
            foreach (var p in pulses) if (!p.Ring.enabled) { slot=p; break; }
            if (slot==null)
            {
                slot=new Pulse {Ring=VisualGeometry.Line(root,"Charge wave",art.BeamMaterial,LuminaSorting.VFX,2)};
                pulses.Add(slot);
            }
            slot.Center=center; slot.Radius=radius; slot.Color=color;
            slot.StartTime=Time.time; slot.Ring.enabled=true;
        }
        private void AnimatePulses()
        {
            foreach (var p in pulses)
            {
                if (!p.Ring.enabled) continue;
                float t=(Time.time-p.StartTime)/.42f;
                if (t>=1f) { p.Ring.enabled=false; continue; }
                var color=Color.Lerp(p.Color,Color.white,.45f);
                color.a=1f-t;
                p.Ring.startColor=p.Ring.endColor=color;
                p.Ring.widthMultiplier=.10f*(1f-.65f*t);
                VisualGeometry.Arc(p.Ring,p.Center,p.Radius+.70f*t,0,360,64);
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
            bool emit=Time.time>=nextEmission;
            if (emit) nextEmission=Time.time+.09f;
            if (simulation.isActiveAndEnabled)
            {
                for (int i=0;i<simulation.Emitters.Count;i++)
                {
                    var e=simulation.Emitters[i];
                    if (!e.IsOn || e.Color==LaserColor.None || e.InitialEnergy<=0) continue;
                    var spec=e.ToEmitterSpec();
                    var color=spec.Color.ToUnityColor();
                    color.a=.5f+.15f*Mathf.Sin(Time.time*5);
                    Spot(spec.Origin,.55f+.2f*Mathf.Clamp01(spec.Energy),color,LabSprite.Glow);
                }
                if (trace!=null) foreach (var s in trace.Segments)
                {
                    if (!s.DidHit) continue;
                    Color color=s.Color.ToUnityColor();
                    if (s.IsTotalInternalReflection || s.HitSurfaceType==OpticalSurfaceType.PlaneMirror ||
                        s.HitSurfaceType==OpticalSurfaceType.BeamSplitter)
                    {
                        Spot(s.EndPoint,.27f+.12f*Mathf.Clamp01(s.Energy),color,LabSprite.Star);
                        if (emit) Spray(sparks,s.EndPoint,OpticalMath.Reflect(s.Direction,s.HitNormal),color,2,70);
                    }
                    if (s.HitSurfaceType==OpticalSurfaceType.Absorber)
                    {
                        Color hot=Color.Lerp(color,new Color(1,.45f,.08f),.68f);
                        Spot(s.EndPoint,.28f,hot,LabSprite.Glow);
                        if (emit) Spray(embers,s.EndPoint,s.HitNormal,hot,3,115);
                    }
                }
            }
            for (int i=used;i<spots.Count;i++) spots[i].enabled=false;
            UpdateRings();
            AnimatePulses();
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
                        Progress=VisualGeometry.Line(root,"Charge progress",art.BeamMaterial,LuminaSorting.VFX,1) });
                var ring=rings[i];
                ReceiverGeometry(target,out var center,out float radius,out var color);
                ring.Track.enabled=true;
                ring.Track.startColor=ring.Track.endColor=new Color(.28f,.52f,.70f,.45f);
                ring.Track.widthMultiplier=.042f;
                VisualGeometry.Arc(ring.Track,center,radius,90,-360,64);
                ring.Progress.enabled=target.ChargeProgress>0f;
                if (ring.Progress.enabled)
                {
                    ring.Progress.startColor=ring.Progress.endColor=Color.Lerp(color,Color.white,.23f);
                    ring.Progress.widthMultiplier=.075f;
                    VisualGeometry.Arc(ring.Progress,center,radius,90,-360*target.ChargeProgress,
                        Mathf.Max(1,Mathf.CeilToInt(64*target.ChargeProgress)));
                }
            }
            for (int i=receivers.Count;i<rings.Count;i++)
            {
                rings[i].Progress.enabled=rings[i].Track.enabled=false;
            }
        }
    }
}
