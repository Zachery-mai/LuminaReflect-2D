// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Lumina.GameplayLogic.KineticCity;
using Lumina.RenderingVFX;
using Lumina.RenderingVFX.KineticCity;

namespace Lumina.LevelsUI.KineticCity
{
    /// <summary>独立实验台的生命周期与固定量子时钟；宿主归还现场后才通知外部菜单。</summary>
    public sealed class KineticCityModeHost : UnityEngine.MonoBehaviour
    {
        public const int StageCount = 9;
        public int CurrentStage { get; private set; }
        public bool IsSimulating { get; private set; }
        public bool IsCleared { get; private set; }
        public bool UsedHint { get; private set; }
        public int HintStage { get; private set; }
        public static KineticCityModeHost ActiveInstance { get; private set; }
        public KineticWorld World { get; private set; }
        public bool OverlayVisible => overlay && overlay.gameObject.activeSelf;
        internal float Speed { get; set; } = 1f;
        internal readonly KineticCityInput Controls = new KineticCityInput();
        private readonly List<Behaviour> suspended=new List<Behaviour>();
        private readonly List<Renderer> hidden=new List<Renderer>();
        private Camera view;
        private Vector3 oldPosition;
        private Quaternion oldRotation;
        private bool temporary, oldOrtho, closed;
        private float oldSize;
        private Color oldBackground;
        private CameraClearFlags oldFlags;
        private Rect oldRect;
        private int oldMask, screenWidth, screenHeight;
        private KineticCityStageRenderer stageRenderer;
        private KineticCityThermoOverlayRenderer overlay;
        private KineticCityHUD hud;
        private double accumulator;
        private Action exit;
        private Action<int,int,int> notify;

        /// <summary>接管当前场景，自动夹取沙盒或战役编号，支持同一帧交替启动两个宿主。</summary>
        public static KineticCityModeHost Launch(
            int stageIndex,
            System.Action onExitToMenu,
            System.Action<int, int, int> onStageCleared = null)
        {
            if (ActiveInstance) ActiveInstance.Shutdown();
            var host=new GameObject("KineticCity Root").AddComponent<KineticCityModeHost>();
            ActiveInstance=host;
            try
            {
                host.exit=onExitToMenu; host.notify=onStageCleared;
                host.Capture();
                host.stageRenderer=host.gameObject.AddComponent<KineticCityStageRenderer>();
                var layer=new GameObject("热力原理图");
                layer.transform.SetParent(host.transform,false);
                host.overlay=layer.AddComponent<KineticCityThermoOverlayRenderer>();
                host.overlay.Initialize(host.GetComponent<ProceduralSpriteFactory>()); layer.SetActive(false);
                host.Controls.PointerBlocked=RuntimeUIBuilder.PointerOverUI;
                host.Controls.ResetRequested=host.ResetSimulation; host.Controls.OverlayRequested=host.ToggleMathOverlay;
                host.hud=host.gameObject.AddComponent<KineticCityHUD>();
                host.hud.Build(host);
                host.LoadStage(Mathf.Clamp(stageIndex,0,StageCount));
                return host;
            }
            catch { host.Shutdown(); throw; }
        }

