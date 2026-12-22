// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System.Collections.Generic;
using Lumina.OpticsCore;
using Lumina.OpticsCore.ShadowTide;
using UnityEngine;

namespace Lumina.GameplayLogic.ShadowTide
{
    /// <summary>四种异象分别以感光、单面反射、引力吸收和光谱选择性参与战斗。</summary>
    public enum AnomalyKind { StatueGargoyle, SilverShieldGuard, GravityDevourer, SpectralPhaseGhost }

    /// <summary>异象的动态状态与本步真实入射能量。</summary>
    public sealed class TideAnomaly
    {
        public AnomalyKind Kind;
        public Vector2 Position, FacingDir, CrystalNormal;
        public LaserColor PhaseColor;
        public float Health = 1, Overload, OverloadThreshold = .32f, Focus, DarkTime;
        public bool IsPetrified, Manifest;
        internal float exposure, bodyEnergy, gravity;
        internal Vector2 incident;
    }

    /// <summary>每个已部署光学面独立保存位姿；双向虫洞用伙伴下标相连。</summary>
    public sealed class TideRelic
    {
        public TideOptic Kind;
        public Vector2 Position;
        public float Angle, Charge, PulseClock;
        public int Partner = -1;
    }

    /// <summary>碎裂发生的真实时空位置，供渲染器生成短时粒子。</summary>
    public struct TideBurst { public Vector2 Position; public float Age; }

    /// <summary>由同一棵光路树驱动石化、伤害、引力过载、脉冲和护盾结算。</summary>
    public sealed class ShadowTideBattlefield
    {
        public const float MaxCoreShield = 100;
        public readonly List<TideAnomaly> Anomalies = new List<TideAnomaly>();
        public readonly List<TideRelic> Relics = new List<TideRelic>();
        public readonly List<TideSurface> Surfaces = new List<TideSurface>(64);
        public readonly List<TidePulse> Pulses = new List<TidePulse>();
        public readonly List<TideBurst> Bursts = new List<TideBurst>();
        public readonly ShadowSpatialGridTracer Tracer = new ShadowSpatialGridTracer();
        public readonly ShadowVisibility2DSolver Visibility = new ShadowVisibility2DSolver();
        public float Shield { get; private set; } = MaxCoreShield;
        public int Score { get; private set; }
        public int Kills { get; private set; }

        public TideAnomaly Spawn(AnomalyKind kind, Vector2 p, LaserColor phase = LaserColor.Red)
        {
            var target = new TideAnomaly { Kind = kind, Position = p, FacingDir = -p.normalized, PhaseColor = phase };
            Anomalies.Add(target);
            return target;
        }

        public void Place(TideOptic kind, Vector2 p, float angle)
        {
            var part = new TideRelic { Kind = kind, Position = p, Angle = angle };
            Relics.Add(part);
            if (kind != TideOptic.QuantumWormholePair) return;
            part.Partner = Relics.Count;
            Relics.Add(new TideRelic { Kind = kind, Position = new Vector2(8, 0), Angle = 180, Partner = Relics.Count - 1 });
        }

        public void MoveRelic(int slot, Vector2 p)
        {
            if ((uint)slot >= Relics.Count) return;
            Relics[slot].Position = new Vector2(Mathf.Clamp(p.x,-13,13), Mathf.Clamp(p.y,-7.3f,7.3f));
        }

        public void RotateRelic(int slot, float delta)
        {
            if ((uint)slot < Relics.Count) Relics[slot].Angle = Mathf.Repeat(Relics[slot].Angle + delta, 360);
        }

