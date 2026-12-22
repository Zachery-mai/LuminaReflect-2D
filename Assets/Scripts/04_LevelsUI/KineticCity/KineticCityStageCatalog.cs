// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using Lumina.OpticsCore;
using Lumina.GameplayLogic.KineticCity;

namespace Lumina.LevelsUI.KineticCity
{
    /// <summary>三个扇区的实验台施工图。坐标为世界米，角度表示镀膜面法线方向。</summary>
    public static class KineticCityStageCatalog
    {
        public static readonly string[] Titles = { "00 · 动力机关自由沙盒", "01 · 扬帆推镜入位",
            "02 · 双帆光压差速配平", "03 · 自遮挡往复光学活塞", "04 · 融冰动态变角扫射双锁",
            "05 · 烧冰注水连通器抬升双浮镜", "06 · 双金属热弯聚光熔断吊索",
            "07 · 风车开闸接力太阳帆", "08 · 熔断落体棱镜触发融冰浮台", "09 · 永动机关城终极八连环大考" };
        public static readonly string[] Briefs = { "选择元件拖动，拖动金环或按 Q / E 转动。点火后仍可改装。",
            "让入口红光照上太阳帆，把车载副镜送入竖直探测束。", "调整两面镜，将分支光分别送上双轨，同时移开两道窗口挡片。",
            "将光送向斜帆。行程凸轮翻转偏转翼，配重回程后再度进光。交替触发四次切换。",
            "照热冰晶。斜面消融使折射束扫过第一锁，融穿后直射第二锁。",
            "从左腔注入融水。斜射探测束经左水面反射，再由右浮镜折向终点。",
            "将两束红光平行送上双金属镜。焦斑烧断细索，等待棱镜入座。",
            "偏心照射六叶风车，开启石闸。帆车到位后，车载副镜接通终点。",
            "先使聚焦熔断器落棱。折射红光融冰，浮台抬升后接通探测束。",
            "从偏心轮开始，依次开闸、推车、融冰扫锁、注水升镜、热弯聚焦、熔断落棱。" };
        internal static readonly string[] Hints = { "",
            "先让红光水平推帆。车到轨道尽头时，副镜会接住竖直探测光。",
            "分光后分头校准：上支向右推帆，下支向下推帆，让两道窗口同时让开。",
            "把竖直来光转向右侧斜帆。保持照射，让凸轮和配重自行交替触发 A、B。",
            "水平照热冰晶，先利用斜面折射扫过近锁，再等冰融穿照亮远锁。",
            "从左侧水平照冰，让融水抬升两侧水面。青色探测束会依次碰到水面和浮镜。",
            "让两束平行红光一起向上照热弯镜。两束都进焦斑，吊索才会熔断。",
            "从风车中心上方横向送光。偏心力矩开闸后，第二束光才能推动车载镜。",
            "先将双束红光折向上方热弯镜，等落棱改变探测光方向，接力融冰。",
            "先偏心照亮风车，再看帆车是否靠站。后半程由融水抬镜，把双束光送入熔断器。" };
        public static string Sector(int i) => i == 0 ? "自由实验" : i <= 3 ? "光压动力学" :
            i <= 6 ? "热熔三态相变" : "鲁布·戈德堡永动城";

        private static Vector2 P(float x,float y) => new Vector2(x,y);
        private static void Beam(KineticWorld w,Vector2 p,Vector2 d,float energy=1f,LaserColor color=LaserColor.Red)
            => w.Emitters.Add(new EmitterSpec(p,d.normalized,color,energy));
        private static OpticalPlate Aim(KineticWorld w,Vector2 p,float normal,float half=.48f)
        {
            var mirror = new OpticalPlate(w,"校准镜",p,normal,half,OpticalSurfaceType.PlaneMirror,true);
            mirror.Angle += 35f;
            return mirror;
        }
        private static KineticReceiver Target(KineticWorld w,string name,Vector2 p,float angle,float half,
            ReceiverRule rule=ReceiverRule.ContinuousHold,float hold=.28f,LaserColor color=LaserColor.Red)
            => new KineticReceiver(w,name,p,angle,half,color,rule,hold);

