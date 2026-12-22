// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.GameplayLogic.FluidCraft;
using Lumina.RenderingVFX;
using Lumina.RenderingVFX.FluidCraft;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lumina.LevelsUI.FluidCraft
{
    /// <summary>流体与光纤工坊的独立场景宿主；管理相机借用、经典对象挂起、界面和首次通关回调。</summary>
    public sealed class FluidCraftModeHost : UnityEngine.MonoBehaviour
    {
        public const int StageCount = 9; // Stages 1..9 campaign; stageIndex == 0 is Free Art Sandbox!
        public int CurrentStage { get; private set; }
        public bool IsCleared { get; private set; }
        public bool UsedHint => Board!=null && Board.UsedHint;
        public int HintStage { get; private set; }
        public float RemainingInkRatio { get; private set; }
        public static FluidCraftModeHost ActiveInstance { get; private set; }

        private readonly List<Behaviour> suspended=new List<Behaviour>();
        private readonly Dictionary<GameObject,bool> activeStates=new Dictionary<GameObject,bool>();
        internal readonly FluidBrush Brush=new FluidBrush();
        internal FluidWorkbench Board { get; private set; }
        internal bool Overlay { get; private set; }
        internal bool Macro { get; private set; }
        private bool closed,temporary,notified;
        private Camera view;
        private CameraState saved;
        private FluidGlassRenderer art;
        private FluidCraftHUD hud;
        private Action exit;
        private Action<int,int,int> cleared;

        private struct CameraState
        {
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal bool Ortho;
            internal float Size,Fov,Near,Far;
            internal Color Color;
            internal CameraClearFlags Flags;
            internal int Mask;
            internal Rect Rect;
            internal CameraState(Camera c)
            {
                Position=c.transform.position; Rotation=c.transform.rotation; Ortho=c.orthographic;
                Size=c.orthographicSize; Fov=c.fieldOfView; Near=c.nearClipPlane; Far=c.farClipPlane;
                Color=c.backgroundColor; Flags=c.clearFlags; Mask=c.cullingMask; Rect=c.rect;
            }
            internal void Restore(Camera c)
            {
                c.transform.SetPositionAndRotation(Position,Rotation); c.orthographic=Ortho;
                c.orthographicSize=Size; c.fieldOfView=Fov; c.nearClipPlane=Near; c.farClipPlane=Far;
                c.backgroundColor=Color; c.clearFlags=Flags; c.cullingMask=Mask; c.rect=Rect;
            }
        }

        /// <summary>替换现有工坊，保存场景状态并构建独立画板。</summary>
        public static FluidCraftModeHost Launch(
            int stageIndex,
            System.Action onExitToMenu,
            System.Action<int, int, int> onStageCleared = null)
        {
            if (ActiveInstance) ActiveInstance.Shutdown();
            var host=new GameObject("FluidCraft Root").AddComponent<FluidCraftModeHost>();
            ActiveInstance=host;
            host.exit=onExitToMenu; host.cleared=onStageCleared;
            try
            {
                host.AcquireScene();
                host.art=host.gameObject.AddComponent<FluidGlassRenderer>();
                host.hud=new FluidCraftHUD(host);
                host.LoadStage(stageIndex);
                return host;
            }
            catch { host.Shutdown(); throw; }
        }

        private static bool IsClassic(MonoBehaviour b) => b is LevelLoader || b is GameplayHUD || b is VictoryPanelUI ||
            b is OpticalInputController || b is LaserBeamRenderer || b is SceneVisualStyler || b is CGMathOverlayRenderer ||
            b is LaserSimulationManager || b is CameraJuiceController;

        private void AcquireScene()
        {
            view=Camera.main;
            if (view) saved=new CameraState(view);
            else
            {
                var go=new GameObject("FluidCraft Camera"); go.transform.SetParent(transform,false);
                go.tag="MainCamera"; view=go.AddComponent<Camera>(); temporary=true;
            }
            // HUD 的 OnDisable 会改写画布状态，因此必须先采集所有状态，再统一挂起。
            foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            {
                if (!IsClassic(b)) continue;
                if (b.isActiveAndEnabled) suspended.Add(b);
                if (b is GameplayHUD || b is VictoryPanelUI)
                    foreach (var c in b.GetComponentsInChildren<Canvas>(true))
                        if(c.name=="Gameplay HUD" || c.transform.parent==b.transform) Remember(c.gameObject);
                foreach(Transform child in b.transform)
                {
                    if (child.name=="Optics laboratory" || child.name=="Math overlay" ||
                        child.name=="Optical effects" || child.name=="Beam chain" ||
                        child.name=="Mechanical star core" || child.name=="Optic Controls" ||
                        (b is LevelLoader && child.name.StartsWith("Level ",StringComparison.Ordinal)))
                        Remember(child.gameObject);
                }
                if (b is LaserBeamRenderer)
                    foreach(var r in b.GetComponentsInChildren<LineRenderer>(true)) Remember(r.gameObject);
            }
            foreach (var b in suspended) if(b) b.enabled=false;
            foreach (var item in activeStates) if(item.Key && item.Key.activeSelf) item.Key.SetActive(false);
            view.rect=new Rect(0,0,1,1);
            view.clearFlags=CameraClearFlags.SolidColor; view.backgroundColor=new Color(.021f,.043f,.078f);
            view.nearClipPlane=.05f;view.farClipPlane=90;view.cullingMask=-1;
            FrameCamera();
        }

        private void Remember(GameObject go)
        {
            // 保护共享相机、事件系统和流程管理器，即使场景作者将它们放在经典根的子树中。
            if (go.GetComponentInChildren<Camera>(true) || go.GetComponentInChildren<EventSystem>(true) ||
                go.GetComponentInChildren<GameFlowManager>(true)) return;
            if (!activeStates.ContainsKey(go)) activeStates.Add(go,go.activeSelf);
        }

        private void FrameCamera()
        {
            float size=Mathf.Max(6.2f,8.7f/Mathf.Max(.1f,view.aspect));
            view.orthographic=!Macro; view.orthographicSize=size;
            if (Macro)
            {
                view.fieldOfView=34;
                var rotation=Quaternion.Euler(24,-7,0);
                view.transform.SetPositionAndRotation(-(rotation*Vector3.forward)*(size/.30f),rotation);
            }
            else view.transform.SetPositionAndRotation(new Vector3(0,0,-12),Quaternion.identity);
        }

        /// <summary>恢复选定关卡的初始几何、墨量及计分状态。</summary>
        public void LoadStage(int stageIndex)
        {
            if (closed) return;
            CurrentStage=Mathf.Clamp(stageIndex,0,StageCount);
            notified=false;
            HintStage=0; art.ShowHint(null);
            Board=FluidCraftStages.Create(CurrentStage);
            Brush.Select(CurrentStage>=4 && CurrentStage<=6 ? CraftTool.Water : CurrentStage==7 ? CraftTool.Fog : CraftTool.Quartz);
            hud.ClosePicker(); hud.RefreshHint(); Sync(0);
        }

        /// <summary>自初始时刻重新落下参考笔迹，经过与玩家相同的固定步长积分和探测器计时。</summary>
        public void ApplyReferenceSolutionAndStep(float seconds = 2.0f)
        {
            if (closed) return;
            Brush.Cancel();
            var initial=FluidCraftStages.Create(CurrentStage);
            if (CurrentStage==0)
            {
                Board.ReplaceSandboxArt(board=>{
                    board.World.Sources.AddRange(initial.World.Sources);
                    FluidCraftStages.Paint(0,board);
                });
            }
            else
            {
                if(UsedHint) initial.MarkHintUsed();
                Board=initial;
                FluidCraftStages.Paint(CurrentStage,Board);
            }
            Sync(seconds);
        }

        /// <summary>循环展示思路和描摹轮廓；参考笔画只落在独立画板上。</summary>
        public void CycleHint()
        {
            if(closed) return;
            HintStage=(HintStage+1)%3;
            if(HintStage!=0) Board.MarkHintUsed();
            if(HintStage==2)
            {
                var reference=FluidCraftStages.Create(CurrentStage);
                FluidCraftStages.Paint(CurrentStage,reference);
                art.ShowHint(reference);
            }
            else art.ShowHint(null);
            hud.RefreshHint();
        }

        /// <summary>打开或关闭解析法线、漏光标记与折射率梯度。</summary>
        public void ToggleMathOverlay() { if(!closed) { Overlay=!Overlay; Sync(0); } }

        /// <summary>切换平面正交与倾斜的微距透视镜头。</summary>
        public void ToggleMacro3DGlassView() { if(!closed) { Macro=!Macro; FrameCamera(); hud.Refresh(); } }

        private void Update()
        {
            if (closed || Board==null) return;
            Brush.Poll(Board,view,RuntimeUIBuilder.PointerOverUI,()=>LoadStage(CurrentStage),ToggleMathOverlay);
            Sync(Time.unscaledDeltaTime);
        }

        private void Sync(float seconds)
        {
            Board.Step(seconds);
            IsCleared=Board.Cleared;
            RemainingInkRatio=Board.Sandbox ? 1f : Mathf.Clamp01((Board.Budget-Board.Spent-Brush.ReservedInk)/Board.Budget);
            art.Paint(Board,Brush,Overlay);
            hud.Refresh();
            if (CurrentStage>0 && IsCleared && !notified)
            {
                notified=true;
                cleared?.Invoke(CurrentStage,Board.Stars,Board.StrokeCount);
            }
        }

        internal void ExitToMenu()
        {
            if (closed) return;
            var callback=exit;
            Shutdown(); callback?.Invoke();
        }

        private void Release()
        {
            if (closed) return;
            closed=true;
            if (ActiveInstance==this) ActiveInstance=null;
            foreach (var b in suspended) if(b) b.enabled=true;
            foreach (var item in activeStates)
                if (item.Key && item.Key.activeSelf!=item.Value) item.Key.SetActive(item.Value);
            if (view && !temporary) saved.Restore(view);
            suspended.Clear(); activeStates.Clear();
            exit=null; cleared=null;
        }

        /// <summary>幂等回收工坊并归还相机和经典场景状态，不发起导航。</summary>
        public void Shutdown()
        {
            if (closed) return;
            gameObject.SetActive(false); Release();
            if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
        }

        private void OnDestroy()
        {
            if (closed) return;
            Release();
            if (Application.isPlaying && gameObject) Destroy(gameObject);
        }
    }
}
