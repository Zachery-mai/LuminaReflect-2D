// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>星穹试炼共用的右栏。读数和交互仅占据原三星目标所在的区域，不在光路上悬浮额外面板。</summary>
    public sealed partial class GameplayHUD
    {
        private RectTransform trialPanel;
        private Text trialValue, trialDetail;
        private Button fire;
        private int shownShots;
        private bool tipGiven, showedKey;
        private float nextTrialReadout;
        private LaserBeamRenderer beamView;

        private void BuildTrialControls()
        {
            if (trialPanel) Remove(trialPanel.gameObject);
            fire = null;
            shownShots = 0;
            tipGiven = showedKey = false;
            nextTrialReadout = 0;
            var rule = simulation.Challenge;
            bool blind = rule?.Rule == ChallengeRule.Blind;
            mathCaption.text = blind ? "原理视图已禁用" : "原理视图  Tab";
            mathCaption.GetComponentInParent<Button>().interactable = !blind;
            if (overlay && overlay.IsVisible && blind) overlay.SetVisible(false);
            ReplaceCaption(hintButton,rule == null ? "幽灵提示" : "思路提示");
            if (rule == null) return;
            beamView = GetComponent<LaserBeamRenderer>();
            int index = flow.CurrentSubIndex;
            var panel = trialPanel = GlassPanel(challenge.parent,"Trial instruments",24,590,356,250,
                new Color32(16,29,54,230),Line,false);
            var icon = blind ? Motif.Play : rule.Synchronized ? Motif.Pulse : flow.IsCore ? Motif.Orbit : Motif.Compass;
            AstralGraphic.Draw(panel,"Dial",icon,15,16,32,32,Gold);
            trialValue = Label(panel,"",56,9,289,43,21,White,TextAnchor.MiddleLeft,true);
            trialValue.resizeTextForBestFit = true;
            trialValue.resizeTextMinSize = 17;
            trialValue.resizeTextMaxSize = 21;
            trialDetail = Label(panel,"",15,54,326,41,18,Cyan,TextAnchor.MiddleLeft);
            trialDetail.resizeTextForBestFit = true;
            trialDetail.resizeTextMinSize = 16;
            trialDetail.resizeTextMaxSize = 18;
            if (blind)
            {
                trialDetail.enabled = false;
                fire = ActionButton(panel,"发射脉冲",14,56,328,48,()=>rule.Fire(),true,"发射脉冲    →");
                fire.GetComponentInChildren<Text>().fontSize = 20;
            }
            Box(panel,"Separator",15,115,326,1,Line,false);
            if (flow.Learning)
            {
                Label(panel,"试射练习",16,126,320,34,20,Gold,TextAnchor.MiddleLeft,true);
                SetParagraph(Label(panel,"",16,166,324,75,18,White,TextAnchor.UpperLeft),
                    "只计算调整镜面的步数。可以多次试射，转动镜面后会重新隐藏光路。");
                return;
            }
            Label(panel,"挑战星徽",16,124,136,38,19,Gold,TextAnchor.MiddleLeft,true);
            Label(panel,(flow.IsCore ? "本阶段 " : "") + "参考 " + loader.Current.parMoves + " 步",
                129,124,210,38,17,Muted,TextAnchor.MiddleRight);
            int collected = flow.Save.TrialBadges(index);
            for(int i=0;i<2;i++)
            {
                float y=163+i*38;
                bool earned=(collected & (1<<i))!=0;
                AstralGraphic.Draw(panel,"Medal",i==0?Motif.Laurel:Motif.Compass,13,y+5,24,24,earned?Gold:Muted);
                Label(panel,TrialCatalog.BadgeName(index,i),44,y,93,34,17,earned?Gold:White);
                var requirement = Label(panel,TrialCatalog.BadgeRule(index,i),135,y,205,34,16,Muted,TextAnchor.MiddleRight);
                requirement.resizeTextForBestFit=true;
                requirement.resizeTextMinSize=14;
                requirement.resizeTextMaxSize=16;
            }
        }

        private void UpdateTrialControls()
        {
            var rule = simulation.Challenge;
            if (!trialPanel || suspended) return;
            if (rule.Rule == ChallengeRule.Blind)
            {
                if (shownShots != rule.Shots)
                {
                    shownShots = rule.Shots;
                    if (rule.InFlight) beamView.PlayReplay(OpticalChallenge.ShotDuration);
                }
                fire.interactable = !rule.InFlight;
                ReplaceCaption(fire,rule.InFlight ? "脉冲传播中" : rule.Hidden ? "发射脉冲    →" : "再次发射    →");
            }
            if (rule.KeyActive && showedKey)
            {
                loader.Styler.ClearHint();
                showedKey=false;
                ApplyTeachingCard("星门已解锁","光学开关已激活，无需持续照射。现在将蓝光引向下方通道。",true);
            }
            if (Time.unscaledTime < nextTrialReadout) return;
            nextTrialReadout=Time.unscaledTime+.065f;
            switch (rule.Rule)
            {
                case ChallengeRule.Energy:
                    float delivered=simulation.Receivers[0].LastHitEnergy;
                    trialValue.text = $"入靶能量    {delivered * 100f:F1}%";
                    trialDetail.text = "每次反射保留 96% 的能量";
                    break;
                case ChallengeRule.Coupled:
                    trialValue.text = "双镜反向联动    1:1";
                    trialDetail.text = $"主镜  {rule.MasterAngle:F1}°      从镜  {rule.SlaveAngle:F1}°";
                    break;
                case ChallengeRule.Latch:
                    trialValue.text = rule.KeyActive ? "星门已解锁" : "星门封锁中";
                    trialDetail.text = rule.KeyActive ? "开关已激活，可移开蓝光" : "照亮上方开关后松手";
                    break;
                case ChallengeRule.Blind:
                    trialValue.text = (rule.Hidden ? "预测光路" : "试射记录") + "    ·    已发射 " + rule.Shots + " 次";
                    break;
                case ChallengeRule.Synchronize:
                    string Length(float distance) => distance > 0 ? distance.ToString("F2") : "—";
                    trialValue.text = $"上路 {Length(rule.PathA)}    下路 {Length(rule.PathB)}";
                    trialDetail.text = rule.BothHit ? $"光程差 {rule.Difference:F2}    ·    时差 {rule.Difference / OpticalChallenge.Speed * 1000:F0} ms" : "两路均命中后显示光程差";
                    trialDetail.color = rule.Aligned ? Emerald : rule.BothHit ? Amber : Cyan;
                    break;
                case ChallengeRule.Core:
                    trialValue.text = $"寂灭星核    {flow.TrialPhase} / {TrialCatalog.BossPhases}";
                    trialDetail.text = flow.TrialPhase < 4 ? "完成本阶段后进入下一阶段" : "最终阶段    ·    三色光合成白光";
                    break;
            }
        }

        /// <summary>第一次只提示推理方向，再次请求才显示虚影。锁存机关按当前状态选择真实中间姿态。</summary>
        private bool TrialHint()
        {
            var rule=simulation.Challenge;
            if (!tipGiven)
            {
                string[] clues = {
                    "光路越短，能量就越高吗？试着从接收器的另一侧入射，比较两条路线的反射次数。",
                    "先调节左下方的主镜，再移动左上镜、转动右上镜，让两束光在中间的缺口交叉。",
                    "先用左镜将蓝光反射到上方。照亮开关后松手，等星门打开，再转动左镜将蓝光引向下方。",
                    "从接收器倒推光路，找到墙上的缺口。要让光束转过直角，镜面应与入射光成 45°。",
                    "先让下路光束命中目标。上路两面镜子向右移动相同距离时，光程增加量是单面镜移动距离的两倍。",
                    "每个阶段都可单独重试。先从接收器倒推最后一个反射点，再调整前面的光路。"
                };
                ApplyTeachingCard("试炼提示",flow.Learning ? "转动左下镜，让青光向上照到第二面镜子，再让青光向右。两次转向均为直角。" : clues[flow.CurrentSubIndex-1],true);
                simulation.Rules.MarkHintUsed();
                tipGiven=true;
                ReplaceCaption(hintButton,"幽灵提示");
                return true;
            }
            if (rule.Rule != ChallengeRule.Latch || rule.KeyActive) return false;
            foreach (var optic in simulation.Optics)
            {
                if (optic.OpticId != TrialCatalog.KeyMirrorId) continue;
                loader.Styler.ShowHint(optic,TrialCatalog.KeyPose);
                showedKey=true;
                simulation.Select(optic);
                ApplyTeachingCard("封印提示","将左镜对准虚线，松手后等星门打开，再调整通往密室的光路。",true);
                return true;
            }
            return false;
        }
    }
}
