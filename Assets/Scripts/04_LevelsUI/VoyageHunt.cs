// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>星砂是每次远征独立的可选目标。只读真实光段和关卡状态，通关后才写入存档。</summary>
    public sealed class VoyageHunt : IDisposable
    {
        private static readonly string[] Names = {
            "雾中拾光", "追逐双星", "守门回响", "双重奏", "两界共鸣", "蓝光寻迹", "精准开盾", "完美反击"
        };
        private static readonly string[] Trails = { "经典", "流萤", "双星", "彗尾", "星雨" };
        private readonly int index;
        private readonly LaserSimulationManager sim;
        private readonly ProceduralAudioManager audio;
        private readonly StardustField field;
        private readonly VoyageTrail trail;
        private readonly Vector2[] points;
        private readonly LaserColor[] beams;
        private readonly Color[] tints;
        private const float Hold = .36f;
        private const float ChaseTime = 10;
        private float held, remaining, expired;
        public bool Visible { get; private set; }
        public bool Collected { get; private set; }
        public int Completed { get; private set; }
        private int copies;
        public float Charge => Collected ? 1 : held / Hold;
        public int Bonus => index > 6 ? 0 : (index == 2 || index == 4 ? 2 : 1);
        public static string TrailName(int id) => Trails[id];
        public static string Name(int id) => Names[id-1];

        /// <summary>以光线在镜面镀膜上的交点为原点，按反射方向 2θ 选取星砂中心。
        /// 两侧联动镜各偏转 50°，折叠关的蓝光须经过框内双镜和右下镜才能照到晶体。</summary>
        internal VoyageHunt(int index, LaserSimulationManager sim, int style)
        {
            this.index = index;
            this.sim = sim;
            var art = sim.GetComponent<ProceduralSpriteFactory>();
            audio = sim.GetComponent<ProceduralAudioManager>();
            if (style > 0) trail = new VoyageTrail(art, style);
            switch (index)
            {
                case 1:
                    points = new[] { new Vector2(-1.86f,-2.39f) };
                    beams = new[] { LaserColor.Cyan };
                    break;
                case 2:
                    points = new[] { new Vector2(-.9f,-2.4f), new Vector2(3.25f,3.06f) };
                    beams = new[] { LaserColor.Cyan, LaserColor.Cyan };
                    break;
                case 3:
                    points = new[] { new Vector2(-5.71f,2.83f) };
                    beams = new[] { LaserColor.Red };
                    break;
                case 4:
                    points = new[] { new Vector2(-2.45f,2.68f), new Vector2(3.54f,2.62f) };
                    beams = new[] { LaserColor.Cyan, LaserColor.Magenta };
                    break;
                case 5:
                    points = new[] { new Vector2(-2.18f,.82f), new Vector2(2.18f,.82f) };
                    beams = new[] { LaserColor.Cyan, LaserColor.Magenta };
                    break;
                case 6:
                    points = new[] { new Vector2(6.48f,1.81f) };
                    beams = new[] { LaserColor.Blue };
                    break;
                default:
                    return;
            }
            tints = Array.ConvertAll(beams, c => Color.Lerp(c.ToUnityColor(), Color.white, .24f));
            field = new StardustField(art);
            Visible = true;
        }

        /// <summary>检测世界标注矩形与可见晶体的外环是否相交。已收集或隐藏的晶体不占用标注区域。</summary>
        public bool OverlapsCrystal(Rect bounds)
        {
            if (!Visible || Collected) return false;
            for (int i = Completed; i < points.Length; i++)
            {
                Vector2 p = points[i];
                Vector2 nearest = new Vector2(Mathf.Clamp(p.x, bounds.xMin, bounds.xMax),
                                              Mathf.Clamp(p.y, bounds.yMin, bounds.yMax));
                if ((p-nearest).sqrMagnitude < .42f*.42f) return true;
            }
            return false;
        }

        /// <summary>回放时隐藏静态晶体和尾迹，以免在光束到达前泄露后半段光路。</summary>
        internal void ShowReplay(bool playing)
        {
            field?.SetVisible(!playing && Visible);
            trail?.SetVisible(!playing);
        }

        public void Toggle()
        {
            if (field == null || Collected) return;
            Visible = !Visible;
            field.SetVisible(Visible);
        }

        public string Instruction
        {
            get
            {
                if (Collected) return Bonus > 0 ? $"三星上限增加 {Bonus} 步。通关后保存星砂。" :
                    "本次挑战成功。通关后保存星砂。";
                switch (index)
                {
                    case 1: return "转动光源旁的镜子，用青光持续照亮菱形晶体。";
                    case 2:
                        if (remaining > 0) return $"还剩 {Mathf.CeilToInt(remaining)} 秒。用青光照亮右上方的晶体。";
                        return expired > 0 ? "时间到。重新照亮下方的晶体即可再试。" :
                            "先照亮下方的晶体，再在 10 秒内照亮右上方的晶体。";
                    case 3: return "让分身守住开关，再用红光照亮左上方的晶体。";
                    case 4:
                        if (copies > Completed) return "点「撤回一段」，回到对应的录制阶段，再照亮晶体。";
                        if (copies < Completed) return "左侧晶体已点亮。封存青色回响后，再照亮右侧晶体。";
                        return Completed == 0 ? "录制青色回响时，先用青光照亮左侧晶体。" :
                        "录制品红色回响时，用品红光照亮右侧晶体。";
                    case 5: return "切换到镜像联动，让两束光同时照亮同侧的晶体。";
                    case 6: return "让蓝光经过框内双镜，再用右下镜将光引向晶体。";
                    case 7: return "金色星芒亮起时开盾，穿过红环即可回充护盾。";
                    default: return "锁定核心，趁金色星芒亮起时反击，缩短下一轮蓄力。";
                }
            }
        }

        /// <summary>把晶体投影到真实有限光段，限制颜色与反射次数，避免延长线、未滤色白光和虫洞间隙误触发。</summary>
        private bool Illuminated(RayTraceResult result, int target)
        {
            foreach (var s in result.Segments)
            {
                if (s.Color != beams[target] || s.BounceIndex == 0) continue;
                if (index == 6 && (s.ParentSegmentId < 0 || result.Segments[s.ParentSegmentId].HitSurfaceId != 12)) continue;
                Vector2 d = s.EndPoint - s.StartPoint, v = points[target] - s.StartPoint;
                float t = Mathf.Clamp01(Vector2.Dot(v,d) / Mathf.Max(1e-7f,d.sqrMagnitude));
                if ((v - t*d).sqrMagnitude <= .31f*.31f) return true;
            }
            return false;
        }

        private bool Ready(VoyageMission mission, RayTraceResult result)
        {
            var echo = mission as VoyageEcho;
            if (index == 3 && (echo.Copies == 0 || !sim.IsSwitchActive(60))) return false;
            if (index == 4 && echo.Copies != Completed) return false;
            if (index == 5 && (!echo.Reversed || !Illuminated(result,1))) return false;
            if (index == 6 && (echo.Transforming || !result.HitSummaries.ContainsKey(20) ||
                !result.HitSummaries.ContainsKey(21))) return false;
            return Illuminated(result,Completed);
        }

        /// <summary>连续照射才充能。双星超时只重置支线，回响撤回和星图翻转不改变已经收集的星砂。</summary>
        internal void Tick(VoyageMission mission, RayTraceResult trace, float dt)
        {
            trail?.Refresh(trace,dt);
            if (mission is VoyageClimax last)
            {
                Collected = last.HasStardust;
                return;
            }
            if (!Collected)
            {
                if (index == 4) copies = ((VoyageEcho)mission).Copies;
                expired = Mathf.Max(0, expired-dt);
                if (index == 2 && Completed == 1 && (remaining -= dt) <= 0)
                {
                    Completed = 0;
                    held = 0;
                    expired = 2;
                }
                held = Ready(mission,trace) ? held+dt : 0;
                if (held >= Hold)
                {
                    held = 0;
                    Completed = index == 5 ? points.Length : Completed+1;
                    Collected = Completed == points.Length;
                    if (Collected) sim.Rules.ParMoves += Bonus;
                    else if (index == 2) remaining = ChaseTime;
                    audio?.Play(Collected ? LabSound.Charged : LabSound.SwitchOn);
                }
            }
            field.Refresh(dt,points,tints,Completed,Charge,index==5);
        }

        public void Dispose()
        {
            field?.Dispose();
            trail?.Dispose();
        }
    }
}