        /// <summary>装配实体光学链，参考参数只设置布镜，不给机关注入力或充能。</summary>
        public static KineticWorld Create(int stage)
        {
            var w = new KineticWorld(stage==0);
            switch (stage)
            {
                case 0:
                case 6:
                case 8:
                    FocusBench(w,stage);
                    break;
                case 1:
                case 7:
                case 9:
                    RailBench(w,stage);
                    break;
                case 2:
                    Beam(w,P(-6,0),Vector2.right,1.8f);
                    new OpticalPlate(w,"半透分光镜",P(-4,0),135,.48f,OpticalSurfaceType.BeamSplitter);
                    Aim(w,P(-4,2),-45);
                    Aim(w,P(1,0),225);
                    new SailCart(w,P(-1.6f,2),0,false,true) {
                        Rail=P(.85f,.52f), PayloadOffset=P(0,-4.8f), PayloadNormal=Vector2.left, PayloadHalf=.22f };
                    new SailCart(w,P(1,-.85f),-90,false,true) {
                        Rail=P(.96f,.28f), SailNormal=P(-.88f,.47f), Counterweight=2.2f,
                        PayloadOffset=P(1.95f,0), PayloadNormal=Vector2.up, PayloadHalf=.24f };
                    Beam(w,P(-4,-2.8f),Vector2.right,1f,LaserColor.Cyan);
                    Target(w,"双窗终点",P(3.4f,-2.8f),180,.16f,color:LaserColor.Cyan);
                    break;
                case 3:
                    Beam(w,P(-3,-2),Vector2.up); Aim(w,P(-3,0),-45);
                    new SailCart(w,Vector2.zero,0,true);
                    Target(w,"脉冲 A",P(-.35f,-2),90,1.2f,ReceiverRule.AlternatingPulse,.06f);
                    Target(w,"脉冲 B",P(-1.45f,2),-90,.62f,ReceiverRule.AlternatingPulse,.06f).PulseSide=1;
                    break;
                case 4:
                    Beam(w,P(-3,-2),Vector2.up); Aim(w,P(-3,0),-45);
                    new MeltingIce(w,Vector2.zero) { MeltRate=.40f, Drain=new WaterTank(w,P(0,-2.6f)) };
                    Target(w,"扫射锁 A",P(2.4f,-.30f),180,.095f,ReceiverRule.SweepLatch,.16f);
                    Target(w,"直通锁 B",P(4,0),180,.055f,ReceiverRule.SweepLatch,.16f);
                    break;
                case 5:
                    Beam(w,P(-5,1),Vector2.up); Aim(w,P(-5,2),-45);
                    var tank = new WaterTank(w,P(-2,-1.8f)) { MountHeight=.76f };
                    new MeltingIce(w,P(-2,2)) { Drain=tank };
                    Vector2 reflected = P(1,.38f).normalized;
                    tank.FloatNormal = Vector2.up-reflected;
                    Beam(w,P(-3.65f,-.373f),P(1,-.38f),1f,LaserColor.Cyan);
                    Target(w,"浮镜终点",P(0,1.4f),-90,.075f,color:LaserColor.Cyan);
                    break;
                default: throw new System.ArgumentOutOfRangeException(nameof(stage));
            }
            new OpticalPlate(w,"西墙",P(-8.2f,0),0,3.95f,OpticalSurfaceType.Absorber);
            new OpticalPlate(w,"东墙",P(8.2f,0),180,3.95f,OpticalSurfaceType.Absorber);
            new OpticalPlate(w,"南墙",P(0,-3.95f),90,8.2f,OpticalSurfaceType.Absorber);
            new OpticalPlate(w,"北墙",P(0,3.95f),-90,8.2f,OpticalSurfaceType.Absorber);
            w.Reset();
            return w;
        }

        private static void ParallelInput(KineticWorld w,Vector2 turning,LaserColor color=LaserColor.Red,float offset=.24f)
        {
            foreach (float h in new[]{-offset,offset})
                Beam(w,turning+P(-2.8f,h),Vector2.right,.88f,color);
        }

