// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using Lumina.LevelsUI.FlagshipModes;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>主菜单与设置。动态实时光学台动画、星级收集总览、快捷设置与章节选择。</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuUI : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform home, settings;
        private FlagshipDeckUI flagshipDeck;
        private LevelSelectUI select;
        private TrialMapUI trials;
        private VoyageMapUI voyages;
        private Text voyageProgress, galaxyStage;
        private RectTransform prism, galaxy;
        private GameFlowManager flow;
        private Text playTitle;
        private Text playSubtitle;
        private Text progress, starSummary;
        private Text trialProgress;
        private RectTransform progressFill;
        private readonly InputAdapter keys = new InputAdapter();

        private void OnEnable()
        {
            if (!canvas) return;
            canvas.gameObject.SetActive(true);
            if (home.gameObject.activeSelf) ShowHome();
            else if (voyages != null && voyages.Visible) voyages.Show();
            else if (trials != null && trials.Visible) trials.Show();
            else ShowSelection();
        }
        private void OnDisable()
        {
            CloseSettings();
            if (canvas) canvas.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            if (canvas) Remove(canvas.gameObject);
        }

        private void Start()
        {
            flow = GameFlowManager.Instance;
            canvas = CreateCanvas(transform, "Main menu canvas");
            AstralGraphic.Sky(canvas);
            var frame = Frame(canvas);
            home = Rect(frame, "Home", 0, 0, 1920, 1080);
            prism = Rect(home,"Prism field",0,0,1920,1080);
            AstralGraphic.Draw(prism, "Optical path diagram", Motif.Prism, 0, 0, 1920, 1080, White);
            galaxy = Rect(home,"Living system",739,158,1110,724);
            VoyageMapUI.Decorate(galaxy,flow.Save);
            var lens = GlassPanel(home,"星系复苏",966,940,620,74,Surface,Line);
            Clickable(lens, () => ShowVoyages(true));
            AstralGraphic.Draw(lens,"Orbit",Motif.Orbit,23,15,44,44,Gold);
            Label(lens,"星系复苏",85,0,153,74,25,White,TextAnchor.MiddleLeft,true);
            galaxyStage = Label(lens,"",233,0,304,74,21,Cyan,TextAnchor.MiddleRight,true);
            AstralGraphic.Draw(lens,"Visit",Motif.Forward,558,22,30,30,Gold);

            AstralGraphic.Draw(home, "Observatory", Motif.Compass, 94, 49, 42, 42, Gold);
            Label(home, "星 穹 天 文 台", 152, 43, 270, 52, 21, Gold, TextAnchor.MiddleLeft, true);
            Tool(home, "关卡选择", "关卡选择", Motif.Chapters, 1398, 40, 170, 58, ShowSelection, true);
            Tool(home, "设置", "设置", Motif.Settings, 1576, 40, 130, 58, OpenSettings, true);
            Tool(home, "退出", "退出", Motif.Exit, 1714, 40, 130, 58, Application.Quit, true);

            Label(home, "光 迹 解 谜", 131, 151, 628, 174, 117, White, TextAnchor.MiddleLeft, true, true);
            Box(home, "Title rule", 144, 346, 68, 1, Gold, false);
            Label(home, "L U M I N A   R E F L E C T    2 D", 233, 320, 466, 50, 22, Gold, TextAnchor.MiddleLeft, true);

            var launch = Box(home, "开始游戏", 140, 396, 544, 88, White);
            Clickable(launch, flow.ContinueGame, true);
            AstralGraphic.Draw(launch, "Launch", Motif.Play, 28, 28, 32, 32, Ink);
            playTitle = Label(launch, "基础模式", 80, 0, 215, 88, 32, Ink, TextAnchor.MiddleLeft, true);
            playSubtitle = Label(launch, "", 251, 0, 261, 88, 20, new Color32(75,55,34,255), TextAnchor.MiddleRight);

            var trial = Box(home, "星穹试炼", 140, 502, 544, 78, White);
            Clickable(trial, ShowTrialMap);
            AstralGraphic.Draw(trial, "Trial seal", Motif.Laurel, 22, 17, 44, 44, Gold);
            Label(trial, "星穹试炼", 82, 0, 195, 78, 30, White, TextAnchor.MiddleLeft, true);
            trialProgress = Label(trial, "", 246, 0, 223, 78, 20, Gold, TextAnchor.MiddleRight);
            AstralGraphic.Draw(trial, "To atlas", Motif.Forward, 490, 26, 26, 26, Gold);
            var expedition = Box(home,"星穹远征",140,594,544,78,White);
            Clickable(expedition, () => ShowVoyages(false));
            AstralGraphic.Draw(expedition,"Orbit",Motif.Orbit,22,17,44,44,Cyan);
            Label(expedition,"星穹远征",82,0,195,78,30,White,TextAnchor.MiddleLeft,true);
            voyageProgress = Label(expedition,"",246,0,223,78,20,Cyan,TextAnchor.MiddleRight);
            AstralGraphic.Draw(expedition,"Visit",Motif.Forward,490,26,26,26,Cyan);
            Entry("新手训练营", $"{flow.Save.LessonsCompleted} / {TutorialAcademyCatalog.Count} 课", Motif.Book, 678,
                () => settings=ModePanels.Lessons(canvas,flow,CloseSettings));
            Entry("无尽挑战",flow.EndlessSeed==0 ? "八类谜题" : $"已过 {flow.EndlessStreak} 轮",Motif.Infinity,748,
                () => settings=ModePanels.Endless(canvas,flow,CloseSettings));
            Entry("关卡编辑器", "蓝图创作", Motif.Build, 816, flow.OpenEditor);
            Entry("算法实验室", $"{AlgorithmLabController.ExperimentCount} 项实验", Motif.Lab, 884, flow.OpenLab);

            progress = Label(home, "", 144, 965, 290, 44, 19, Muted);
            starSummary = Label(home, "", 440, 965, 238, 44, 20, Gold, TextAnchor.MiddleRight, true);
            var track = Box(home, "Progress track", 144, 1019, 534, 3, Line, false);
            progressFill = Box(track, "Progress fill", 0, 0, 0, 3, Gold, false);
            flagshipDeck = new FlagshipDeckUI(home, OpenFlagshipPicker);

            if (!TryGetComponent(out select)) select = gameObject.AddComponent<LevelSelectUI>();
            select.Build(frame, flow, ShowHome);
            if (flow.StartInVoyageMap) ShowVoyages(false);
            else if (flow.StartInTrialMap) ShowTrialMap();
            else if (flow.StartInLevelSelect) ShowSelection();
            else
            {
                ShowHome();
                if (flow.StartInPractice) settings=flow.Learning
                    ? ModePanels.Lessons(canvas,flow,CloseSettings)
                    : ModePanels.Endless(canvas,flow,CloseSettings);
            }
        }

        private void Entry(string title, string detail, Motif icon, float y, UnityEngine.Events.UnityAction click)
        {
            var row = Box(home, title, 140, y, 544, 66, White);
            Clickable(row, click, false, true);
            AstralGraphic.Draw(row, "Emblem", icon, 26, 15, 36, 36, Gold);
            Label(row, title, 82, 0, 226, 66, 28, White, TextAnchor.MiddleLeft, true);
            Label(row, detail, 313, 0, 156, 66, 19, Muted, TextAnchor.MiddleRight);
            AstralGraphic.Draw(row, "Arrow", Motif.Forward, 490, 20, 26, 26, Muted);
            Box(row, "Rule", 18, 65, 508, 1, new Color(.56f, .72f, .95f, .2f), false);
        }

        private void ShowHome()
        {
            flagshipDeck.Refresh(flow.Save);
            select.Hide();
            trials?.Hide();
            voyages?.Hide();
            int restored=VoyageMapUI.Restored(flow.Save);
            int count=0;
            for(int i=1;i<=VoyageCatalog.Count;i++) if(flow.Save.VoyageStars(i)>0) count++;
            voyageProgress.text=$"远征航线    {count} / {VoyageCatalog.Count}";
            galaxyStage.text=restored==26 ? "星位全部点亮    26 / 26" : $"{VoyageMapUI.StageName(restored)}    {restored} / 26";
            prism.gameObject.SetActive(restored==0);
            galaxy.gameObject.SetActive(restored>0);
            home.gameObject.SetActive(true);
            int cleared = 0;
            for (int i = 1; i <= TrialCatalog.Count; i++)
                if (flow.Save.TrialStars(i) > 0) cleared++;
            trialProgress.text = $"试炼星图    {cleared} / {TrialCatalog.Count}";
            int done = 0, totalStars = 0;
            for (int n = 1; n <= LevelCatalog.Count; n++)
            {
                int s = flow.Save.GetStars(n);
                if (s > 0) done++;
                totalStars += s;
            }
            progress.text = "基础模式    " + done.ToString("00") + " / " + LevelCatalog.Count;
            starSummary.text = "★ " + totalStars.ToString("00") + " / " + (LevelCatalog.Count * 3);
            progressFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 534f * done / LevelCatalog.Count);
            int id = flow.Save.ResumeLevel;
            playTitle.text = "基础模式";
            var resume=flow.Save.ResumeRift ? CampaignLayout.Rift(id) : LevelCatalog.Read(id);
            string action = flow.Save.GetStars(id)>0 ? "重玩" : flow.Save.HasProgress ? "继续" : "开始";
            playSubtitle.text = $"{action}  {id:00}   {resume.title}";
        }

        private void ShowSelection()
        {
            home.gameObject.SetActive(false);
            select.Show();
        }

        private void ShowVoyages(bool observatory)
        {
            home.gameObject.SetActive(false);
            select.Hide();
            trials?.Hide();
            if (voyages==null) voyages=new VoyageMapUI(Frame(canvas),flow,ShowHome);
            if (observatory) voyages.ShowObservatory();
            else voyages.Show();
        }

        private void ShowTrialMap()
        {
            home.gameObject.SetActive(false);
            select.Hide();
            if (trials == null) trials = new TrialMapUI(Frame(canvas), flow, ShowHome);
            trials.Show();
        }

        private void Update()
        {
            if (!canvas || !keys.ReadFrame().Escape) return;
            if (settings) CloseSettings();
            else if (!home.gameObject.activeSelf) ShowHome();
        }

        private void CloseSettings()
        {
            if (settings) Remove(settings.parent.gameObject);
            settings = null;
        }

        private void OpenFlagshipPicker(PlayModeKind mode)
        {
            CloseSettings();
            settings = FlagshipDeckUI.OpenPicker(canvas, flow, mode, CloseSettings);
        }

        private void OpenSettings()
        {
            if (settings) return;
            settings = Modal(canvas, "Settings", 824, 696);
            var panel = settings;
            Label(panel, "系统设置", 48, 24, 500, 76, 44, White, TextAnchor.MiddleLeft, true, true);
            Label(panel, "主音量", 50, 118, 205, 58, 25, White);
            var percent = Label(panel, "", 668, 118, 104, 58, 25, Gold, TextAnchor.MiddleRight, true);
            var sliderRoot = Rect(panel, "Volume", 274, 118, 371, 60);
            sliderRoot.gameObject.AddComponent<Image>().color = Color.clear;
            var track = Box(sliderRoot, "Track", 0, 25, 371, 10, Line, false);
            var fill = Box(track, "Volume fill", 0, 0, 0, 0, Gold, false);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handleArea = Rect(sliderRoot, "Handle travel", 0, 12, 371, 36);
            var handle = Box(handleArea, "Handle", 0, 0, 18, 0, White);
            handle.pivot = Vector2.one * .5f;
            var slider = sliderRoot.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            slider.value = flow.Save.Volume;
            percent.text = Mathf.RoundToInt(slider.value * 100) + "%";
            slider.onValueChanged.AddListener(value => {
                flow.Save.Volume = value;
                percent.text = Mathf.RoundToInt(value * 100) + "%";
            });
            Box(panel, "Divider0", 50, 192, 724, 2, Line, false);
            Label(panel, "背景音乐", 50, 206, 391, 50, 25, White);
            Label(panel, "关闭音乐后仍保留操作音效。", 50, 256, 520, 38, 19, Muted);
            Button bgm = null;
            bgm = ActionButton(panel, EnabledCaption(flow.Save.BgmEnabled), 602, 218, 170, 56, () => {
                flow.Save.BgmEnabled = !flow.Save.BgmEnabled;
                ReplaceCaption(bgm, EnabledCaption(flow.Save.BgmEnabled));
            });
            Box(panel, "Divider", 50, 312, 724, 2, Line, false);
            Label(panel, "角度吸附", 50, 326, 391, 50, 25, White);
            Label(panel, "开启后每 5° 吸附一次，按住 Shift 可精调至 0.5°。", 50, 376, 520, 38, 19, Muted);
            Button snap = null;
            snap = ActionButton(panel, EnabledCaption(flow.Save.SnapEnabled), 602, 338, 170, 56, () => {
                flow.Save.SnapEnabled = !flow.Save.SnapEnabled;
                ReplaceCaption(snap, EnabledCaption(flow.Save.SnapEnabled));
            });
            Box(panel, "Divider2", 50, 432, 724, 2, Line, false);
            Label(panel, "性能遥测", 50, 446, 391, 50, 25, White);
            Label(panel, "在关卡顶部显示光路计算耗时和缓存命中率。", 50, 496, 535, 38, 19, Muted);
            Button telemetry = null;
            telemetry = ActionButton(panel, EnabledCaption(flow.Save.TelemetryEnabled), 602, 458, 170, 56, () => {
                flow.Save.TelemetryEnabled = !flow.Save.TelemetryEnabled;
                ReplaceCaption(telemetry, EnabledCaption(flow.Save.TelemetryEnabled));
            });
            ActionButton(panel, "完成", 600, 598, 172, 64, CloseSettings, true);
        }

        private static string EnabledCaption(bool value) => value ? "已开启" : "已关闭";
    }

}
