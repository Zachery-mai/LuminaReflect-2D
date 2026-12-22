// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.UI;
using static Lumina.LevelsUI.RuntimeUIBuilder;
using Motif = Lumina.LevelsUI.AstralGraphic.Motif;

namespace Lumina.LevelsUI
{
    /// <summary>远征航前演练。只操作示意星图，不写入任务、历史、提示或星砂进度。</summary>
    public sealed partial class GameplayHUD
    {
        private sealed class Lesson
        {
            internal readonly string Goal, Tip;
            internal readonly (string title, string prompt, string action)[] Steps;
            internal Lesson(string goal, string tip, params (string, string, string)[] steps)
            {
                Goal=goal;
                Tip=tip;
                Steps=steps;
            }
        }

        private static readonly Lesson[] Lessons = {
            new Lesson("先在星雾中唤醒信标，再把青光送到右侧接收器。","也可以拖动镜面上的白点微调角度。",
                ("找出信标","星雾遮住了遗迹。点击「扫描遗迹」，看看青光下方藏着什么。","扫描遗迹"),
                ("让青光向下","信标出现了！点左图下方的金环，镜面会自动转向。保持照射，直到信标亮起。","瞄准信标"),
                ("信标已点亮","接下来，点两面镜子之间的空白处，让青光向上。再点右侧接收器，完成最后一次反射。",null)),
            new Lesson("按顺序点亮五颗星，画出仙后座。","「预览星座」可以查看五颗星的连线顺序。",
                ("找金环，定方向","点左图金环中的星点。光束对准后，圆环会变绿。","瞄准星点"),
                ("确认这一笔","绿环表示已经瞄准。现在点「刻下星点」，把这颗星留在星图上。","刻下星点"),
                ("第一颗星已刻下","金环会移到下一颗星。前四颗都要瞄准后刻下，第五颗只要持续照亮就能完成星座。",null)),
            new Lesson("让青色分身守住开关，腾出主镜引导红光穿过闸门。","开启「自动封存」后，扫过同色开关就能留下分身。",
                ("和分身一起转动","实战中，拖动左侧主镜的白点，分身会跟着转。先试着让青光照到青色开关。","转动主镜"),
                ("留下分身","青色开关已亮。点「封存回响」，分身会重演你的操作，停在最后的位置。","封存回响"),
                ("试试独立转向","分身已经接管青光。再转一次主镜，看看红光能不能通过闸门。","转动主镜"),
                ("红光已穿过闸门","开关一直亮着！实战中还要调整下方两面镜子，把红光送到右上方的接收器。",null)),
            new Lesson("先后留下两个分身，让两道闸门同时保持开启。","可开启「自动封存」连续录制。录错时点「撤回一段」。",
                ("先留住青色分身","这里已经帮你对准了青色开关。先把这段动作封存，让青光守住第一道门。","封存回响"),
                ("转向第二个开关","现在主镜控制品红色分身。拖动主镜的白点，让品红光照到同色开关。","转动主镜"),
                ("两段回响接力","品红色开关已亮。再次封存，让第二个分身接管它。","封存回响"),
                ("两道闸门已开启","实战中先青后品红，各封存一次。等分身就位，再将红光引向下方，穿过两道门。",null)),
            new Lesson("控制两组联动镜，让两束光穿过虫洞，分别抵达对面的同色接收器。","「冻结从镜」能固定左上镜和右下镜，让两面主镜独立转动。",
                ("观察下方双镜","平行联动时，双镜同向旋转。两束光从相反方向入射，试试改用「镜像联动」。","镜像联动"),
                ("一面镜子，两束光","镜像联动时，双镜反向旋转。试着转动左下镜，让两束光一起向上。","转动左下镜"),
                ("双光束已对齐","接下来移动并旋转右侧轨道镜，控制上方双镜。两束光进入虫洞后，再转动出口瞄准同色接收器。",null)),
            new Lesson("用滤镜把白光变成蓝光，再翻折整块星图，接通金框内外的光路。","除左右翻折和顺时针旋转外，还能从顶部选择「上下翻折」。",
                ("改变星图朝向","金框里的镜子和墙会一起翻折。先试一次左右翻折，留意墙的位置。","左右翻折"),
                ("一起旋转","让蓝光从金框左上方进入，再从右下方射出。试试将整块星图转过一个直角。","顺时针转 90°"),
                ("框内光路已接通","实战中还要拖动蓝色滤镜，让它拦住白光。再调节框外的镜子，把蓝光送到右上方。",null)),
            new Lesson("先用青光接通航线，再驾驶星舰穿过两道风暴环。","「光轨跃迁」每局可用一次。跃过红环能省下护盾，但不会获得星砂。",
                ("沿青光启航","实战中要先把青光引到右上方的接收器。这里航线已接通，点「启航」试飞。","启航"),
                ("前方出现红环","直接穿过红环会失败。可以悬停等风暴消散，也可以开启护盾，直接穿过去。","悬停"),
                ("等红环变绿","悬停时风暴还在变化。等到光环变绿，再点「继续航行」。","继续航行"),
                ("安全通过","实战中，金色星芒亮起时开盾，穿过红环就能让护盾回充。还可以用跃迁越过风暴。",null)),
            new Lesson("把敌方红光反射回核心，抓住金环亮起的时机，击破三层装甲。","点顶部「星舰支援」可随时换打法。锁定后可「预备反击」一次，手动完美反击能获得星砂。",
                ("反射敌方红光","点左图的红色准星拦截星雷，星舰会帮你校准镜子。也可以手动调镜，让红光折回核心。","转动镜面"),
                ("等金环亮起","保持锁定，观察核心外圈。金环亮起时点击核心，或点「反击」。实战中可用「时间减速」延长反击时间。","反击"),
                ("击破一层装甲","星舰能帮你调镜。第一层点红色星雷，第二层按亮起的顺序点星，第三层追击金色弱点。每层都要锁定后反击。",null))
        };