        private static FusePrism Focus(KineticWorld w,Vector2 thermal,float drop)
        {
            new ThermalMirror(w,thermal,-90);
            // 两束平行光在距镜顶约 R/2 处交会，窄索横跨近轴焦斑。
            return new FusePrism(w,thermal+P(0,-1.29f)) { Drop=drop };
        }

        private static void ProbePrism(KineticWorld w,FusePrism fuse,bool iceRelay)
        {
            Vector2 seat = fuse.LandedPosition;
            // 探测束贴近棱镜下尖端，只有最后一步落座才贯穿入面和斜出面。
            const float probeHeight=-.31f;
            Beam(w,seat+P(-1.15f,probeHeight),Vector2.right);
            // 出面法线偏角 atan(0.5)，由斯涅尔定律得到出射方向。
            float a = Mathf.Atan(.5f);
            float outAngle = Mathf.Asin(1.52f*Mathf.Sin(a))-a;
            Vector2 exit = seat+P(-.3f+.5f*(probeHeight+.34f),probeHeight), d=P(Mathf.Cos(outAngle),Mathf.Sin(outAngle));
            if (!iceRelay)
                Target(w,"棱镜核心",exit+d*2.3f,180,.075f,hold:.34f);
            else
            {
                var tank = new WaterTank(w,P(2.15f,-3.2f)) { MountHeight=.48f };
                new MeltingIce(w,exit+d*3.55f,outAngle*Mathf.Rad2Deg) { Drain=tank };
                Beam(w,P(3.25f,-1.92f),Vector2.right,1f,LaserColor.Cyan);
                Target(w,"浮镜终点",P(4.15f,.5f),-90,.065f,color:LaserColor.Cyan);
            }
        }

        private static void FocusBench(KineticWorld w,int stage)
        {
            Vector2 bend=P(-2,-.5f);
            ParallelInput(w,bend);
            var mirror=Aim(w,bend,135,.60f);
            var fuse=Focus(w,P(-2,2.5f),2.65f);
            ProbePrism(w,fuse,stage==8);
            if (stage==0) mirror.Angle=mirror.SolutionAngle;
        }

        private static void RailBench(KineticWorld w,int stage)
        {
            if (stage==1)
            {
                Beam(w,P(-6,-.6f),Vector2.up);
                Aim(w,P(-6,.7f),-45);
            }
            else
            {
                Beam(w,P(-7.2f,1.55f),Vector2.up);
                Aim(w,P(-7.2f,2.95f),-45);
                new GearMill(w,P(-5,2.65f),P(-5.85f,.7f));
                Beam(w,P(-7.4f,.7f),Vector2.right,1.05f);
            }
            var cart = new SailCart(w,P(-4,.7f));
            Vector2 relay = cart.At(cart.Rail.normalized*cart.Travel + cart.PayloadOffset);
            Beam(w,P(relay.x,-2.3f),Vector2.up);
            // 两片准直挡板形成通光狭缝，车载副镜准确靠站时才放行探测束。
            foreach (float side in new[]{-1f,1f})
                new OpticalPlate(w,"停靠光阑",relay+P(.46f,side*.21f),180,.202f,OpticalSurfaceType.Absorber);
            if (stage!=9)
            {
                Target(w,"车载副镜终点",P(-.4f,relay.y),180,.075f);
                return;
            }
            var tank = new WaterTank(w,P(2.1f,-2.6f)) { MountHeight=.58f,FloatHalf=.48f };
            new MeltingIce(w,P(-.8f,relay.y)) { Drain=tank,MeltRate=.20f };
            Target(w,"相变副锁",P(1.5f,relay.y-.25f),180,.10f,ReceiverRule.SweepLatch,.16f);
            Vector2 floating = tank.Position+P(tank.Separation,.8f+tank.MountHeight);
            ParallelInput(w,floating,LaserColor.Green);
            var fuse = Focus(w,P(floating.x,1.85f),3.0f);
            ProbePrism(w,fuse,false);
        }
    }
}
