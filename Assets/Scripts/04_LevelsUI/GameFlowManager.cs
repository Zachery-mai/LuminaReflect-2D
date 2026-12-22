// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.LevelsUI.FlagshipModes;
using Lumina.LevelsUI.FluidCraft;
using Lumina.LevelsUI.KineticCity;
using Lumina.LevelsUI.Sanctuary3D;
using Lumina.LevelsUI.ShadowTide;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lumina.LevelsUI
{
    /// <summary>跨场景持有存档和选关意图；同一个 Gameplay 场景内直接热切换关卡。</summary>
    [DisallowMultipleComponent]
    public sealed class GameFlowManager : MonoBehaviour
    {
        public const string MainMenuScene="MainMenu", GameplayScene="Gameplay", LabScene="AlgorithmLab";
        private static GameFlowManager instance;
        public static GameFlowManager Instance
        {
            get
            {
                if (!instance) new GameObject("Game Flow").AddComponent<GameFlowManager>();
                return instance;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearInstance() => instance=null;
        public SaveSystem Save { get; private set; }
        public PlayModeKind ActiveMode { get; private set; } = PlayModeKind.Campaign;
        public int CurrentLevel { get; private set; } = 1;
        public int CurrentSubIndex { get; private set; } = 1;
        public int EndlessStreak => Save.EndlessStreak;
        public int EndlessSeed => Save.EndlessCode;
        internal bool Learning => ActiveMode==PlayModeKind.Tutorial;
        internal int VoyageIndex => Learning ? TutorialAcademyCatalog.VoyageFor(CurrentSubIndex) :
            ActiveMode==PlayModeKind.Voyage ? CurrentSubIndex : 0;
        public LevelData CustomEditorLevel { get; set; }
        public bool StartInLevelSelect { get; private set; }
        private bool rift;
        public bool IsRift => ActiveMode == PlayModeKind.Campaign && rift;
        public bool StartInVoyageMap { get; private set; }
        public bool StartInTrialMap { get; private set; }
        public int TrialPhase { get; private set; } = 1;
        public bool IsCore => ActiveMode == PlayModeKind.Trial && CurrentSubIndex == TrialCatalog.Count;
        public bool HasNextPhase => IsCore && TrialPhase < TrialCatalog.BossPhases;
        public int EarnedBadges { get; private set; }
        public int NewBadges { get; private set; }
        public RouteResult? CompletedRoute { get; private set; }
        public bool NewRoute { get; private set; }
        public bool FirstLight { get; private set; }
        public bool NewStardust { get; private set; }
        public LevelClearStats Report { get; private set; }
        public int ReportPar { get; private set; }
        private LevelClearStats priorPhases;
        private int previousPar;
        private LevelLoader activeLoader;
        private LaserSimulationManager activeSimulation;
        private Scene opticalScene;
        private bool loading;
        private Image fadeCurtain;
        private float fadeAlpha;

        private void Awake()
        {
            if (instance && instance!=this) { Destroy(gameObject); return; }
            instance=this;
            opticalScene=SceneManager.GetActiveScene();
            DontDestroyOnLoad(gameObject);
            UseSave(new SaveSystem());
            SceneManager.sceneLoaded+=SceneLoaded;
            SceneManager.sceneUnloaded+=SceneUnloaded;
        }
        private void Update()
        {
            if (!fadeCurtain || fadeAlpha<=0f) return;
            fadeAlpha=Mathf.MoveTowards(fadeAlpha,0f,Time.unscaledDeltaTime*3.6f);
            var c=RuntimeUIBuilder.Ink; c.a=fadeAlpha;
            fadeCurtain.color=c;
            if (fadeAlpha<=0f) fadeCurtain.gameObject.SetActive(false);
        }
        private void TriggerFadeIn()
        {
            if (!fadeCurtain)
            {
                var go=new GameObject("Transition Curtain",typeof(RectTransform),typeof(Canvas));
                go.transform.SetParent(transform,false);
                var c=go.GetComponent<Canvas>();
                c.renderMode=RenderMode.ScreenSpaceOverlay;
                c.sortingOrder=999;
                var imgGo=new GameObject("Overlay",typeof(RectTransform),typeof(Image));
                imgGo.transform.SetParent(go.transform,false);
                var r=imgGo.GetComponent<RectTransform>();
                r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.offsetMin=r.offsetMax=Vector2.zero;
                fadeCurtain=imgGo.GetComponent<Image>();
                fadeCurtain.raycastTarget=false;
            }
            fadeAlpha=.85f;
            var tint=RuntimeUIBuilder.Ink; tint.a=fadeAlpha;
            fadeCurtain.color=tint;
            fadeCurtain.gameObject.SetActive(true);
        }
        private void OnDestroy()
        {
            if (instance!=this) return;
            FlagshipGameplayBridge.ShutdownActiveModes();
            DetachGameplay();
            SceneManager.sceneLoaded-=SceneLoaded;
            SceneManager.sceneUnloaded-=SceneUnloaded;
            if (Save!=null) Save.SettingsChanged-=ApplySettings;
            instance=null;
        }
        private void SceneLoaded(Scene scene,LoadSceneMode mode)
        {
            loading=false;
            opticalScene=scene;
            if (scene.name == GameplayScene)
            {
                if (FlagshipGameplayBridge.IsFlagshipMode(ActiveMode)) FlagshipGameplayBridge.ActivateForFlow(this);
                else FlagshipGameplayBridge.ShutdownActiveModes();
            }
            ApplySettings();
            TriggerFadeIn();
        }
        private void SceneUnloaded(Scene scene)
        {
            if (activeLoader && activeLoader.gameObject.scene==scene || !activeLoader) DetachGameplay();
        }
        internal void AttachGameplay(LevelLoader loader)
        {
            DetachGameplay();
            activeLoader=loader;
            activeSimulation=loader.Simulation;
            opticalScene=loader.gameObject.scene;
            activeSimulation.OnLevelCleared+=Cleared;
            loader.LevelLoaded+=LevelChanged;
            ApplySettings();
        }
        internal void DetachGameplay(LevelLoader loader)
        {
            if (ReferenceEquals(activeLoader,loader)) DetachGameplay();
        }
        private void DetachGameplay()
        {
            if (activeSimulation) activeSimulation.OnLevelCleared-=Cleared;
            if (activeLoader) activeLoader.LevelLoaded-=LevelChanged;
            activeSimulation=null;
            activeLoader=null;
        }
        private void LevelChanged(LevelData level)
        {
            if (ActiveMode == PlayModeKind.Campaign && level.id >= 1 && level.id <= LevelCatalog.Count)
                CurrentLevel = level.id;
        }
        /// <summary>切换进度档案；离线验证可使用临时目录，和玩家存档隔离。</summary>
        public void UseSave(SaveSystem replacement)
        {
            if (replacement==null) throw new ArgumentNullException(nameof(replacement));
            if (Save!=null) Save.SettingsChanged-=ApplySettings;
            Save=replacement;
            CurrentLevel=Save.ResumeLevel;
            Save.SettingsChanged+=ApplySettings;
            ApplySettings();
        }
        private void Cleared(LevelClearStats stats)
        {
            if (!activeLoader || activeLoader.Current == null) return;
            NewStardust = false;
            ReportPar = activeLoader.Voyage == null ? activeLoader.Current.parMoves : activeSimulation.Rules.ParMoves;
            if (IsCore)
            {
                stats.Moves += priorPhases.Moves;
                stats.ReflectionCount += priorPhases.ReflectionCount;
                stats.ElapsedSeconds += priorPhases.ElapsedSeconds;
                stats.UsedHint |= priorPhases.UsedHint;
                ReportPar += previousPar;
                stats.Stars = LevelRuleEvaluator.StarsFor(stats.Moves, ReportPar, stats.UsedHint);
            }
            Report = stats;
            EarnedBadges = NewBadges = 0;
            CompletedRoute = null;
            NewRoute = false;
            FirstLight = false;
            if (HasNextPhase) return;
            int before=VoyageMapUI.Restored(Save);
            int index = ActiveMode == PlayModeKind.Trial ? CurrentSubIndex : 0;
            int award = TrialCatalog.Awards(index,activeSimulation,stats,ReportPar);
            int previous;
            switch (ActiveMode)
            {
                case PlayModeKind.Campaign:
                    if (IsRift)
                    {
                        previous = Save.CampaignBadges(CurrentLevel);
                        Save.RecordRift(CurrentLevel,stats.Stars,stats.Moves,award);
                        break;
                    }
                    int id = activeLoader.Current.id;
                    if (id < 1 || id > LevelCatalog.Count) return;
                    previous = Save.CampaignBadges(id);
                    if (activeLoader.Current.routes?.Length > 0)
                    {
                        var result = RouteResult.Measure(activeLoader.Current,activeSimulation.LastResult);
                        CompletedRoute = result;
                        NewRoute = (result.Bit & ~Save.Discovered(id)) != 0;
                    }
                    Save.RecordClear(id,stats.Stars,stats.Moves,award,CompletedRoute);
                    break;
                case PlayModeKind.Trial:
                    previous = Save.TrialBadges(index);
                    Save.RecordTrial(index,stats.Stars,stats.Moves,award);
                    break;
                case PlayModeKind.Voyage:
                    previous = Save.VoyageBadges(CurrentSubIndex);
                    bool dust = activeLoader.Voyage.Hunt.Collected;
                    NewStardust = dust && !Save.HasStardust(CurrentSubIndex);
                    Save.RecordVoyage(CurrentSubIndex,stats.Stars,stats.Moves,award,dust);
                    break;
                case PlayModeKind.Tutorial:
                    Save.RecordLesson(CurrentSubIndex,stats.Stars,stats.Moves);
                    if (activeLoader.Current.routes?.Length>0)
                        CompletedRoute=RouteResult.Measure(activeLoader.Current,activeSimulation.LastResult);
                    return;
                case PlayModeKind.Endless:
                    if (activeLoader.Current.routes?.Length>0)
                        CompletedRoute=RouteResult.Measure(activeLoader.Current,activeSimulation.LastResult);
                    Save.RecordRound(EndlessSeed,activeLoader.Current.id-300,stats.Stars);
                    return;
                default: return;
            }
            FirstLight=VoyageMapUI.Restored(Save)>before;
            EarnedBadges = award;
            NewBadges = award & ~previous;
        }
        public void ApplySettings()
        {
            if (!opticalScene.IsValid() || !opticalScene.isLoaded) return;
            foreach (var root in opticalScene.GetRootGameObjects())
            {
                foreach (var audio in root.GetComponentsInChildren<ProceduralAudioManager>(true))
                {
                    audio.Volume = Save.Volume;
                    audio.BgmEnabled = Save.BgmEnabled;
                }
                foreach (var input in root.GetComponentsInChildren<OpticalInputController>(true)) input.SnapEnabled=Save.SnapEnabled;
            }
        }
        public void OpenGameplay(int id) => OpenLayout(id,false);
        public void OpenAstral(int slot) => OpenLayout(slot,true);
        public void OpenRecommended(int slot) => OpenLayout(slot,CampaignLayout.RecommendRift(slot));

        /// <summary>两套布局共享同一关位、解锁条件与下一关，重玩时保持当前布局。</summary>
        private void OpenLayout(int id,bool useRift)
        {
            if (loading || !Save.IsUnlocked(id)) return;
            ActiveMode = PlayModeKind.Campaign;
            rift = useRift;
            CurrentLevel = id;
            Save.Remember(id,rift);
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        public void OpenTutorial(int index = 1)
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Tutorial;
            CurrentSubIndex = Mathf.Clamp(index, 1, TutorialAcademyCatalog.Count);
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        public void OpenVoyage(int index)
        {
            if (loading || !Save.VoyageOpen(index)) return;
            ActiveMode = PlayModeKind.Voyage;
            CurrentSubIndex = index;
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }

        /// <summary>星图可直接进入任一试炼。重新进入终局时从第一阶段开始，重置键只重来当前阶段。</summary>
        public void OpenTrial(int index)
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Trial;
            CurrentSubIndex = Mathf.Clamp(index, 1, TrialCatalog.Count);
            StartInLevelSelect = StartInTrialMap = false;
            TrialPhase = 1;
            previousPar = 0;
            priorPhases = default;
            EnterActiveGameplay();
        }

        public void AdvanceTrialPhase()
        {
            if (!HasNextPhase || !activeSimulation || !activeSimulation.Rules.IsCleared) return;
            priorPhases = Report;
            previousPar = ReportPar;
            TrialPhase++;
            EnterActiveGameplay();
        }
        public void OpenEndless(bool newRun = false)
        {
            if (loading) return;
            if (newRun || EndlessSeed==0)
            {
                int code;
                do code=(Guid.NewGuid().GetHashCode() & int.MaxValue)%999999+1;
                while (code==EndlessSeed);
                Save.BeginRun(code);
            }
            ActiveMode = PlayModeKind.Endless;
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        /// <summary>挑战码从第一轮复现，用独立存档字段保留玩家的历史纪录。</summary>
        public void OpenChallengeCode(int code)
        {
            if (loading || code<1 || code>999999) return;
            Save.BeginRun(code);
            OpenEndless();
        }
        public void OpenEditor()
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Editor;
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        /// <summary>从指定密室进入升维神殿。</summary>
        public void OpenSanctuary3D(int stage = 1) =>
            OpenFlagship(PlayModeKind.Sanctuary3D, Mathf.Clamp(stage, 1, Sanctuary3DModeHost.StageCount));

        /// <summary>进入神笔造物关卡，零号入口为自由画板。</summary>
        public void OpenFluidCraft(int stage = 1) =>
            OpenFlagship(PlayModeKind.FluidCraft, Mathf.Clamp(stage, 0, FluidCraftModeHost.StageCount));

        /// <summary>进入动力机关城关卡，零号入口为机械沙盒。</summary>
        public void OpenKineticCity(int stage = 1) =>
            OpenFlagship(PlayModeKind.KineticCity, Mathf.Clamp(stage, 0, KineticCityModeHost.StageCount));

        /// <summary>用指定母核流派开始暗影潮汐。</summary>
        public void OpenShadowTide(int archetype = 1) =>
            OpenFlagship(PlayModeKind.ShadowTide, Mathf.Clamp(archetype, 1, ShadowTideModeHost.ArchetypeCount));

        private void OpenFlagship(PlayModeKind mode, int index)
        {
            if (loading) return;
            ActiveMode = mode;
            CurrentSubIndex = index;
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }

        private void EnterActiveGameplay()
        {
            Time.timeScale = 1;
            if (FlagshipGameplayBridge.IsFlagshipMode(ActiveMode))
            {
                if (SceneManager.GetActiveScene().name == GameplayScene && !activeLoader)
                    FlagshipGameplayBridge.ActivateForFlow(this);
                else Navigate(GameplayScene);
                return;
            }
            FlagshipGameplayBridge.ShutdownActiveModes();
            if (activeLoader && activeLoader.gameObject.scene == SceneManager.GetActiveScene())
                activeLoader.LoadFromFlow();
            else Navigate(GameplayScene);
        }
        public void ContinueGame() => OpenLayout(Save.ResumeLevel,Save.ResumeRift);
        public void OpenMainMenu() => OpenMenu(false,false);
        public void OpenLevelSelect() => OpenMenu(true,false);
        public void OpenTrialMap() => OpenMenu(false,true);
        public void OpenVoyageMap() => OpenMenu(false,false,true);
        internal bool StartInPractice { get; private set; }
        internal void OpenPracticeMenu() => OpenMenu(false,false,false,true);
        private void OpenMenu(bool selection,bool trial,bool voyage=false,bool practice=false)
        {
            if (loading) return;
            StartInPractice=practice;
            StartInVoyageMap = voyage;
            StartInLevelSelect = selection;
            StartInTrialMap = trial;
            Navigate(MainMenuScene);
        }
        public void OpenLab() { if (!loading) { StartInLevelSelect=false; Navigate(LabScene); } }

        private void Navigate(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) throw new InvalidOperationException("未注册游戏场景 "+scene);
            Time.timeScale=1f;
            if (scene != MainMenuScene) StartInPractice = StartInTrialMap = StartInVoyageMap = false;
            loading=true;
            try
            {
                FlagshipGameplayBridge.ShutdownActiveModes();
                SceneManager.LoadScene(scene,LoadSceneMode.Single);
            }
            catch { loading=false; throw; }
        }
    }
}
