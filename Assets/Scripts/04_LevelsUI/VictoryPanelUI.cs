// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>以结算时的快照显示成绩；关卡切换和重玩由上层回调处理。</summary>
    [DisallowMultipleComponent]
    public sealed class VictoryPanelUI : MonoBehaviour
    {
        private RectTransform panel;
        private RectTransform cinema, progress, hud;
        private Image shade;
        private Color dimColor;
        private LaserBeamRenderer beams;
        private Button pauseFilm;
        private Text hitCount, incidentAngle, reflectedAngle;
        private AstralGraphic diagram;
        private int lastCount, totalCount;
        public bool Watching => cinema && cinema.gameObject.activeSelf;
        public bool IsOpen => panel;

        public void Show(Canvas canvas, LevelData level, LevelClearStats stats, int reflections,
            Action advance, Action replay, Action chapters, bool hasNext = true, string nextCaption = null)
        {
            Hide();
            var flow = GameFlowManager.Instance;
            bool trial = flow.ActiveMode == PlayModeKind.Trial;
            bool badges = !flow.HasNextPhase && (trial || flow.ActiveMode == PlayModeKind.Campaign || flow.ActiveMode == PlayModeKind.Voyage);
            int index = trial ? flow.CurrentSubIndex : 0;
            beams = GetComponent<LaserBeamRenderer>();
            int par = level.parMoves;
            if (flow.IsCore)
            {
                stats = flow.Report;
                par = flow.ReportPar;
                reflections = stats.ReflectionCount;
                if (beams && !flow.HasNextPhase) beams.StarCorePhase = 5;
            }
            bool routes = flow.ActiveMode == PlayModeKind.Campaign && level.routes?.Length > 0 && flow.CompletedRoute.HasValue;
            bool voyage=flow.ActiveMode==PlayModeKind.Voyage;
            if (voyage || flow.Learning) par=flow.ReportPar;
            float rowOffset = routes ? 92 : voyage ? 66 : 0;
            bool milestone=badges && flow.FirstLight;
            float buttonsY = badges ? 638 + rowOffset + (milestone?56:0) : 526;
            panel = Modal(canvas, "Victory", 934, buttonsY + 134);
            string tag = level.id >= 1 && level.id <= LevelCatalog.Count
                ? "LEVEL " + level.id.ToString("00") + "  ·  " + level.chapter + "  ·  " + level.title
                : level.chapter + "  ·  " + level.title;
            Label(panel, tag, 64, 33, 806, 46, 23, Gold, TextAnchor.MiddleCenter, true);
            string headline = voyage ? (flow.CurrentSubIndex==VoyageCatalog.Count ? "星系守护者" : "航段完成") : flow.IsCore ? (flow.HasNextPhase ? "阶段完成" : "星核复苏") : "光路接通";
            bool endless=flow.ActiveMode==PlayModeKind.Endless;
            if (flow.Learning) headline="课程完成";
            else if (endless) headline=$"第 {level.id-299} 轮完成";
            else if (flow.ActiveMode==PlayModeKind.Editor) headline="试玩通过";
            Label(panel, headline, 64, 76, 806, 88, 60, White, TextAnchor.MiddleCenter, true, true);
            for (int i = 0; i < 3; i++)
            {
                float size = i == 1 ? 94 : 70;
                AstralGraphic.Draw(panel, "Award", AstralGraphic.Motif.Star,
                    467 + (i - 1) * 102 - size * .5f, i == 1 ? 170 : 192, size, size, i < stats.Stars ? Gold : Line);
            }
            Box(panel, "West rule", 64, 222, 218, 1, Line, false);
            Box(panel, "East rule", 652, 222, 218, 1, Line, false);
            string praise = stats.Stars == 3 ? "三星通关" : stats.Stars == 2 ? "二星通关" : "一星通关";
            if (routes)
            {
                var result = flow.CompletedRoute.Value;
                int found = CampaignRoute.CountFound(flow.Save.Discovered(level.id));
                string name = result.Index < 0 ? "自由光路" :
                    $"{(char)('A'+result.Index)} · {level.routes[result.Index].name}";
                praise = (flow.NewRoute ? "新发现    " : "") + name + $"     /     已收集  {found} / {level.routes.Length}";
                Label(panel,$"有效光程    {result.Length:F2}",64,492,392,42,22,Cyan,TextAnchor.MiddleCenter,true);
                Label(panel,$"最短    {flow.Save.Shortest(level.id):F2}",64,533,392,36,18,Muted,TextAnchor.MiddleCenter);
                Label(panel,$"入靶能量    {result.Energy:F3}",478,492,392,42,22,Gold,TextAnchor.MiddleCenter,true);
                Label(panel,$"最高    {flow.Save.Brightest(level.id):F3}",478,533,392,36,18,Muted,TextAnchor.MiddleCenter);
            }
            if (voyage)
            {
                praise=flow.CurrentSubIndex==VoyageCatalog.Count ? "三层装甲已击破    ·    决战胜利" :
                    $"远征 {flow.CurrentSubIndex:00}   ·   {level.title}    /    {(milestone?"下一航段已解锁":"已完成")}";
            }
            if (flow.Learning) praise=$"训练进度   {flow.Save.LessonsCompleted} / {TutorialAcademyCatalog.Count} 课";
            if (endless) praise=$"连胜 {flow.EndlessStreak} 轮    ·    本次 {flow.Save.RunStars} 星    ·    最高 {flow.Save.BestStreak} 轮";
            if ((flow.Learning || endless) && flow.CompletedRoute.HasValue)
            {
                int route=flow.CompletedRoute.Value.Index;
                praise+=(route<0 ? "    ·    自由光路" : $"    ·    路线 {(char)('A'+route)}");
            }
            if (flow.IsCore) praise = $"星核试炼    {flow.TrialPhase} / {TrialCatalog.BossPhases}    ·    累计成绩";
            if (trial && index == 1) praise = $"入靶能量    {GetComponent<LaserSimulationManager>().Receivers[0].LastHitEnergy * 100f:F1}%";
            if (trial && index == 5) praise = $"同步成功    ·    光程差  {GetComponent<LaserSimulationManager>().Challenge.Difference:F3}";
            Label(panel, praise, 64, 269, 806, 48, 26, Emerald, TextAnchor.MiddleCenter, true);
            int seconds = Mathf.FloorToInt(stats.ElapsedSeconds);
            Metric(64, "通关用时", (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"));
            Metric(340, "操作步数", stats.Moves + " / " + par);
            Metric(616, "反射次数", reflections.ToString());
            if (badges)
            {
                for (int i = 0; i < 2; i++)
                {
                    bool earned = (flow.EarnedBadges & (1 << i)) != 0;
                    bool fresh = (flow.NewBadges & (1 << i)) != 0;
                    var row = GlassPanel(panel,"星徽 " + i,64 + i * 414,510 + rowOffset,392,98,Surface,earned ? Gold : Line,false);
                    AstralGraphic.Draw(row,"Badge",i == 0 ? AstralGraphic.Motif.Laurel : AstralGraphic.Motif.Compass,
                        17,24,48,48,earned ? Gold : Muted);
                    Label(row,TrialCatalog.BadgeName(index,i),80,7,189,40,23,earned ? Gold : Muted,TextAnchor.MiddleLeft,true);
                    Label(row,TrialCatalog.BadgeRule(index,i),80,46,300,38,18,Muted);
                    Label(row,fresh ? "新获得" : earned ? "已达成" : "本次未获得",260,9,115,38,17,
                        earned ? Emerald : Muted,TextAnchor.MiddleRight);
                }
            }
            if (voyage)
            {
                int count=flow.Save.StardustCount;
                bool found=flow.Save.HasStardust(flow.CurrentSubIndex);
                string note=flow.NewStardust ? $"获得星砂   ·   {VoyageHunt.Name(flow.CurrentSubIndex)}" :
                    found ? "本航段星砂已收集" : "可重玩收集星砂   ·   "+VoyageHunt.Name(flow.CurrentSubIndex);
                if (flow.NewStardust && count%2==0)
                    note=$"获得星砂   ·   解锁「{VoyageHunt.TrailName(count/2)}」尾迹";
                var reward=GlassPanel(panel,"Stardust reward",64,498,806,57,new Color32(33,28,63,241),Line,false);
                AstralGraphic.Draw(reward,"Dust",AstralGraphic.Motif.Star,14,10,37,37,found ? Gold : Muted);
                Label(reward,note,65,0,546,57,22,found ? Gold : White,TextAnchor.MiddleLeft,true);
                Label(reward,$"星砂   {count} / 8",608,0,173,57,21,Violet,TextAnchor.MiddleRight,true);
            }
            if (milestone)
            {
                int count=VoyageMapUI.Restored(flow.Save);
                var stage=VoyageMapUI.StageName(count);
                string message=stage!=VoyageMapUI.StageName(count-1) ? "复苏新阶段   ·   "+stage : "点亮新星位";
                var strip=GlassPanel(panel,"Restoration",64,626+rowOffset,806,51,new Color32(17,41,63,220),Line,false);
                AstralGraphic.Draw(strip,"New star",AstralGraphic.Motif.Star,17,10,31,31,Gold);
                Label(strip,message,63,0,456,51,22,Gold,TextAnchor.MiddleLeft,true);
                Label(strip,$"星系复苏    {count} / 26",521,0,263,51,21,Cyan,TextAnchor.MiddleRight,true);
            }
            string primaryObjName = hasNext ? "下一关" : "返回选关";
            string primaryLabel = hasNext ? (nextCaption ?? "下一关  →") : "返回选关";
            if ((trial || voyage) && !hasNext) primaryLabel = "返回星图";
            ActionButton(panel, primaryObjName, 64, buttonsY, hasNext ? 234 : 308, 76,
                () => { if (hasNext) advance(); else chapters(); }, true, primaryLabel);
            Tool(panel, "光路回放", "光路回放", AstralGraphic.Motif.Play,hasNext ? 312 : 388,buttonsY,
                hasNext ? 198 : 235,76,StartReplay);
            Tool(panel, "重玩", flow.IsCore ? "重试本阶段" : "重玩", AstralGraphic.Motif.Reset,
                hasNext ? 524 : 639, buttonsY, hasNext ? 163 : 231, 76, () => replay());
            if (hasNext)
                Tool(panel, "返回选关", GetComponent<GameplayHUD>().Destination, AstralGraphic.Motif.Chapters, 701, buttonsY, 169, 76, () => chapters());
            hud = Frame(canvas);
            shade = panel.parent.GetComponent<Image>();
            dimColor = shade.color;
            cinema = Rect(panel.parent,"Star replay",0,0,1920,1080);
            cinema.anchorMin = cinema.anchorMax = cinema.pivot = Vector2.one * .5f;
            var banner = GlassPanel(cinema,"Playback",24,24,1452,80,Surface,Line,false);
            AstralGraphic.Draw(banner,"Star",AstralGraphic.Motif.Compass,22,17,46,46,Gold);
            Label(banner,"光路回放",90,0,175,80,28,Gold,TextAnchor.MiddleLeft,true);
            Label(banner,level.title,280,0,735,80,28,White,TextAnchor.MiddleLeft,true);
            Label(banner,"S T A R   T R A C E",1070,0,344,80,19,Muted,TextAnchor.MiddleRight);
            pauseFilm = ActionButton(cinema,"暂停回放",1492,24,158,80,()=> {
                beams.ReplayPaused = !beams.ReplayPaused;
                ReplaceCaption(pauseFilm,beams.ReplayPaused ? "继续" : "暂停");
            },false,"暂停");
            ActionButton(cinema,"结束回放",1666,24,230,80,EndReplay,false,"查看结算    →");
            // 即使星核结算显示累计成绩，单次回放也只使用这一阶段的反射数。
            totalCount = GetComponent<LaserSimulationManager>().LastResult?.Stats.ReflectionCount ?? 0;
            diagram = null;
            if (totalCount > 0)
            {
                var detail = GlassPanel(cinema,"Reflection details",1492,236,404,600,new Color32(9,17,36,217),Line,false);
                AstralGraphic.Draw(detail,"Lens",AstralGraphic.Motif.Angle,24,27,38,38,Gold);
                Label(detail,"反射追踪",78,12,180,64,26,White,TextAnchor.MiddleLeft,true);
                hitCount = Label(detail,"",228,12,150,64,24,Gold,TextAnchor.MiddleRight,true);
                Box(detail,"Top line",24,87,356,1,Line,false);
                diagram = AstralGraphic.Draw(detail,"Reflection",AstralGraphic.Motif.Reflection,52,103,300,300,White);
                Label(detail,"入射角",24,405,178,42,21,Cyan,TextAnchor.MiddleCenter);
                Label(detail,"反射角",202,405,178,42,21,Gold,TextAnchor.MiddleCenter);
                incidentAngle = Label(detail,"",24,445,178,55,32,White,TextAnchor.MiddleCenter,true);
                reflectedAngle = Label(detail,"",202,445,178,55,32,White,TextAnchor.MiddleCenter,true);
                Box(detail,"Bottom line",24,520,356,1,Line,false);
                Label(detail,"R = D − 2 ( D · N ) N",24,527,356,60,23,Muted,TextAnchor.MiddleCenter);
            }
            var track = Box(cinema,"Replay track",24,1016,1872,4,Line,false);
            progress = Box(track,"Replay progress",0,0,0,4,Gold,false);
            cinema.gameObject.SetActive(false);
            if (trial) StartReplay();
        }

        /// <summary>保持胜利模态与输入锁。隐藏面板和 HUD，按真实光路快照重放，跳过后直接回到同一份结算。</summary>
        private void StartReplay()
        {
            if (!beams || Watching) return;
            beams.PlayReplay(3.2f);
            if (!beams.IsReplaying) return;
            GetComponent<LevelLoader>()?.Voyage?.Hunt.ShowReplay(true);
            panel.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
            shade.color = Color.clear;
            cinema.gameObject.SetActive(true);
            ReplaceCaption(pauseFilm,"暂停");
            lastCount = -1;
            UpdateDiagram();
            progress.sizeDelta = new Vector2(0,4);
        }

        private void UpdateDiagram()
        {
            if (!diagram) return;
            int count=beams.ReplayReflections(out var hit,out var bounce);
            if (count==lastCount) return;
            lastCount=count;
            hitCount.text=$"{count:00} / {totalCount:00}";
            diagram.SetReflection(hit.Direction,bounce.Direction,hit.HitNormal);
            incidentAngle.text=count==0 ? "—" : $"{Vector2.Angle(-hit.Direction,hit.HitNormal):F1}°";
            reflectedAngle.text=count==0 ? "—" : $"{Vector2.Angle(bounce.Direction,hit.HitNormal):F1}°";
        }

        private void LateUpdate()
        {
            if (!Watching) return;
            if (!beams || !beams.IsReplaying) { EndReplay(); return; }
            progress.sizeDelta = new Vector2(1872 * beams.ReplayProgress,4);
            UpdateDiagram();
        }

        public void EndReplay()
        {
            if (!Watching) return;
            if (beams) beams.StopReplay();
            GetComponent<LevelLoader>()?.Voyage?.Hunt.ShowReplay(false);
            cinema.gameObject.SetActive(false);
            if (shade) shade.color = dimColor;
            if (hud) hud.gameObject.SetActive(true);
            if (panel) panel.gameObject.SetActive(true);
        }

        private void Metric(float x, string caption, string value)
        {
            var card = GlassPanel(panel, "Metric " + caption, x, 348, 254, 140, Card, new Color(Line.r, Line.g, Line.b, 0.55f), false);
            Label(card, caption, 12, 12, 230, 40, 21, Muted, TextAnchor.MiddleCenter);
            Label(card, value, 12, 55, 230, 62, 40, White, TextAnchor.MiddleCenter, true, true);
        }

        public void Hide()
        {
            EndReplay();
            if (panel) Remove(panel.parent.gameObject);
            panel = null;
            cinema = null;
        }
    }
}
