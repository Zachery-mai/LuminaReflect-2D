// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using Lumina.GameplayLogic;
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;

namespace Lumina.LevelsUI
{
    /// <summary>主菜单与设置。第一次进入、继续闯关和章节选择共用持久化进度。</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuUI : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform home,settings;
        private LevelSelectUI select;
        private GameFlowManager flow;
        private Button play;
        private Text progress;
        private readonly InputAdapter keys = new InputAdapter();

        private void OnEnable()
        {
            if (!canvas) return;
            canvas.gameObject.SetActive(true);
            if (home.gameObject.activeSelf) ShowHome(); else ShowSelection();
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
            canvas = CreateCanvas(transform,"Main menu canvas");
            Backdrop(canvas,"Backdrop",Ink).SetAsFirstSibling();
            var frame = Frame(canvas);
            home = Rect(frame,"Home",0,0,1920,1080);
            Box(home,"Header rule",88,123,1744,2,Line,false);
            Box(home,"Optical mark",90,58,6,31,Cyan,false);
            Label(home,"LUMINA REFLECT",114,36,530,72,29,White,TextAnchor.MiddleLeft,true);
            ActionButton(home,"设置",1506,42,142,55,OpenSettings);
            ActionButton(home,"退出",1662,42,166,55,Application.Quit);

            Label(home,"二维光学解谜",103,249,600,57,29,Cyan);
            Label(home,"光迹解谜",95,309,765,150,111,White,TextAnchor.MiddleLeft,true);
            Label(home,"旋转镜面，改变光路。\n让每一束光抵达它的目标。",105,492,665,113,30,Muted);
            play = ActionButton(home,"开始游戏",105,660,353,88,flow.ContinueGame,true);
            ActionButton(home,"关卡选择",477,660,246,88,ShowSelection);
            ActionButton(home,"算法实验室",105,773,618,75,flow.OpenLab);
            var plate = Rect(home,"Optical path diagram",846,194,1000,690).gameObject.AddComponent<MenuOpticsGraphic>();
            plate.raycastTarget = false;
            Box(home,"Footer rule",88,937,1744,2,Line,false);
            Label(home,"4 章  /  12 关",100,955,430,64,24,Muted);
            progress = Label(home,"",1175,955,645,64,24,Muted,TextAnchor.MiddleRight);
            if (!TryGetComponent(out select)) select = gameObject.AddComponent<LevelSelectUI>();
            select.Build(frame,flow,ShowHome);
            if (flow.StartInLevelSelect) ShowSelection(); else ShowHome();
        }

        private void ShowHome()
        {
            select.Hide();
            home.gameObject.SetActive(true);
            int done = 0;
            for (int n=1;n<=12;n++) if (flow.Save.GetStars(n)>0) done++;
            progress.text = "已完成  " + done.ToString("00") + "  /  12";
            ReplaceCaption(play,flow.Save.HasProgress ? "继续游戏" : "开始游戏");
        }
        private void ShowSelection()
        {
            home.gameObject.SetActive(false);
            select.Show();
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
        private void OpenSettings()
        {
            if (settings) return;
            settings = Modal(canvas,"Settings",824,604);
            var panel = settings;
            Label(panel,"设置",48,28,500,83,51,White,TextAnchor.MiddleLeft,true);
            Label(panel,"音效音量",50,146,205,63,27,White);
            var percent = Label(panel,"",668,146,104,63,27,Cyan,TextAnchor.MiddleRight);
            var sliderRoot = Rect(panel,"Volume",274,146,371,66);
            sliderRoot.gameObject.AddComponent<Image>().color = Color.clear;
            var track = Box(sliderRoot,"Track",0,28,371,10,Line,false);
            var fill = Box(track,"Volume fill",0,0,0,0,Cyan,false);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handleArea = Rect(sliderRoot,"Handle travel",0,15,371,36);
            var handle = Box(handleArea,"Handle",0,0,14,0,White);
            handle.pivot = Vector2.one*.5f;
            var slider = sliderRoot.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            slider.value = flow.Save.Volume;
            percent.text = Mathf.RoundToInt(slider.value*100)+"%";
            slider.onValueChanged.AddListener(value => {
                flow.Save.Volume = value;
                percent.text = Mathf.RoundToInt(value*100)+"%";
            });
            Box(panel,"Divider",50,226,724,2,Line,false);
            Label(panel,"角度吸附",50,245,391,62,28,White);
            Label(panel,"旋转手柄默认对齐至角度刻度",50,302,470,47,21,Muted);
            Button snap = null;
            snap = ActionButton(panel,EnabledCaption(flow.Save.SnapEnabled),602,255,170,63,() => {
                flow.Save.SnapEnabled = !flow.Save.SnapEnabled;
                ReplaceCaption(snap,EnabledCaption(flow.Save.SnapEnabled));
            });
            Box(panel,"Divider",50,365,724,2,Line,false);
            Label(panel,"性能遥测",50,380,391,62,28,White);
            Label(panel,"游戏内显示追踪耗时与缓存命中率",50,438,535,47,21,Muted);
            Button telemetry = null;
            telemetry = ActionButton(panel,EnabledCaption(flow.Save.TelemetryEnabled),602,393,170,63,() => {
                flow.Save.TelemetryEnabled = !flow.Save.TelemetryEnabled;
                ReplaceCaption(telemetry,EnabledCaption(flow.Save.TelemetryEnabled));
            });
            ActionButton(panel,"完成",600,508,172,65,CloseSettings,true);
        }
        private static string EnabledCaption(bool value) => value ? "已开启" : "已关闭";
    }

