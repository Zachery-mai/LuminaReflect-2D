// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using Lumina.OpticsCore;
using Lumina.OpticsCore.ShadowTide;
using UnityEngine;

namespace Lumina.GameplayLogic.ShadowTide
{
    /// <summary>固定种子的战役状态机；只有战场真实清空才允许发奖、装配或进入无尽波次。</summary>
    public sealed class ShadowTideCampaign
    {
        public readonly ShadowTideBattlefield Field = new ShadowTideBattlefield();
        public readonly TideOptic[] Choices = new TideOptic[3];
        public readonly List<TideRay> Sources = new List<TideRay>(3);
        readonly System.Random random = new System.Random(202604);
        public event Action<int,int,int> Cleared;
        public int Wave { get; private set; } = 1;
        public int Archetype { get; private set; }
        public float Aim { get; private set; }
        public float Time { get; private set; }
        public bool ManualAim { get; private set; }
        public bool Choosing { get; private set; }
        public bool Victory { get; private set; }
        public bool Defeated => Field.Shield <= 0;
        public int Stars => Field.Shield >= 70 ? 3 : Field.Shield >= 35 ? 2 : 1;

        /// <summary>优先提示本波新引入的存活异象，同类中关注最接近母核的一只。</summary>
        public TideAnomaly GuideThreat()
        {
            TideAnomaly best=null;
            int bestRank=-1;
            foreach (var a in Field.Anomalies)
            {
                int rank=a.Kind==AnomalyKind.GravityDevourer?3:a.Kind==AnomalyKind.SpectralPhaseGhost?2:
                    a.Kind==AnomalyKind.SilverShieldGuard?1:0;
                if (rank>bestRank || (rank==bestRank && a.Position.sqrMagnitude<best.Position.sqrMagnitude))
                { best=a; bestRank=rank; }
            }
            return best;
        }

        /// <summary>预览波间候选的实际部署位置，或为已选器件给出可接收母核光束的建议位姿。</summary>
        public void GuidePose(int selected,int choice,out Vector2 p,out float angle)
        {
            if (Choosing)
            {
                DraftPose(Choices[Mathf.Clamp(choice,0,2)],out p,out angle);
                return;
            }
            var relic=Field.Relics[Mathf.Clamp(selected,0,Field.Relics.Count-1)];
            var threat=GuideThreat();
            Vector2 target=threat!=null?threat.Position:Vector2.right*5;
            Vector2 radial=target.sqrMagnitude>.01f?target.normalized:Vector2.right;
            float radius=Mathf.Clamp(target.magnitude*.5f,1.2f,2.8f);
            p=radial*radius;
            Vector2 normal=-radial;
            if (relic.Kind==TideOptic.SpinningBeaconMirror || relic.Kind==TideOptic.ConcaveCannonMirror ||
                relic.Kind==TideOptic.HalfSilveredSplitter)
            {
                if (threat!=null && threat.Kind==AnomalyKind.SilverShieldGuard)
                    p=target+radial*.45f;
                p+=Vector2.Perpendicular(radial)*1.6f;
                p=new Vector2(Mathf.Clamp(p.x,-13,13),Mathf.Clamp(p.y,-7.3f,7.3f));
                // 入射和出射单位方向之差平行于镜面法线。
                normal=((target-p).normalized-p.normalized).normalized;
            }
            else if (relic.Kind==TideOptic.NewtonDispersionPrism && threat!=null &&
                     threat.Kind==AnomalyKind.SpectralPhaseGhost && target.magnitude>radius)
            {
                // 红、蓝分支相对入射束偏转 ±18°。由正弦定理反求母核到棱镜的方位。
                float split=threat.PhaseColor==LaserColor.Red?-18:threat.PhaseColor==LaserColor.Blue?18:0;
                float correction=Mathf.Asin(radius/target.magnitude*Mathf.Sin(split*Mathf.Deg2Rad))*Mathf.Rad2Deg;
                p=ShadowSpatialGridTracer.Rotate(radial,correction-split)*radius;
                normal=-p.normalized;
            }
            else if (relic.Kind==TideOptic.QuantumWormholePair)
            {
                bool outlet=relic.Partner<selected;
                p=outlet?target+radial*1.2f:ShadowSpatialGridTracer.Rotate(radial,32)*radius;
                p=new Vector2(Mathf.Clamp(p.x,-13,13),Mathf.Clamp(p.y,-7.3f,7.3f));
                normal=outlet?(target-p).normalized:-p.normalized;
            }
            angle=Mathf.Atan2(normal.y,normal.x)*Mathf.Rad2Deg;
        }

        public ShadowTideCampaign(int archetype)
        {
            Archetype = Mathf.Clamp(archetype, 1, 3);
            Field.Place(TideOptic.SpinningBeaconMirror, new Vector2(7,-2.8f), 142);
            Field.Place(TideOptic.NewtonDispersionPrism, new Vector2(-2.3f,0), 0);
            Formation(); Refresh();
        }

