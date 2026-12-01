// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>关卡 HUD、教学、遥测与暂停。暂停和结算期间隔离世界输入，恢复时还原原有时钟与视图。</summary>
    [DefaultExecutionOrder(310),DisallowMultipleComponent,RequireComponent(typeof(LevelLoader),typeof(VictoryPanelUI))]
    public sealed class GameplayHUD : MonoBehaviour
    {
        private readonly InputAdapter keys=new InputAdapter();
        private Canvas canvas;
        private RectTransform frame,tutorial,telemetry,pause;
        private Text number,title,reflectionText,segmentsText,movesText,chargeText,teaching,diagnostics;
        private RectTransform chargeFill;
        private Button undo,redo;
        private LevelLoader loader;
        private LaserSimulationManager simulation;
        private GameFlowManager flow;
        private OpticalInputController worldInput;
        private CGMathOverlayRenderer overlay;
        private VictoryPanelUI victory;
        private Func<Vector2,bool> previousPointerBlock,blockWorld;
        private int lastReflections=-1,lastSegments=-1,lastMoves=-1,lastCharge=-1,lastTargets=-1;
        private bool suspended,wasInputActive,wasOverlayActive,wasOverlayVisible;
        private float previousTimeScale,nextTelemetryRefresh;
        public bool IsPaused => pause;
        public bool TelemetryVisible => telemetry && telemetry.gameObject.activeSelf;

        private void Start()
        {
            flow=GameFlowManager.Instance;
            loader=GetComponent<LevelLoader>();
            simulation=loader.Simulation;
            worldInput=GetComponent<OpticalInputController>();
            overlay=GetComponent<CGMathOverlayRenderer>();
            victory=GetComponent<VictoryPanelUI>() ?? gameObject.AddComponent<VictoryPanelUI>();
            canvas=CreateCanvas(transform,"Gameplay HUD");
            frame=Frame(canvas);

            var header=Box(frame,"Status",42,18,1836,87,Surface);
            Box(header,"Accent",0,0,5,87,Cyan,false);
            number=Label(header,"",23,9,142,69,23,Cyan);
            title=Label(header,"",169,7,428,71,39,White,TextAnchor.MiddleLeft,true);
            reflectionText=Metric(header,619,"反射");
            segmentsText=Metric(header,811,"光段");
            movesText=Metric(header,1003,"步数");
            Label(header,"目标充能",1225,4,160,76,24,Muted);
            chargeText=Label(header,"",1580,3,224,50,22,White,TextAnchor.MiddleRight);
            var track=Box(header,"Charge track",1394,57,408,8,Line,false);
            chargeFill=Box(track,"Charge fill",0,0,0,8,Cyan,false);

            tutorial=Box(frame,"Teaching",42,123,964,69,Surface,false);
            teaching=Label(tutorial,"",22,0,859,69,22,White);
            ActionButton(tutorial,"关闭",882,8,71,53,() => tutorial.gameObject.SetActive(false));
            telemetry=Box(frame,"Telemetry",42,734,455,223,Surface,false);
            Box(telemetry,"Accent",0,0,4,223,Cyan,false);
            Label(telemetry,"性能遥测",22,13,289,53,28,White,TextAnchor.MiddleLeft,true);
            diagnostics=Label(telemetry,"",23,68,410,141,23,Muted,TextAnchor.UpperLeft);
            telemetry.gameObject.SetActive(flow.Save.TelemetryEnabled);

            var bar=Box(frame,"Actions",42,978,1836,81,Surface);
            undo=ActionButton(bar,"撤销",12,10,142,61,() => simulation.History.Undo());
            redo=ActionButton(bar,"重做",166,10,142,61,() => simulation.History.Redo());
            ActionButton(bar,"重置   R",320,10,185,61,Replay);
            ActionButton(bar,"幽灵提示",517,10,205,61,() => loader.ShowHint());
            ActionButton(bar,"原理视图   Tab",928,10,287,61,() => { if(overlay) overlay.Toggle(); });
            ActionButton(bar,"遥测   F1",1227,10,260,61,ToggleTelemetry);
            ActionButton(bar,"暂停   Esc",1499,10,325,61,TogglePause);

            blockWorld=BlocksWorld;
            Subscribe();
            if(loader.Current!=null) Loaded(loader.Current);
        }

        private static Text Metric(Transform parent,float x,string caption)
        {
            Box(parent,"Divider",x-15,19,2,49,Line,false);
            Label(parent,caption,x,8,83,66,23,Muted);
            return Label(parent,"0",x+74,4,84,74,34,White,TextAnchor.MiddleLeft,true);
        }
        private bool BlocksWorld(Vector2 screen) => suspended || PointerOverUI(screen) ||
            (previousPointerBlock!=null && previousPointerBlock(screen));

        private void Subscribe()
        {
            loader.LevelLoaded+=Loaded;
            simulation.OnLevelCleared+=Cleared;
            if(worldInput)
            {
                previousPointerBlock=worldInput.PointerBlocked;
                worldInput.PointerBlocked=blockWorld;
            }
        }
        private void OnEnable()
        {
            if (!canvas) return;
            canvas.gameObject.SetActive(true);
            Subscribe();
            if(loader.Current!=null) Loaded(loader.Current);
        }
        private void OnDisable()
        {
            if (!canvas) return;
            loader.LevelLoaded-=Loaded;
            simulation.OnLevelCleared-=Cleared;
            if (worldInput && worldInput.PointerBlocked==blockWorld) worldInput.PointerBlocked=previousPointerBlock;
            previousPointerBlock=null;
            Dismiss();
            canvas.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            if (canvas) Remove(canvas.gameObject);
        }
        private void Loaded(LevelData level)
        {
            Dismiss();
            number.text=level.id.ToString("00")+"  /  12";
            title.text=level.title;
            teaching.text=level.tutorial;
            tutorial.gameObject.SetActive(!string.IsNullOrWhiteSpace(teaching.text));
            telemetry.gameObject.SetActive(flow.Save.TelemetryEnabled);
            nextTelemetryRefresh=0f;
            lastCharge=lastReflections=lastMoves=lastTargets=lastSegments=-1;
            if (simulation.Rules.LastClear is LevelClearStats result) Cleared(result);
        }
        private void Update()
        {
            if(!canvas) return;
            var input=keys.ReadFrame();
            if(input.Escape && !victory.IsOpen) TogglePause();
            if(input.F1 && !suspended) ToggleTelemetry();
        }
        private void LateUpdate()
        {
            if(!simulation || !canvas) return;
            var stats=simulation.LastResult?.Stats;
            Counter(ref lastReflections,stats?.ReflectionCount ?? 0,reflectionText);
            Counter(ref lastSegments,stats?.TotalSegments ?? 0,segmentsText);
            Counter(ref lastMoves,simulation.History.MoveCount,movesText);
            undo.interactable=simulation.History.CanUndo;
            redo.interactable=simulation.History.CanRedo;

            int targets=0,charged=0;
            float progress=0;
            for(int i=0;i<simulation.Receivers.Count;i++)
            {
                var receiver=simulation.Receivers[i];
                if(!receiver.RequiredForClear) continue;
                targets++;
                if(receiver.IsCharged) charged++;
                progress+=receiver.ChargeProgress;
            }
            int percent=targets==0 ? 0 : Mathf.RoundToInt(100*progress/targets);
            int targetState=targets*100+charged;
            if(percent!=lastCharge || targetState!=lastTargets)
            {
                lastCharge=percent; lastTargets=targetState;
                chargeText.text=charged+" / "+targets+"     "+percent+"%";
                chargeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,408*percent/100f);
            }
            if(TelemetryVisible && Time.unscaledTime>=nextTelemetryRefresh)
            {
                nextTelemetryRefresh=Time.unscaledTime+.17f;
                diagnostics.text=(simulation.Backend==TraceBackend.Physics2D ? "Physics2D" : "Analytical2D")+
                    "    "+simulation.LastTraceTimeUs.ToString("F1")+" µs\n缓存命中   "+simulation.CacheHitRate.ToString("P1")+
                    "\n重算帧   "+simulation.RecomputedFrames+" / "+simulation.TotalFrames;
            }
        }
        private static void Counter(ref int old,int value,Text label)
        {
            if(old==value) return;
            old=value; label.text=value.ToString();
        }
        public void ToggleTelemetry()
        {
            bool show=!TelemetryVisible;
            telemetry.gameObject.SetActive(show);
            flow.Save.TelemetryEnabled=show;
            nextTelemetryRefresh=0f;
        }
        private void Suspend()
        {
            if(suspended) return;
            suspended=true;
            previousTimeScale=Time.timeScale;
            wasOverlayActive=overlay && overlay.enabled;
            wasOverlayVisible=wasOverlayActive && overlay.IsVisible;
            wasInputActive=worldInput && worldInput.enabled;
            if(wasOverlayActive) overlay.enabled=false;
            if(wasInputActive) worldInput.enabled=false;
            Time.timeScale=0f;
        }
        private void Dismiss()
        {
            if(pause) Remove(pause.parent.gameObject);
            pause=null;
            if(victory) victory.Hide();
            if(!suspended) return;
            suspended=false;
            Time.timeScale=previousTimeScale;
            if(worldInput && wasInputActive) worldInput.enabled=true;
            if(overlay && wasOverlayActive)
            {
                overlay.enabled=true;
                if(wasOverlayVisible && overlay.isActiveAndEnabled) overlay.SetVisible(true);
            }
        }
        public void TogglePause()
        {
            if(victory.IsOpen) return;
            if(pause) { Dismiss(); return; }
            Suspend();
            pause=Modal(canvas,"Pause",750,518);
            Label(pause,"已暂停",52,28,629,104,66,White,TextAnchor.MiddleLeft,true);
            Label(pause,loader.Current?.title ?? "",55,146,626,42,27,Cyan);
            ActionButton(pause,"继续游戏",54,222,640,76,Dismiss,true);
            ActionButton(pause,"重新开始",54,320,302,70,Replay);
            ActionButton(pause,"返回选关",375,320,319,70,Chapters);
            ActionButton(pause,"主菜单",54,408,640,66,() => { Dismiss(); flow.OpenMainMenu(); });
        }
        private void Cleared(LevelClearStats stats)
        {
            var level=loader.Current;
            if(level==null) return;
            if(pause) Dismiss();
            Suspend();
            victory.Show(canvas,level,stats,stats.ReflectionCount,
                () => { Dismiss(); flow.OpenGameplay(level.id+1); },Replay,Chapters);
        }
        private void Replay() { Dismiss(); loader.ResetLevel(); }
        private void Chapters() { Dismiss(); flow.OpenLevelSelect(); }
    }
}