    /// <summary>用 uGUI 网格直接绘制光学台上的分光、镜面、滤片和靶心，无贴图依赖。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class MenuOpticsGraphic : MaskableGraphic
    {
        public MenuOpticsGraphic() { useLegacyMeshGeneration=false; }
        private VertexHelper mesh;
        private float left,top,sx,sy;
        private Vector2 P(Vector2 p) => new Vector2(left+p.x*sx,top-p.y*sy);
        private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
        {
            int i=mesh.currentVertCount;
            mesh.AddVert(P(a),tint,Vector2.zero); mesh.AddVert(P(b),tint,Vector2.zero);
            mesh.AddVert(P(c),tint,Vector2.zero); mesh.AddVert(P(d),tint,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
        }
        private void Stroke(Vector2 a,Vector2 b,float width,Color tint)
        {
            Vector2 dir=(b-a).normalized;
            Vector2 n=new Vector2(-dir.y,dir.x)*width*.5f;
            Quad(a-n,b-n,b+n,a+n,tint);
        }
        private void Stroke(float x,float y,float xx,float yy,float width,Color tint) =>
            Stroke(new Vector2(x,y),new Vector2(xx,yy),width,tint);
        private void Beam(float x,float y,float xx,float yy,Color tint)
        {
            var glow=tint; glow.a=.07f;
            Stroke(x,y,xx,yy,19,glow); glow.a=.22f; Stroke(x,y,xx,yy,8,glow);
            Stroke(x,y,xx,yy,2.9f,tint); Stroke(x,y,xx,yy,1,Color.Lerp(tint,White,.7f));
        }
        private void Ring(float x,float y,float radius,float width,Color tint)
        {
            Vector2 last=new Vector2(x+radius,y);
            for (int n=1;n<=64;n++)
            {
                float a=n*(2*Mathf.PI/64);
                Vector2 next=new Vector2(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius);
                Stroke(last,next,width,tint); last=next;
            }
        }
        private void Target(float x,float y,Color tint)
        {
            Ring(x,y,30,3,RuntimeUIBuilder.Line); Ring(x,y,21,2,tint); Ring(x,y,9,3,tint);
            Stroke(x-4,y,x+4,y,8,White);
        }
        private void Mirror(float x,float y,bool split)
        {
            Vector2 a=new Vector2(x-60,y+60),b=new Vector2(x+60,y-60);
            Stroke(a,b,19,new Color32(45,72,86,255));
            Stroke(a+new Vector2(-6,-6),b+new Vector2(-6,-6),2.8f,split ? Cyan : White);
            for(int n=0;n<10;n++)
            {
                var p=Vector2.Lerp(a,b,(n+.5f)/10);
                Stroke(p+Vector2.left*5,p+Vector2.up*6,1.5f,Muted);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh=vh;
            var rect=rectTransform.rect;
            left=rect.xMin; top=rect.yMax; sx=rect.width/1000f; sy=rect.height/690f;
            Quad(new Vector2(0,0),new Vector2(1000,0),new Vector2(1000,690),new Vector2(0,690),
                new Color32(12,25,40,255));
            for(int x=30;x<1000;x+=47) Stroke(x,0,x,690,.9f,new Color32(31,54,65,166));
            for(int y=21;y<690;y+=47) Stroke(0,y,1000,y,.9f,new Color32(31,54,65,166));
            for(int x=30;x<1000;x+=94) for(int y=21;y<690;y+=94)
            {
                Stroke(x-3,y,x+3,y,1,Line); Stroke(x,y-3,x,y+3,1,Line);
            }
            var red=new Color32(255,146,116,255);
            Stroke(65,445,135,445,41,Card); Stroke(76,445,128,445,22,Line);
            Stroke(121,445,141,445,28,White);
            Beam(143,445,370,445,White); Beam(370,445,370,183,White); Beam(370,183,626,183,White);
            Beam(370,445,627,445,White); Beam(627,445,877,445,red);
            Beam(626,183,877,183,Cyan);
            Mirror(370,445,true); Mirror(370,183,false);
            foreach(float y in new[]{183f,445f})
            {
                Color tint=y<200 ? Cyan : (Color)red;
                Stroke(626,y-34,626,y+34,14,Line); Stroke(626,y-34,626,y+34,4,tint);
                Target(905,y,tint);
            }
            for(int k=0;k<4;k++)
            {
                float x=k%2==0?1:999,y=k<2?1:689;
                Stroke(x,y,x+(x<5?29:-29),y,2,Muted);
                Stroke(x,y,x,y+(y<5?29:-29),2,Muted);
            }
            mesh=null;
        }
    }
}