        void Fixtures()
        {
            Surfaces.Clear();
            for (int i = 0; i < Relics.Count; i++)
            {
                var r = Relics[i];
                bool mirror = r.Kind == TideOptic.SpinningBeaconMirror || r.Kind == TideOptic.ConcaveCannonMirror;
                var s = TideSurface.Face(r.Kind, i, r.Position, ShadowSpatialGridTracer.Unit(r.Angle), .82f, mirror);
                s.Pair = r.Partner; Surfaces.Add(s);
            }
            Surfaces.Add(TideSurface.Face(TideOptic.Pillar, -1, new Vector2(2.4f,-2.4f), Vector2.up, .8f, true));
            Surfaces.Add(TideSurface.Face(TideOptic.Pillar, -1, new Vector2(-3.4f,2.5f), Vector2.right, .82f, true));
            Surfaces.Add(TideSurface.Disc(TideOptic.CorePort, -1, Vector2.zero, .42f));
            for (int i = 0; i < Anomalies.Count; i++)
            {
                var a = Anomalies[i];
                switch (a.Kind)
                {
                    case AnomalyKind.SilverShieldGuard:
                        Surfaces.Add(TideSurface.Face(TideOptic.SilverShieldMirror, i,
                            a.Position + a.FacingDir * .51f, a.FacingDir, .74f, true));
                        break;
                    case AnomalyKind.GravityDevourer:
                        Surfaces.Add(TideSurface.Disc(TideOptic.GravityField, i, a.Position, 1.12f));
                        continue;
                    case AnomalyKind.SpectralPhaseGhost:
                        Surfaces.Add(TideSurface.Disc(TideOptic.PhaseBody, i, a.Position, .54f, a.PhaseColor));
                        continue;
                    case AnomalyKind.StatueGargoyle:
                        if (a.IsPetrified)
                        {
                            Surfaces.Add(TideSurface.Face(TideOptic.PetrifiedGargoyleMirror, i, a.Position, a.CrystalNormal, .59f, true));
                            continue;
                        }
                        break;
                }
                Surfaces.Add(TideSurface.Disc(TideOptic.AnomalyBody, i, a.Position, .46f));
            }
        }

        /// <summary>暂停时也可重建光路预览；预览不推进任何伤害或计时器。</summary>
        public void Preview(IReadOnlyList<TideRay> sources)
        {
            Fixtures(); Tracer.Trace(Surfaces, sources);
            Visibility.Solve(Surfaces, Tracer.Segments, Pulses);
        }

        public void Step(IReadOnlyList<TideRay> sources, float dt)
        {
            for (int i = Bursts.Count - 1; i >= 0; i--)
            {
                var b = Bursts[i]; b.Age += dt;
                if (b.Age > .6f) Bursts.RemoveAt(i); else Bursts[i] = b;
            }
            for (int i = Pulses.Count - 1; i >= 0; i--)
            {
                var p = Pulses[i]; p.Radius += dt * 4;
                if (p.Radius > 4.5f) Pulses.RemoveAt(i); else Pulses[i] = p;
            }
            foreach (var r in Relics)
            {
                if (r.Kind == TideOptic.SpinningBeaconMirror) r.Angle = Mathf.Repeat(r.Angle + 28 * dt, 360);
                if (r.Kind != TideOptic.PulseCapacitorTower) continue;
                r.PulseClock += dt;
                if (r.PulseClock < 3) continue;
                r.PulseClock %= 3;
                if (r.Charge <= .001f) continue;
                Pulses.Add(new TidePulse { Center = r.Position, Energy = Mathf.Min(4, r.Charge * 4) });
                r.Charge = 0;
            }
            Preview(sources);
            foreach (var a in Anomalies) { a.bodyEnergy = a.exposure = a.gravity = 0; a.incident = Vector2.zero; }
            foreach (var b in Tracer.Segments)
            {
                if (b.Surface < 0) continue;
                var s = Surfaces[b.Surface];
                float e = b.Ray.Energy;
                switch (s.Kind)
                {
                    case TideOptic.CorePort:
                        float transfer = b.Ray.IsRechargeBeam ? 4 : -1.4f;
                        Shield = Mathf.Clamp(Shield + dt * e * transfer, 0, MaxCoreShield);
                        break;
                    case TideOptic.PulseCapacitorTower: Relics[s.Owner].Charge += e * dt; break;
                    case TideOptic.GravityField: Anomalies[s.Owner].gravity += b.GravityDeposit; break;
                    case TideOptic.PetrifiedGargoyleMirror:
                    case TideOptic.PhaseBody:
                    case TideOptic.AnomalyBody:
                        var a = Anomalies[s.Owner];
                        if (a.Kind == AnomalyKind.SilverShieldGuard && Vector2.Dot(b.Ray.Direction, a.FacingDir) < -.28f) break;
                        a.bodyEnergy += e * (b.Ray.Scorch || (s.Kind == TideOptic.PhaseBody && b.Ray.Reveal) ? 1.6f : 1);
                        a.exposure += e; a.incident = b.Ray.Direction;
                        break;
                }
            }
            for (int i = Anomalies.Count - 1; i >= 0; i--)
            {
                var a = Anomalies[i];
                Resolve(a, dt);
                if (a.Health > 0) continue;
                Score += a.Kind == AnomalyKind.StatueGargoyle ? 160 : 120;
                Kills++; Bursts.Add(new TideBurst { Position = a.Position }); Anomalies.RemoveAt(i);
            }
        }

