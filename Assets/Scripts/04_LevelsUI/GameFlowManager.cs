// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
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
        public int EndlessStreak { get; private set; }
        public int EndlessSeed { get; private set; } = 20261201;
        public LevelData CustomEditorLevel { get; set; }
        public bool StartInLevelSelect { get; private set; }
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
            if (ActiveMode == PlayModeKind.Campaign && activeLoader && activeLoader.Current != null &&
                activeLoader.Current.id >= 1 && activeLoader.Current.id <= LevelCatalog.Count)
                Save.RecordClear(activeLoader.Current.id, stats.Stars, stats.Moves);
            else if (ActiveMode == PlayModeKind.Endless)
                EndlessStreak++;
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
        public void OpenGameplay(int id)
        {
            if (loading || !Save.IsUnlocked(id)) return;
            ActiveMode = PlayModeKind.Campaign;
            CurrentLevel = id;
            Save.Remember(id);
            StartInLevelSelect = false;
            Time.timeScale = 1;
            if (activeLoader && activeLoader.gameObject.scene == SceneManager.GetActiveScene())
                activeLoader.LoadLevel(id);
            else Navigate(GameplayScene);
        }
        public void OpenTutorial(int index = 1)
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Tutorial;
            CurrentSubIndex = Mathf.Clamp(index, 1, TutorialAcademyCatalog.Count);
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        public void OpenAstral(int index = 1)
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Astral;
            CurrentSubIndex = Mathf.Clamp(index, 1, AstralModeCatalog.Count);
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        public void OpenEndless(bool newRun = false)
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Endless;
            if (newRun) { EndlessStreak = 0; EndlessSeed = Environment.TickCount; }
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        public void OpenEditor()
        {
            if (loading) return;
            ActiveMode = PlayModeKind.Editor;
            StartInLevelSelect = false;
            EnterActiveGameplay();
        }
        private void EnterActiveGameplay()
        {
            Time.timeScale = 1;
            if (activeLoader && activeLoader.gameObject.scene == SceneManager.GetActiveScene())
                activeLoader.LoadFromFlow();
            else Navigate(GameplayScene);
        }
        public void ContinueGame() => OpenGameplay(Save.ResumeLevel);
        public void OpenMainMenu() { if (!loading) { StartInLevelSelect=false; Navigate(MainMenuScene); } }
        public void OpenLevelSelect() { if (!loading) { StartInLevelSelect=true; Navigate(MainMenuScene); } }
        public void OpenLab() { if (!loading) { StartInLevelSelect=false; Navigate(LabScene); } }

        private void Navigate(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) throw new InvalidOperationException("未注册游戏场景 "+scene);
            Time.timeScale=1f;
            loading=true;
            try { SceneManager.LoadScene(scene,LoadSceneMode.Single); }
            catch { loading=false; throw; }
        }
    }
}