        /// <summary>首关演示石化；随后分别引入盾后传送、光谱匹配与引力过载的射线交汇区。</summary>
        void Formation()
        {
            Field.Spawn(AnomalyKind.StatueGargoyle, new Vector2(5.15f,0));
            if (Wave == 1) Field.Spawn(AnomalyKind.StatueGargoyle, new Vector2(3.7f,4.2f));
            if (Wave >= 2) Field.Spawn(AnomalyKind.SilverShieldGuard, new Vector2(5.8f,0));
            if (Wave >= 3)
            {
                int channel = (Wave - 3) % 3;
                Vector2 fan = ShadowSpatialGridTracer.Rotate(Vector2.left, (channel - 1) * 18);
                Field.Spawn(AnomalyKind.SpectralPhaseGhost, new Vector2(-2.3f,0) + fan * 3.4f, (LaserColor)(1 << channel));
            }
            if (Wave >= 4)
                Field.Spawn(AnomalyKind.GravityDevourer, new Vector2(-1.2f,5.7f)).OverloadThreshold += Mathf.Min(.7f, Wave * .012f);
            int extra = Mathf.Min(10, Wave / 2);
            for (int i = 0; i < extra; i++)
            {
                float angle = 40 + (i * 41 + random.Next(18)) % 248;
                Vector2 p = ShadowSpatialGridTracer.Unit(angle) * (5.1f + .13f * random.Next(9));
                var a = Field.Spawn(i % 3 == 1 ? AnomalyKind.GravityDevourer : AnomalyKind.StatueGargoyle, p);
                if (Wave > 12) a.OverloadThreshold += .025f * (Wave - 12);
            }
        }

        public void SetArchetype(int index)
        {
            Archetype = Mathf.Clamp(index,1,3); Refresh();
        }

        public void SetAim(Vector2 direction)
        {
            if (direction.sqrMagnitude < .01f) return;
            ManualAim = true; Aim = Mathf.Atan2(direction.y,direction.x) * Mathf.Rad2Deg; Refresh();
        }

        public void ResumeCruise() { ManualAim = false; }

        void Emit()
        {
            Sources.Clear();
            void Beam(float offset, LaserColor c, float energy)
            {
                Vector2 d = ShadowSpatialGridTracer.Unit(Aim + offset);
                Sources.Add(new TideRay(d * .46f, d, c, energy));
            }
            if (Archetype == 1) { Beam(0,LaserColor.White,1.55f); Beam(180,LaserColor.White,.85f); }
            else if (Archetype == 2)
            {
                float energy = 1.3f + .15f * Mathf.Cos(Time * 5);
                Beam(0,LaserColor.Cyan,energy); Beam(180,LaserColor.Red,energy);
            }
            else { Beam(0,LaserColor.Red,1.18f); Beam(120,LaserColor.Green,1.18f); Beam(240,LaserColor.Blue,1.18f); }
        }

        public void Refresh() { Emit(); Field.Preview(Sources); }

        public void Tick(float dt)
        {
            if (Choosing || Victory || Defeated || !(dt > 0)) return;
            Time += dt;
            if (!ManualAim) Aim = Mathf.Repeat(Aim + dt * (Archetype == 2 ? 18 : 12), 360);
            Emit(); Field.Step(Sources, dt);
            if (Field.Anomalies.Count != 0 || Defeated) return;
            Victory = Wave == 12;
            if (!Victory)
            {
                Choosing = true;
                // 首张是本轮可复现的战术补给；其余两张从剩余类型无放回抽取。
                Choices[0] = (TideOptic)((Wave + 7) % 12);
                for (int i = 1; i < Choices.Length; i++)
                {
                    TideOptic next;
                    do { next = (TideOptic)random.Next(12); } while (Array.IndexOf(Choices,next,0,i) >= 0);
                    Choices[i] = next;
                }
            }
            Cleared?.Invoke(Wave, Stars, Field.Score);
        }

        /// <summary>虫洞从内圈接光、于外圈朝内出射；其余元件依照交错角分布在战术轨道上。</summary>
        public void Choose(int slot)
        {
            if (!Choosing || (uint)slot >= 3) return;
            var kind = Choices[slot];
            DraftPose(kind,out var p,out float angle);
            Field.Place(kind, p, angle);
            Choosing = false; Next();
        }

        void DraftPose(TideOptic kind,out Vector2 p,out float angle)
        {
            angle=56+(Wave*47%105);
            p=ShadowSpatialGridTracer.Unit(angle)*(Wave%2==0?4.1f:5.9f);
            if (kind==TideOptic.QuantumWormholePair) { p=new Vector2(3,2); angle=213.69f; }
        }

        public void ContinueEndless()
        {
            if (!Victory) return;
            Victory = false; Next();
        }

        void Next() { Wave++; Formation(); Refresh(); }
    }
}