        private LevelData briefedLevel;
        private RectTransform briefPanel;
        private AstralGraphic briefDiagram;
        private Button briefAction, briefShield, briefSkip, briefHit, briefSupport;
        private Text briefTitle, briefPrompt, briefCount, briefState, briefHint;
        private int lessonId, beat;
        private bool reviewing, safeWindow, shielded;
        private float beatTime;
        private Lesson CurrentLesson => Lessons[lessonId-1];
        private bool WaitingForRing => (lessonId==7 && beat==2) || (lessonId==8 && beat==1);

        /// <summary>沿用暂停与焦点管理。首次进入和切关时弹出，原地重置时沿用已看过的状态。</summary>
        private void OpenBriefing(bool review)
        {
            if (suspended || loader.Voyage==null || simulation.Rules.IsCleared) return;
            Suspend();
            reviewing=review;
            lessonId=flow.VoyageIndex;
            var panel=briefPanel=Modal(canvas,"Voyage briefing",1320,752);
            Label(panel,flow.Learning ? $"新手训练营    /    随堂演练     {flow.CurrentSubIndex:00}   ·   {TutorialAcademyCatalog.Count:00}" : $"星穹远征    /    航前演练     {lessonId:00}   ·   08",50,31,650,40,22,Gold,TextAnchor.MiddleLeft,true);
            Label(panel,"演练不计步，不消耗提示和技能",738,31,530,40,20,Muted,TextAnchor.MiddleRight);
            Label(panel,loader.Current.title+"   ·   "+loader.Current.chapter,47,76,1220,66,44,White,TextAnchor.MiddleLeft,true);
            Label(panel,CurrentLesson.Goal,50,148,1220,46,25,Cyan);
            var display=GlassPanel(panel,"Exercise chart",50,223,660,388,new Color32(7,17,39,255),Line,false);
            briefDiagram=AstralGraphic.Draw(display,"Practice",Motif.Brief,0,0,660,332,White);
            briefState=Label(display,"",15,332,630,42,22,Cyan,TextAnchor.MiddleCenter,true);
            briefHit=Clickable(Box(display,"BriefTarget",0,0,96,96,White),()=>AdvanceBrief(false),false,true);
            briefCount=Label(panel,"",759,222,320,43,22,Gold,TextAnchor.MiddleLeft,true);
            Tool(panel,"BriefRetry","重练",Motif.Reset,1102,216,166,54,()=>SetBeat(0),true);
            briefTitle=Label(panel,"",757,281,510,58,34,White,TextAnchor.MiddleLeft,true);
            briefPrompt=Label(panel,"",760,358,510,140,24,White,TextAnchor.UpperLeft);
            briefAction=ActionButton(panel,"BriefAction",760,514,244,76,()=>AdvanceBrief(false),true,"");
            briefShield=ActionButton(panel,"BriefShield",1024,514,244,76,()=>AdvanceBrief(true),false,"相位护盾");
            briefSupport=ActionButton(panel,"BriefSupport",760,514,244,76,()=>{
                Dismiss();
                ToggleSupport();
            },true,"星舰出战");
            briefSkip=Tool(panel,"BriefSkip","跳过演练",Motif.Forward,1024,637,244,74,Dismiss);
            Box(panel,"Divider",50,632,924,1,Line,false);
            briefHint=Label(panel,"",50,650,935,66,20,Muted);
            SetBeat(0);
            // 默认聚焦当前操作，键盘确认不会误触「重练」。
            if (UnityEngine.EventSystems.EventSystem.current && !UnityEngine.EventSystems.EventSystem.current.alreadySelecting)
                briefAction.Select();
        }

