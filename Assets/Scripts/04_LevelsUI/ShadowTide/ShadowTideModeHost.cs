// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.GameplayLogic.ShadowTide;
using Lumina.RenderingVFX;
using Lumina.RenderingVFX.ShadowTide;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace Lumina.LevelsUI.ShadowTide
{
    /// <summary>暗影潮汐的独立运行入口；持有战役、工作相机、渲染器及可逆的场景挂起记录。</summary>
    public sealed class ShadowTideModeHost : UnityEngine.MonoBehaviour
    {
        public const int MaxCampaignWaves = 12;
        public const int ArchetypeCount = 3;
        public int CurrentWave { get; private set; }
        public float CoreShield { get; private set; }
        public bool IsVictory { get; private set; }
        public bool IsGameOver { get; private set; }
        public bool IsAwaitingRelicChoice { get; private set; }
        public static ShadowTideModeHost ActiveInstance { get; private set; }
        public ShadowTideCampaign Simulation { get; private set; }
        public bool IsMathOverlayVisible { get; private set; }
        public bool IsTacticalPaused { get; private set; }
        public bool TacticalGuideVisible { get; private set; }
        internal int DraftPreview { get; private set; }
        public int Score => Simulation.Field.Score;
        internal int Selected { get; private set; } = -1;
        internal Camera View { get; private set; }
        readonly Dictionary<Behaviour,bool> components = new Dictionary<Behaviour,bool>();
        readonly Dictionary<GameObject,bool> objects = new Dictionary<GameObject,bool>();
        readonly List<(Transform node,Transform parent,int sibling)> eventParents =
            new List<(Transform,Transform,int)>();
        readonly InputAdapter input = new InputAdapter();
        Camera original;
        Vector3 position;
        Quaternion rotation;
        bool orthographic, disposed, dragging, aiming, rotating;
        float size, previousAngle;
        int mask;
        CameraClearFlags flags;
        Color background;
        Vector2 dragOffset;
        ShadowTideRenderer graphics;
        ShadowTideSimulation clock;
        ShadowTideHud hud;
        System.Action exit;
        System.Action<int,int,int> cleared;

        /// <summary>替换旧模式并直接进入第一波；退出回调只响应玩家返回菜单操作。</summary>
        public static ShadowTideModeHost Launch(
            int archetypeIndex,
            System.Action onExitToMenu,
            System.Action<int, int, int> onWaveOrRunCleared = null)
        {
            if (ActiveInstance != null) ActiveInstance.Shutdown();
            var host = new GameObject("ShadowTide Root").AddComponent<ShadowTideModeHost>();
            ActiveInstance = host;
            try
            {
                host.exit = onExitToMenu; host.cleared = onWaveOrRunCleared;
                host.Setup(archetypeIndex); return host;
            }
            catch { host.Shutdown(); throw; }
        }

        void Setup(int archetype)
        {
            original = Camera.main;
            if (original)
            {
                position=original.transform.position; rotation=original.transform.rotation; orthographic=original.orthographic;
                size=original.orthographicSize; flags=original.clearFlags; mask=original.cullingMask; background=original.backgroundColor;
            }
            SuspendScene();
            View=original;
            if (!View || !View.isActiveAndEnabled)
            {
                var go=new GameObject("ShadowTide Camera"); go.transform.SetParent(transform,false);
                go.tag="MainCamera"; View=go.AddComponent<Camera>();
            }
            int used=0;
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) used |= 1 << renderer.gameObject.layer;
            int layer=31; while (layer>0 && (used & (1<<layer))!=0) layer--;
            View.transform.SetPositionAndRotation(new Vector3(0,0,-10),Quaternion.identity);
            View.orthographic=true; FitCamera(); View.backgroundColor=new Color(.016f,.022f,.048f,1);
            View.clearFlags=CameraClearFlags.SolidColor; View.cullingMask=1<<layer;
            clock=gameObject.AddComponent<ShadowTideSimulation>();
            clock.Initialize(archetype); Simulation=clock.Campaign;
            Simulation.Cleared+=OnCleared;
            graphics=gameObject.AddComponent<ShadowTideRenderer>(); graphics.Initialize();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>()) renderer.gameObject.layer=layer;
            hud=new ShadowTideHud(this); Present();
        }

        void FitCamera() => View.orthographicSize=Mathf.Max(10.6f,15f/Mathf.Max(.1f,View.aspect));

        void Save(Behaviour b)
        {
            if (!components.ContainsKey(b)) components.Add(b,b.enabled);
        }
        void Save(GameObject go)
        {
            if (!objects.ContainsKey(go)) objects.Add(go,go.activeSelf);
        }

        void SuspendScene()
        {
            foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (b is LevelLoader || b is GameplayHUD || b is VictoryPanelUI || b is OpticalInputController ||
                    b is LaserBeamRenderer || b is SceneVisualStyler || b is CGMathOverlayRenderer ||
                    b is LaserSimulationManager || b is CameraJuiceController || b is OpticalBenchFraming || b is MainMenuUI)
                    Save(b);
                if (b is LevelLoader loader)
                    foreach (Transform child in loader.transform) Save(child.gameObject);
            }
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if (canvas.GetComponent<EventSystem>()) Save(canvas);
                else Save(canvas.gameObject);
            }
            // 有些场景把 EventSystem 放在 Canvas 或关卡节点之下。移出即将隐藏的层级，
            // 保留同一输入模块和选中状态，归还场景时按原兄弟顺序放回。
            foreach (var events in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
            {
                var node=events.transform;
                objects.Remove(node.gameObject);
                for(var parent=node.parent;parent;parent=parent.parent)
                {
                    if(!objects.ContainsKey(parent.gameObject)) continue;
                    eventParents.Add((node,node.parent,node.GetSiblingIndex()));
                    node.SetParent(null,false);
                    break;
                }
            }
            foreach (var entry in components) if(entry.Key) entry.Key.enabled=false;
            foreach (var entry in objects) if(entry.Key && entry.Value) entry.Key.SetActive(false);
        }

        void Sync()
        {
            CurrentWave=Simulation.Wave; CoreShield=Simulation.Field.Shield; IsVictory=Simulation.Victory;
            IsGameOver=Simulation.Defeated; IsAwaitingRelicChoice=Simulation.Choosing;
        }

        void OnCleared(int wave,int stars,int score) { Sync(); cleared?.Invoke(wave,stars,score); }
        void Present()
        {
            if (disposed) return;
            Sync(); graphics.Draw(Simulation,IsMathOverlayVisible,Selected);
            graphics.DrawGuide(Simulation,TacticalGuideVisible,Selected,DraftPreview); hud.Refresh();
        }

        /// <summary>显示或关闭战术建议，保留当前瞄准、战斗时钟与评分。</summary>
        public void ToggleTacticalGuide()
        {
            if (disposed) return;
            TacticalGuideVisible=!TacticalGuideVisible; Present();
        }

        internal void PreviewChoice(int slot)
        {
            if (!Simulation.Choosing || DraftPreview==slot) return;
            DraftPreview=slot;
            if (TacticalGuideVisible) Present();
        }

        public void SelectRelicChoice(int choiceSlot)
        {
            if (disposed || !Simulation.Choosing || (uint)choiceSlot>=3) return;
            int next=Simulation.Field.Relics.Count;
            Simulation.Choose(choiceSlot); Selected=next; DraftPreview=0; Present();
        }

        /// <summary>按固定步长推进；选择、终局和战术暂停均构成明确的步进屏障。</summary>
        public void StepBattle(int steps, float fixedDt = 0.02f)
        {
            if (disposed || steps<=0 || !(fixedDt>0) || float.IsInfinity(fixedDt)) return;
            if (!Blocked) clock.Advance(steps,fixedDt);
            Present();
        }

        bool Blocked => Simulation.Choosing || Simulation.Victory || Simulation.Defeated || IsTacticalPaused;

        public void ToggleMathOverlay() { if(!disposed) { IsMathOverlayVisible=!IsMathOverlayVisible; Present(); } }
        internal void Pause()
        {
            if(Simulation.Choosing || Simulation.Victory || Simulation.Defeated) return;
            IsTacticalPaused=!IsTacticalPaused; clock.ResetClock(); Present();
        }
        internal void SwitchCore(int core) { Simulation.SetArchetype(core); Simulation.ResumeCruise(); Present(); }
        internal void Select(int index) { Selected=index; Present(); }
        internal void Rotate(float delta) { Simulation.Field.RotateRelic(Selected,delta); Simulation.Refresh(); Present(); }
        internal void Endless() { Simulation.ContinueEndless(); Present(); }
        internal void Retry() { Launch(Simulation.Archetype,exit,cleared); }
        internal void Exit() { var callback=exit; Shutdown(); callback?.Invoke(); }

        void Update()
        {
            FitCamera();
            var f=input.ReadFrame();
            if(f.Tab) ToggleMathOverlay();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            if(Keyboard.current!=null && Keyboard.current.spaceKey.wasPressedThisFrame) Pause();
#else
            if(Input.GetKeyDown(KeyCode.Space)) Pause();
#endif
            if(!Simulation.Choosing && !Simulation.Victory && !Simulation.Defeated) Pointer(f);
            if(Blocked) return;
            if(clock.AdvanceFrame(Time.unscaledDeltaTime)) Present();
        }

        void Pointer(OpticalInputFrame f)
        {
            if(f.LeftUp || !f.LeftHeld) { dragging=false; aiming=false; }
            if(f.RightUp || !f.RightHeld) rotating=false;
            if(f.E || f.RightArrow) Rotate(15);
            if(f.Q || f.LeftArrow) Rotate(-15);
            if(!f.HasMouse || hud.BlocksPointer(f.MousePosition)) return;
            Vector2 p=View.ScreenToWorldPoint(new Vector3(f.MousePosition.x,f.MousePosition.y,-View.transform.position.z));
            var parts=Simulation.Field.Relics;
            if(f.LeftDown || f.RightDown)
            {
                int nearest=-1; float best=.98f*.98f;
                for(int i=0;i<parts.Count;i++)
                {
                    float sq=(parts[i].Position-p).sqrMagnitude;
                    if(sq<=best) { best=sq; nearest=i; }
                }
                if(nearest>=0)
                {
                    Selected=nearest; dragOffset=parts[nearest].Position-p;
                    dragging=f.LeftDown; rotating=f.RightDown;
                    previousAngle=Angle(p-parts[nearest].Position);
                }
                else if(p.sqrMagnitude<1.05f && f.LeftDown) { Selected=-1; aiming=true; }
            }
            bool changed=false;
            if(Selected>=0)
            {
                if(dragging && f.LeftHeld) { Simulation.Field.MoveRelic(Selected,p+dragOffset); changed=true; }
                if(rotating && f.RightHeld)
                {
                    float a=Angle(p-parts[Selected].Position);
                    Simulation.Field.RotateRelic(Selected,Mathf.DeltaAngle(previousAngle,a)); previousAngle=a; changed=true;
                }
                if(Mathf.Abs(f.Scroll)>.001f) { Simulation.Field.RotateRelic(Selected,Mathf.Sign(f.Scroll)*15); changed=true; }
            }
            if(aiming && f.LeftHeld) { Simulation.SetAim(p); Present(); }
            else if(changed || f.RightDown || f.LeftDown) { Simulation.Refresh(); Present(); }
        }

        static float Angle(Vector2 d) => Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;

        /// <summary>先恢复场景及相机，再立即隐藏运行根对象；重复调用没有副作用。</summary>
        public void Shutdown()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            if(disposed) return;
            Restore();
            if(Application.isPlaying) { gameObject.SetActive(false); Destroy(gameObject); }
            else DestroyImmediate(gameObject);
        }

        void Restore()
        {
            disposed=true;
            if(Simulation!=null) Simulation.Cleared-=OnCleared;
            if(graphics) graphics.Dispose();
            foreach(var entry in components) if(entry.Key) entry.Key.enabled=entry.Value;
            foreach(var entry in objects) if(entry.Key) entry.Key.SetActive(entry.Value);
            for(int i=eventParents.Count-1;i>=0;i--)
            {
                var entry=eventParents[i];
                if(!entry.node || !entry.parent) continue;
                entry.node.SetParent(entry.parent,false); entry.node.SetSiblingIndex(entry.sibling);
            }
            if(original)
            {
                original.transform.SetPositionAndRotation(position,rotation); original.orthographic=orthographic;
                original.orthographicSize=size; original.clearFlags=flags; original.cullingMask=mask; original.backgroundColor=background;
            }
        }

        void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            if(disposed) return;
            Restore();
            // 单独移除宿主组件也要回收仍在场景里的相机、Canvas 和整棵模式层级。
            if(gameObject.activeInHierarchy)
            {
                if(Application.isPlaying) { gameObject.SetActive(false); Destroy(gameObject); }
                else DestroyImmediate(gameObject);
            }
        }
    }
}