        private void Capture()
        {
            view=Camera.main; temporary=!view;
            if (temporary)
            {
                var go=new GameObject("MainCamera"); go.tag="MainCamera"; go.transform.SetParent(transform,false);
                view=go.AddComponent<Camera>();
            }
            oldPosition=view.transform.position; oldRotation=view.transform.rotation;
            oldSize=view.orthographicSize; oldOrtho=view.orthographic;
            oldBackground=view.backgroundColor; oldFlags=view.clearFlags;
            oldMask=view.cullingMask; oldRect=view.rect;
            // 先收集再停用；菜单 OnDisable 可能同时隐藏其子节点。
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root==gameObject) continue;
                foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(false))
                    if (b && b.isActiveAndEnabled && IsClassic(b)) suspended.Add(b);
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled) hidden.Add(r);
            }
            foreach (var r in hidden) if (r) r.enabled=false;
            foreach (var b in suspended) if (b) b.enabled=false;
            view.orthographic=true; view.transform.rotation=Quaternion.identity;
            view.clearFlags=CameraClearFlags.SolidColor; view.backgroundColor=new Color(.023f,.045f,.074f);
            view.rect=new Rect(0,0,1,1); view.cullingMask=1;
            FitCamera();
        }
        private static bool IsClassic(MonoBehaviour b)
        {
            switch (b.GetType().FullName)
            {
                case "Lumina.LevelsUI.LevelLoader": case "Lumina.LevelsUI.GameplayHUD":
                case "Lumina.LevelsUI.VictoryPanelUI": case "Lumina.LevelsUI.MainMenuUI":
                case "Lumina.LevelsUI.LevelSelectUI": case "Lumina.LevelsUI.TrialMapUI":
                case "Lumina.LevelsUI.VoyageMapUI": case "Lumina.GameplayLogic.OpticalInputController":
                case "Lumina.GameplayLogic.LaserSimulationManager": case "Lumina.RenderingVFX.LaserBeamRenderer":
                case "Lumina.RenderingVFX.SceneVisualStyler": case "Lumina.RenderingVFX.CGMathOverlayRenderer":
                case "Lumina.RenderingVFX.OpticalVFXManager": return true;
                default: return false;
            }
        }
        private void FitCamera()
        {
            screenWidth=Mathf.Max(1,Screen.width); screenHeight=Mathf.Max(1,Screen.height);
            float scale=Mathf.Min(screenWidth/1920f,screenHeight/1080f);
            const float pixelsPerMeter=83f;
            view.orthographicSize=screenHeight/(2f*scale*pixelsPerMeter);
            view.transform.position=new Vector3(190f/pixelsPerMeter,-10f/pixelsPerMeter,-10f);
        }

        /// <summary>重建初始布镜与所有机械自由度，回到规划态。</summary>
        public void LoadStage(int stageIndex)
        {
            CurrentStage=Mathf.Clamp(stageIndex,0,StageCount);
            HintStage=0; UsedHint=false;
            stageRenderer.ShowHint(null);
            World=KineticCityStageCatalog.Create(CurrentStage);
            Controls.Bind(World); Speed=1f; accumulator=0;
            IsSimulating=IsCleared=false;
            hud.StageChanged(); Refresh();
        }

        public void StartSimulation() { if (!closed) IsSimulating=true; }

        /// <summary>在思路、参考布镜与关闭之间循环。仅重开整关才恢复三星资格。</summary>
        public void CycleHint()
        {
            if (closed || CurrentStage==0 || IsCleared) return;
            HintStage=(HintStage+1)%3;
            UsedHint=true;
            KineticWorld reference=null;
            if (HintStage==2)
            {
                reference=KineticCityStageCatalog.Create(CurrentStage);
                reference.Reference();
            }
            stageRenderer.ShowHint(reference);
            hud.HintChanged();
        }

        /// <summary>保留玩家规划，仅复位运动、热量、融水、锁扣和时钟。</summary>
        public void ResetSimulation()
        {
            World.Reset(); IsSimulating=IsCleared=false; accumulator=0; Refresh();
        }

        /// <summary>仅接受固定的 20 毫秒量子；首次完成后继续积分并锁存成绩。</summary>
        public void StepFixed(int steps, float fixedDt = 0.02f)
        {
            if (fixedDt!=KineticWorld.Dt || steps<0) throw new ArgumentOutOfRangeException();
            var running=World;
            for (int i=0;i<steps && IsSimulating && !closed && World==running;i++)
            {
                World.Step();
                if (IsCleared || World.ClearTick==0) continue;
                IsCleared=true;
                int par=World.Devices.FindAll(d=>d.Adjustable).Count;
                int stars=Controls.Moves<=par?3:Controls.Moves<=2*par?2:1;
                if (UsedHint) stars=Mathf.Min(2,stars);
                notify?.Invoke(CurrentStage,stars,Controls.Moves);
            }
        }

        /// <summary>恢复参考布镜后正常点火，以同一追踪器和步进器重演指定秒数。</summary>
        public void ApplyReferenceSolutionAndStep(float seconds = 8.0f)
        {
            World.Reference(); IsCleared=false; accumulator=0; StartSimulation();
            StepFixed(Mathf.Max(0,Mathf.RoundToInt(seconds/KineticWorld.Dt)));
            if (!closed) Refresh();
        }
        public void ToggleMathOverlay()
        {
            overlay.gameObject.SetActive(!OverlayVisible); overlay.Draw(World);
        }
        private void Update()
        {
            if (closed || World==null) return;
            if (Screen.width!=screenWidth || Screen.height!=screenHeight) FitCamera();
            Controls.Poll(view,IsSimulating && CurrentStage!=0);
            if (IsSimulating)
            {
                accumulator+=(double)Time.unscaledDeltaTime*Speed;
                while (accumulator>=KineticWorld.Dt && IsSimulating && !closed)
                { accumulator-=KineticWorld.Dt; StepFixed(1,0.02f); }
            }
            if (!closed) Refresh();
        }
        internal void Refresh()
        { stageRenderer.Draw(World,Controls.Selected); overlay.Draw(World); hud.Refresh(); }
        internal void ReturnToMenu()
        { var callback=exit; Shutdown(); callback?.Invoke(); }

        private void Restore()
        {
            if (closed) return;
            closed=true; IsSimulating=false;
            if (ActiveInstance==this) ActiveInstance=null;
            foreach (var b in suspended) if (b) b.enabled=true;
            foreach (var r in hidden) if (r) r.enabled=true;
            if (view && !temporary)
            {
                view.transform.SetPositionAndRotation(oldPosition,oldRotation);
                view.orthographic=oldOrtho; view.orthographicSize=oldSize; view.clearFlags=oldFlags;
                view.backgroundColor=oldBackground; view.rect=oldRect; view.cullingMask=oldMask;
            }
            suspended.Clear(); hidden.Clear(); exit=null; notify=null;
        }
        public void Shutdown()
        {
            if (closed) return;
            gameObject.SetActive(false); Restore();
            if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
        }
        private void OnDestroy()
        {
            if (closed) return;
            Restore();
            if (Application.isPlaying && gameObject) Destroy(gameObject);
        }
    }
}