        /// <summary>石像鬼以直接辐照冻结，盾卫仅结算弱点入射，幽灵仅结算上游精确光谱命中。</summary>
        void Resolve(TideAnomaly a, float dt)
        {
            float pressure = 0;
            foreach (var wave in Pulses) pressure += wave.Intensity(a.Position) * wave.Energy;
            if (a.Kind == AnomalyKind.StatueGargoyle)
            {
                foreach (var c in Visibility.Corridors)
                {
                    float direct = c.Intensity(a.Position);
                    if (direct < .43f) continue;
                    if (a.incident == Vector2.zero) a.incident = c.Direction;
                    a.exposure = Mathf.Max(a.exposure, direct * c.Energy);
                }
                if (a.exposure > 0 || pressure > 0)
                {
                    if (!a.IsPetrified)
                    {
                        Vector2 facing = a.incident == Vector2.zero ? a.FacingDir : -a.incident;
                        a.CrystalNormal = ShadowSpatialGridTracer.Rotate(facing, 28);
                    }
                    a.IsPetrified = true; a.DarkTime = 0;
                    if (a.exposure >= 1.1f) a.Focus += dt * a.exposure;
                    if (a.Focus >= .385f) a.Health = 0;
                    a.Health -= pressure * dt * 3;
                }
                else if ((a.DarkTime += dt) > 1.2f) a.IsPetrified = false;
            }
            else if (a.Kind == AnomalyKind.GravityDevourer)
            {
                a.Overload += dt * (a.gravity + pressure);
                if (a.Overload >= a.OverloadThreshold) a.Health = 0;
            }
            else
            {
                a.Manifest = a.bodyEnergy > 0;
                a.Health -= dt * a.bodyEnergy * 6;
                if (a.Kind == AnomalyKind.SilverShieldGuard)
                    foreach (var wave in Pulses)
                        if (Vector2.Dot(wave.Center - a.Position, a.FacingDir) < 0)
                            a.Health -= dt * wave.Intensity(a.Position) * wave.Energy * 3;
            }
            if (a.IsPetrified || a.Health <= 0) return;
            float speed = a.Kind == AnomalyKind.StatueGargoyle ?
                (Visibility.IsPointIlluminated(a.Position) ? .16f : .8f) : a.Kind == AnomalyKind.SilverShieldGuard ? .055f : .09f;
            a.Position = Vector2.MoveTowards(a.Position, Vector2.zero, speed * dt);
            if (a.Position.sqrMagnitude > .01f) a.FacingDir = -a.Position.normalized;
            if (a.Position.sqrMagnitude < .7f * .7f) Shield = Mathf.Max(0, Shield - dt * 8);
        }
    }
}