        private void SetBeat(int step)
        {
            beat=step;
            beatTime=0;
            safeWindow=false;
            if (beat==0) shielded=false;
            var (heading,prompt,action)=CurrentLesson.Steps[beat];
            bool done=action==null;
            if (flow.Learning && lessonId==3 && done)
                prompt="分身正在守门。练习中下方的两面镜子已经对准，只需用主镜将红光引向下方。";
            briefCount.text=done ? "演练完成" : $"操作    {beat+1:00}   /   {CurrentLesson.Steps.Length-1:00}";
            briefCount.color=done ? Emerald : Gold;
            briefTitle.text=heading;
            SetParagraph(briefPrompt,prompt);
            briefAction.gameObject.SetActive(!done);
            briefSupport.gameObject.SetActive(done && lessonId==8 && !reviewing);
            if (done && UnityEngine.EventSystems.EventSystem.current && !UnityEngine.EventSystems.EventSystem.current.alreadySelecting)
                briefSkip.Select();
            if (!done) ReplaceCaption(briefAction,action);
            briefShield.gameObject.SetActive(lessonId==7 && beat==1);
            ReplaceCaption(briefSkip,flow.Learning ? "返回练习" : reviewing ? "返回关卡" : !done ? "跳过演练" : lessonId==8 ? "手动出战" : "开始航段");
            SetParagraph(briefHint,"实战技巧    "+CurrentLesson.Tip);
            briefDiagram.LessonId=lessonId;
            briefDiagram.Beat=beat;
            briefDiagram.Shielded=shielded;
            var hit=briefDiagram.Hotspot;
            briefHit.gameObject.SetActive(hit!=Vector2.zero);
            if (hit!=Vector2.zero) ((RectTransform)briefHit.transform).anchoredPosition=new Vector2(hit.x,-hit.y);
            RefreshBriefSignal();
        }

        /// <summary>教学允许提前尝试。提前按下仅提示时机，安全窗口一直保留到本步操作成功。</summary>
        private void AdvanceBrief(bool shield)
        {
            if (!briefPanel || beat>=CurrentLesson.Steps.Length-1) return;
            if (WaitingForRing && !safeWindow)
            {
                briefState.text=lessonId==7 ? "风暴尚未消散，等绿环亮起再试" : "核心仍在蓄力，等金环亮起再试";
                return;
            }
            shielded=shield && lessonId==7 && beat==1;
            SetBeat(beat+(shielded ? 2 : 1));
        }

        private void TickBriefing()
        {
            if (!WaitingForRing || safeWindow) return;
            beatTime+=Time.unscaledDeltaTime;
            if (beatTime<1.55f) return;
            safeWindow=true;
            RefreshBriefSignal();
        }

        private void RefreshBriefSignal()
        {
            briefDiagram.Ready=safeWindow;
            briefDiagram.SetVerticesDirty();
            briefState.color=safeWindow ? Gold : Cyan;
            switch (lessonId)
            {
                case 1: briefState.text=beat==0 ? "星雾覆盖中" : beat==1 ? "点击金环中的信标" : "信标已唤醒   ·   下一步向上反射"; break;
                case 2: briefState.text=beat==0 ? "点击金环中的第一颗星" : beat==1 ? "瞄准成功   ·   可以刻下星点" : "星点已刻下   ·   金环已移动"; break;
                case 3:
                case 4: briefState.text=beat==3 ? (lessonId==3 ? "分身守门   ·   红光通过" : "两个分身已就位") :
                        lessonId==3 ? (beat==0 ? "主镜与青色分身联动" : beat==1 ? "青色开关已亮" : "青色分身已就位") :
                        (beat==0 ? "青色开关已亮" : beat==1 ? "第一道闸门已开启" : "品红色开关已亮"); break;
                case 5: briefState.text=beat==0 ? "平行联动   ·   同向转动" : beat==1 ? "镜像联动   ·   反向转动" : "两束光同时向上"; break;
                case 6: briefState.text=beat==0 ? "初始星图" : beat==1 ? "已左右翻折" : "蓝光从右下方射出"; break;
                case 7: briefState.text=beat==0 ? "航线已接通" : beat==1 ? "风暴来袭   ·   选择应对方式" :
                    beat==2 ? (safeWindow ? "绿环亮起   ·   继续航行" : "悬停中   ·   等待风暴消散") :
                    shielded ? "护盾抵挡了风暴" : "成功穿过绿环"; break;
                default: briefState.text=beat==0 ? "点红色准星拦截星雷，或转动镜面" : beat==2 ? "反击命中   ·   装甲剩余两层" :
                    safeWindow ? "金环已亮   ·   现在反击" : "红光已锁定   ·   核心蓄力中"; break;
            }
        }
    }
}
