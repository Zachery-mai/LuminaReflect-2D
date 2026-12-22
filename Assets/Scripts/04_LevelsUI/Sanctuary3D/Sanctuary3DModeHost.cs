// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.GameplayLogic.Sanctuary3D;
using Lumina.RenderingVFX;
using Lumina.RenderingVFX.Sanctuary3D;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lumina.LevelsUI.Sanctuary3D
{
    /// <summary>旗舰入口，管理单一神殿会话、现场借用、视角以及一次性成绩回调。</summary>
    public sealed class Sanctuary3DModeHost : UnityEngine.MonoBehaviour
    {
        public const int StageCount = 8;
        public int CurrentStage { get; private set; } // 1..8
        public bool IsCleared { get; private set; }
        public bool UsedHint { get; private set; }
        public int HintStage { get; private set; }
        public bool MathOverlayVisible { get; private set; }
        public bool TopDownBlueprintView { get; private set; }
        public static Sanctuary3DModeHost ActiveInstance { get; private set; }
        public SanctuarySimulation World { get; private set; }
        internal float ViewAspect => Mathf.Max(.01f,view.aspect);
        internal int ClearStars => UsedHint ? 2 : 3;

        /// <summary>只记录宿主会改写的相机参数，在恢复回调之前原值归还。</summary>
        private struct CameraState
        {
            public Vector3 Position; public Quaternion Rotation; public bool Ortho;
            public float Size,Fov,Near,Far; public int Mask; public Rect Rect;
            public Color Background; public CameraClearFlags Clear;
            public CameraState(Camera c)
            {
                Position=c.transform.position; Rotation=c.transform.rotation; Ortho=c.orthographic;
                Size=c.orthographicSize; Fov=c.fieldOfView; Near=c.nearClipPlane; Far=c.farClipPlane;
                Mask=c.cullingMask; Rect=c.rect; Background=c.backgroundColor; Clear=c.clearFlags;
            }
            public void Apply(Camera c)
            {
                c.transform.SetPositionAndRotation(Position,Rotation); c.orthographic=Ortho; c.orthographicSize=Size;
                c.fieldOfView=Fov;c.nearClipPlane=Near;c.farClipPlane=Far;c.cullingMask=Mask;c.rect=Rect;
                c.backgroundColor=Background;c.clearFlags=Clear;
            }
        }
        private Camera view;
        private CameraState before;
        private bool ownsCamera,closed,referenceApplied;
        private readonly List<GameObject> suspended=new List<GameObject>();
        private readonly List<Behaviour> controls=new List<Behaviour>();
        private readonly SanctuaryInput input=new SanctuaryInput();
        private SanctuaryView geometry;
        private SanctuaryHUD hud;
        private System.Action exit;
        private System.Action<int,int,int> cleared;

        public static Sanctuary3DModeHost Launch(
            int stageIndex,
            System.Action onExitToMenu,
            System.Action<int, int, int> onStageCleared = null)
        {
            if (ActiveInstance) ActiveInstance.Close(false,true);
            var host=new GameObject("Sanctuary3D").AddComponent<Sanctuary3DModeHost>();
            ActiveInstance=host;
            try
            {
                host.exit=onExitToMenu;host.cleared=onStageCleared;host.BorrowScene();
                host.geometry=new SanctuaryView(host.transform,host.view,RuntimeUIBuilder.GetDefaultFont());
                host.hud=new SanctuaryHUD(host); host.LoadStage(stageIndex); return host;
            }
            catch { host.Close(false,true); throw; }
        }
        private static bool Classic(MonoBehaviour b) => b is LevelLoader || b is GameplayHUD || b is VictoryPanelUI ||
            b is OpticalInputController || b is LaserBeamRenderer || b is SceneVisualStyler || b is CGMathOverlayRenderer ||
            b is MainMenuUI || b is LevelSelectUI || b is AlgorithmLabController;

        private void BorrowScene()
        {
            view=Camera.main; ownsCamera=!view;
            if(ownsCamera)
            {
                var go=new GameObject("Sanctuary camera");go.tag="MainCamera";go.transform.SetParent(transform,false);
                view=go.AddComponent<Camera>();
            }
            before=new CameraState(view);
            var scene=SceneManager.GetActiveScene();
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root==gameObject) continue;
                foreach(var b in root.GetComponentsInChildren<MonoBehaviour>(false))
                {
                    if(!b || !b.isActiveAndEnabled) continue;
                    if(b is CameraJuiceController || (b is OpticalBenchFraming && b.gameObject==view.gameObject))
                    { if(b.enabled) controls.Add(b); continue; }
                    if(!Classic(b)) continue;
                    var go=b.gameObject;
                    if(view.transform.IsChildOf(go.transform) || go.GetComponentInChildren<GameFlowManager>(true))
                    { if(b.enabled) controls.Add(b); }
                    else if(!suspended.Contains(go)) suspended.Add(go);
                }
            }
            foreach(var b in controls) if(b) b.enabled=false;
            foreach(var go in suspended) if(go) go.SetActive(false);
            view.rect=new Rect(0,0,1,1);view.cullingMask=~0;view.nearClipPlane=.08f;view.farClipPlane=180;
            view.fieldOfView=68;view.orthographic=false;view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color(.029f,.044f,.083f); Unlock();
        }
        private static void Unlock() { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }

        public void LoadStage(int stageIndex)
        {
            if(closed) return;
            CurrentStage=Mathf.Clamp(stageIndex,1,StageCount);
            World=new SanctuarySimulation(SanctuaryStages.Create(CurrentStage));
            HintStage=0; UsedHint=false;
            IsCleared=MathOverlayVisible=TopDownBlueprintView=referenceApplied=false;
            hud.StageChanged(); Present();
        }
        public void ApplyReferenceSolutionAndStep(float seconds = 2.5f)
        {
            if(closed) return;
            if(!referenceApplied)
            {
                World=new SanctuarySimulation(SanctuaryStages.Create(CurrentStage));
                SanctuaryStages.Reference(CurrentStage,World); referenceApplied=true;
            }
            World.Step(seconds,Vector2.zero); FinishStep();
        }
        public void ToggleMathOverlay()
        { if(!closed) { MathOverlayVisible=!MathOverlayVisible; Present(); } }
        /// <summary>循环显示解题思路、场景虚影，最后收起；本局已使用的提示持续计入结算。</summary>
        public void CycleHint()
        {
            if(closed) return;
            HintStage=(HintStage+1)%3;
            if(HintStage!=0 && !IsCleared) UsedHint=true;
            hud.RefreshHint(); Present();
        }
        public void ToggleBlueprintView()
        { if(!closed) { TopDownBlueprintView=!TopDownBlueprintView; Unlock(); Present(); } }
        private void Update()
        { if(!closed && World!=null) StepInput(input.Read(),Mathf.Min(Time.unscaledDeltaTime,.12f)); }

        /// <summary>注入一帧与实际键鼠相同的输入。蓝图及界面区域不会触发光学取景。</summary>
        public void StepInput(SanctuaryInputFrame frame,float seconds)
        {
            if(closed) return;
            if(frame.Overlay) MathOverlayVisible=!MathOverlayVisible;
            if(frame.Blueprint) { TopDownBlueprintView=!TopDownBlueprintView; Unlock(); }
            bool over=(frame.Click || frame.Drag || hud.FreeLook) && hud.OverUI(frame.Pointer);
            if(!TopDownBlueprintView)
            {
                Vector2 drag=!over && (frame.Drag || hud.FreeLook)?frame.MouseDelta*.14f:Vector2.zero;
                World.Look(frame.Turn*65*seconds+drag.x,frame.Tilt*48*seconds+drag.y);
                if(frame.Click && !over) World.TryLockPerspectiveBridge(ViewAspect);
                if(frame.Tripod) World.ToggleTripod(); if(frame.Hand) World.ToggleHand();
                if(frame.Capture) World.CaptureSpatialSnapshot(); if(frame.Deploy) World.DeploySpatialSnapshot();
                if(frame.Star) World.SetStarNormal(World.Yaw,World.Pitch);
            }
            if(frame.PolarStep!=0) World.SetEyepiece(World.Eyepiece+frame.PolarStep*2.5f);
            World.Step(seconds,TopDownBlueprintView?Vector2.zero:frame.Move); FinishStep();
        }
        private void FinishStep()
        {
            bool first=World.Charged && !IsCleared;
            if(first) IsCleared=true;
            Present();
            if(first) cleared?.Invoke(CurrentStage,ClearStars,Mathf.Max(1,World.Actions));
        }
        private void Present()
        {
            view.orthographic=TopDownBlueprintView;
            if(TopDownBlueprintView)
            {
                var r=SanctuaryMap.Extent(World.Layout);
                view.orthographicSize=Mathf.Max(r.height*.7f,r.width*.7f/ViewAspect);
                view.transform.SetPositionAndRotation(new Vector3(r.center.x,30,r.center.y),Quaternion.Euler(90,0,0));
            }
            else view.transform.SetPositionAndRotation(World.OpticalEyePos,World.ViewRotation);
            geometry.ShowHint(World.Layout,HintStage==2);
            geometry.Draw(World,MathOverlayVisible,TopDownBlueprintView); hud.Refresh();
        }
        public void Shutdown() => Close(true,true);
        private void OnDestroy()
        {
            if(closed) return;
            Close(false,false);
            // 单独移除宿主组件时，同样释放专用根下的 HUD、事件系统及临时主相机。
            if(gameObject) Destroy(gameObject);
        }
        private void Close(bool notify,bool destroyRoot)
        {
            if(closed) return; closed=true;
            if(ActiveInstance==this) ActiveInstance=null;
            if(destroyRoot) gameObject.SetActive(false);
            geometry?.Release();
            // 先归还基础相机，再允许经典 OnEnable 运行，最后消除回调产生的瞬间镜位变化。
            if(view && !ownsCamera) before.Apply(view);
            if(view && ownsCamera) view.gameObject.SetActive(false);
            for(int i=suspended.Count-1;i>=0;i--) if(suspended[i]) suspended[i].SetActive(true);
            foreach(var b in controls)
            {
                if(!b) continue;
                // 经典取景器 OnEnable 把当前 size 当作 16:9 基准，窄屏需先逆算以免下一帧二次放大。
                if(view && !ownsCamera && b is OpticalBenchFraming && b.gameObject==view.gameObject && view.aspect>0)
                    view.orthographicSize=before.Size/Mathf.Max(1f,(16f/9f)/view.aspect);
                b.enabled=true;
            }
            if(view && !ownsCamera) before.Apply(view);
            Unlock(); var callback=exit; exit=null; cleared=null;
            if(destroyRoot) Destroy(gameObject);
            if(notify) callback?.Invoke();
        }
    }
}
