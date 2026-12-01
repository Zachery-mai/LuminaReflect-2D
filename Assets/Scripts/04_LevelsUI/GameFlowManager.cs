// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        public int CurrentLevel { get; private set; } = 1;
        public bool StartInLevelSelect { get; private set; }
        private LevelLoader activeLoader;
        private LaserSimulationManager activeSimulation;
        private Scene opticalScene;
        private bool loading;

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
        private void LevelChanged(LevelData level) => CurrentLevel=level.id;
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
            if (activeLoader && activeLoader.Current!=null)
                Save.RecordClear(activeLoader.Current.id,stats.Stars,stats.Moves);
        }
        public void ApplySettings()
        {
            if (!opticalScene.IsValid() || !opticalScene.isLoaded) return;
            foreach (var root in opticalScene.GetRootGameObjects())
            {
                foreach (var audio in root.GetComponentsInChildren<ProceduralAudioManager>(true)) audio.Volume=Save.Volume;
                foreach (var input in root.GetComponentsInChildren<OpticalInputController>(true)) input.SnapEnabled=Save.SnapEnabled;
            }
        }
        public void OpenGameplay(int id)
        {
            if (loading || !Save.IsUnlocked(id)) return;
            CurrentLevel=id;
            Save.Remember(id);
            StartInLevelSelect=false;
            Time.timeScale=1;
            if (activeLoader && activeLoader.gameObject.scene==SceneManager.GetActiveScene())
                activeLoader.LoadLevel(id);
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
