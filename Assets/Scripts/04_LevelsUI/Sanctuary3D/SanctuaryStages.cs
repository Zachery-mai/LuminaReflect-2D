// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using Lumina.GameplayLogic.Sanctuary3D;
using Lumina.OpticsCore;
using Lumina.OpticsCore.Sanctuary3D;
using UnityEngine;

namespace Lumina.LevelsUI.Sanctuary3D
{
    /// <summary>八座圣殿的米制布局；参考解只执行摆镜、取景与拍摄操作。</summary>
    public static class SanctuaryStages
    {
        private static Vector3 P(float x,float y,float z) => new Vector3(x,y,z);
        private static readonly string[] Ideas={
            "先在西岸架镜，把水平光送上顶镜。沿亮桥侧边过河，再把落光折向北靶。",
            "先在底层把光折向天窗。沿东坡上楼，在高台架第二面镜，把光折回西靶。",
            "先将直行光折向北靶。调暗偏振栅栏后穿过，再把另一束光折向西靶。",
            "先从坡底登上观景台。让近环盖住远环，用准星瞄准重合的环心，再锁定。",
            "先面向北拍下西室的横光。绕过隔墙走进东室，向右转九十度再展开快照。",
            "先从西塔矮台仰看双环并锁定。沿亮桥过河，在顶镜下把落光折向南靶。",
            "先水平向北偏西转动视线，再按 R 设定星枢法线，让折射光借圣碑内壁全反射。",
            "先调暗栅栏，上露台锁定双环。过桥架镜点亮西靶，再上顶殿拍光，绕墙向西展开。"};

        /// <summary>只把有操作的站位画成虚影，中间步行点用于绕墙、爬坡和过桥。</summary>
        private static TempleStep[] Route(int index)
        {
            TempleStep Walk(float x,float z) => new TempleStep(TempleAction.Walk,P(x,0,z));
            TempleStep Mirror(float x,float y,float z,float yaw,float pitch,Vector3 incoming) =>
                new TempleStep(TempleAction.Tripod,P(x,y,z),yaw,pitch,incoming);
            TempleStep Aim(TempleAction action,float x,float y,float z,float yaw,float pitch=0) =>
                new TempleStep(action,P(x,y,z),yaw,pitch);
            TempleStep Polar(float angle) => new TempleStep(TempleAction.Polarize,default,eyepiece:angle);
            switch(index)
            {
                case 1: return new[]{Mirror(-4,0,0,-90,45,Vector3.right),Walk(-3.2f,.85f),Walk(5,.85f),
                    Mirror(6,0,0,0,45,Vector3.down)};
                case 2: return new[]{Mirror(0,0,-2,-90,45,Vector3.right),Walk(4.5f,-2.5f),Walk(4.5f,4.5f),
                    Mirror(0,3,4.5f,-135,0,Vector3.forward)};
                case 3: return new[]{Mirror(4.2f,0,-3,-45,0,Vector3.right),Polar(125),Mirror(0,0,3.5f,-135,0,Vector3.forward)};
                case 4: return new[]{Walk(-3,-1.45f),Aim(TempleAction.Observe,-3,2,-6.5f,26.56505f,-12.60438f)};
                case 5: return new[]{Aim(TempleAction.Capture,-4,0,-2,0),Walk(-2,3),Walk(.85f,3),Walk(.85f,.6f),
                    Aim(TempleAction.Deploy,3,0,-1.2f,90)};
                case 6: return new[]{Walk(-6,-.9f),Aim(TempleAction.Observe,-6,.5f,-3,45,10.02499f),Walk(-6,1),
                    Mirror(6,0,1,180,45,Vector3.down)};
                case 7: return new[]{new TempleStep(TempleAction.Star,default,-26.56505f)};
                case 8: return new[]{Polar(150),Aim(TempleAction.Observe,-4,2,-1,45,10.02499f),Walk(0,2.5f),
                    Mirror(0,3,7.8f,-135,0,Vector3.forward),Walk(-2.5f,7.8f),Aim(TempleAction.Capture,-2.5f,4,9,0),
                    Walk(-2.5f,13),Walk(3,13),Aim(TempleAction.Deploy,3,4,10.5f,-90)};
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }
        public static TempleLayout3D Create(int index)
        {
            var l=new TempleLayout3D();
            void Floor(float west,float east,float south,float north,float y,float? northY=null) =>
                l.Floors.Add(new TempleFloor { XZ=Rect.MinMaxRect(west,south,east,north),SouthY=y,NorthY=northY??y });
            Surface3D Surface(Response3D kind,Shape3D shape,Vector3 point,Vector3 half,Vector3 normal)
            {
                var s=new Surface3D { Id=index*100+1+l.Surfaces.Count,Kind=kind,Shape=shape,Center=point,Half=half,
                    Rotation=Quaternion.FromToRotation(Vector3.forward,normal.normalized) };
                l.Surfaces.Add(s); return s;
            }
            void Wall(Vector3 p,Vector3 half) => Surface(Response3D.Wall,Shape3D.OrientedBox,p,half,Vector3.forward);
            Surface3D Disk(Response3D k,Vector3 p,Vector3 n,float radius=.75f) =>
                Surface(k,Shape3D.DiskQuad,p,P(radius,radius,.035f),n);
            void Target(Vector3 p,Vector3 n) => l.Receivers.Add(Disk(Response3D.Receiver,p,n,.55f));
            void Source(Vector3 p,float energy=1f,LaserColor color=LaserColor.Cyan) =>
                l.Sources.Add(new Beam3D(p,Vector3.right,energy,color));
            void Span(Vector3 a,Vector3 b) => l.Span=new CrystalSpan { Start=a,End=b };
            void Link(Vector3 near,Vector3 far,Vector3 output)
            { l.NearRing=Disk(Response3D.Ring,near,Vector3.left); l.FarRing=far; l.Output=output; }
            void Gate(float z,float angle) { l.HasBarrier=true; l.BarrierZ=z; l.BarrierAngle=angle; }
            switch(index)
            {
                case 1:
                    l.Title="光铸初醒"; l.Task="将西侧光束折向顶镜，沿高空光铸桥抵达东祭坛。";
                    Floor(-8,-2,-3,3,0); Floor(4,9,-3,3,0); l.Spawn=P(-5,0,1.5f); l.SpawnYaw=90;
                    Span(P(-2,0,0),P(4,0,0)); Source(P(-7.2f,1.5f,0)); Wall(P(-2.3f,1.5f,0),P(.2f,.8f,.35f));
                    Disk(Response3D.Mirror,P(-4,3.5f,0),P(1,-1,0)); Disk(Response3D.Mirror,P(6,3.5f,0),P(-1,-1,0));
                    Target(P(6,1.5f,2.2f),Vector3.back); break;
                case 2:
                    l.Title="高塔回廊"; l.Task="将底层光送入天窗，沿东坡登楼，再把光折向西侧靶心。";
                    Floor(-6,6,-5,3,0); Floor(3.5f,5.8f,-2.5f,3,0,3); Floor(-6,6,3,6,3);
                    l.Spawn=P(-3,0,-3); l.SpawnYaw=90; Source(P(-5,1.5f,-2));
                    Disk(Response3D.Mirror,P(0,4.5f,-2),P(0,-1,1)); Target(P(-4.8f,4.5f,4.5f),Vector3.right); break;
                case 3:
                    l.Title="偏振迷障"; l.Task="分光后分别折向双靶，旋转目镜穿过偏振栅栏。";
                    Floor(-6,6,-6,0,0); Floor(-6,6,0,6,0); Gate(0,35); l.Spawn=P(-3,0,-5);
                    Source(P(-5,1.5f,-3),1.2f); Disk(Response3D.Splitter,P(0,1.5f,-3),P(-1,0,1));
                    Disk(Response3D.Polarizer,P(2.2f,1.5f,-3),Vector3.left).Axis=30;
                    Target(P(4.2f,1.5f,3.5f),Vector3.back); Target(P(-4.2f,1.5f,3.5f),Vector3.right); break;
                case 4:
                    l.Title="视界共线"; l.Task="登上观景台，让近环、远环和准星重合，再锁定视界。";
                    Floor(-6,4,-8,-1,0); Floor(-4.5f,-1.5f,-7.5f,-5,2); Floor(-4.5f,-1.5f,-5,-1.5f,2,0);
                    Floor(1,5,4.5f,10,-1); l.Spawn=P(-5,0,-4); Source(P(-5,2.5f,-2.5f));
                    Link(P(-1,2.5f,-2.5f),P(3,.5f,5.5f),Vector3.forward); Target(P(3,.5f,8.5f),Vector3.back); break;
                case 5:
                    l.Title="捕光快门"; l.Task="在西室对准横向光束拍摄，穿过折廊，在东室旋转取景框展开。";
                    Floor(-7,-.5f,-5,5,0); Floor(.5f,7,-5,5,0); Floor(-.5f,.51f,2.2f,5,0);
                    Wall(P(0,1.5f,-1.4f),P(.12f,1.5f,3.6f)); Wall(P(1.6f,1.5f,3.25f),P(.12f,1.5f,1.75f));
                    Wall(P(-1.2f,1.5f,0),P(.25f,1.5f,.45f)); l.Spawn=P(-5,0,-3); Source(P(-6,1.5f,0));
                    Target(P(3.8f,1.5f,-4.2f),Vector3.forward); break;
                case 6:
                    l.Title="错视双塔"; l.Task="从西塔矮台锁定双环，沿头顶光桥抵达对岸，下折光束。";
                    Floor(-8,-2,-5,5,0); Floor(-6.8f,-5.2f,-4,-2.5f,.5f); Floor(-6.8f,-5.2f,-2.5f,-1,.5f,0);
                    Floor(4,9,-5,5,0); l.Spawn=P(-7,0,0); Span(P(-2,0,1),P(4,0,1)); Source(P(-7.5f,2.5f,-1));
                    Link(P(-4,2.5f,-1),P(-2,3,1),Vector3.right); Disk(Response3D.Mirror,P(6,3,1),P(-1,-1,0));
                    Target(P(6,1.5f,-2.5f),Vector3.forward); break;
                case 7:
                    l.Title="八面星枢"; l.Task="用视线设定星枢镀膜法线，借圣碑内壁全反射命中北靶。";
                    Floor(-7,7,-6,7,0); l.Spawn=P(-4,0,-4); Source(P(-6,1.5f,-2));
                    l.Star=Surface(Response3D.OctaPrism3D,Shape3D.Octahedron,P(-2,1.5f,-2),Vector3.one*.8f,Vector3.forward);
                    l.Star.Rotation=Quaternion.Euler(-25,15,0);
                    Surface(Response3D.RefractiveMonolith3D,Shape3D.OrientedBox,P(-.8f,1.5f,2),P(1.2f,1,2),Vector3.forward);
                    Target(P(-1.95f,1.5f,6),Vector3.back); break;
                case 8:
                    l.Title="苍穹圣殿"; l.Task="消隐栅栏，接通双环。用露台镜点亮第一靶，再把顶殿光束拍入东室。";
                    Floor(-7,5,-7,-3,0); Gate(-3,60); Floor(-5.5f,-2.5f,-3,-1.3f,0,2);
                    Floor(-6,2,-2.5f,3,2); Floor(-5,5,7,9,3); Floor(-5,5,9,14,4);
                    Floor(-1.1f,1.1f,7,7.7f,2,3); Floor(-3.5f,-1.5f,8,9,3,4);
                    Span(P(0,2,3),P(0,2,7)); l.Spawn=P(-4,0,-5);
                    Source(P(-7,4,1)); Link(P(-2,4,1),P(0,4.5f,3),Vector3.forward); Target(P(-3.8f,4.5f,7.8f),Vector3.right);
                    Source(P(-4.2f,5.5f,10),1,LaserColor.Magenta); Wall(P(-.5f,5.5f,10.6f),P(.1f,1.5f,1.6f));
                    Target(P(2.2f,5.5f,13),Vector3.back); break;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
            l.Route=Route(index); l.Idea=Ideas[index-1];
            return l;
        }

        /// <summary>重放精确站位与器件操作，后续充能完全由实时追迹决定。</summary>
        public static void Reference(int index,SanctuarySimulation s)
        {
            // 走同一套碰撞、坡道、晶桥与重生逻辑；参考解不能传送越过尚未开启的机关。
            void Walk(float x,float z)
            {
                s.SetPose(s.FeetPos,0,0);
                for(int step=0;step<160;step++)
                {
                    Vector2 delta=new Vector2(x-s.FeetPos.x,z-s.FeetPos.z);
                    if(delta.sqrMagnitude<1e-8f) return;
                    s.Step(Mathf.Min(.05f,delta.magnitude/SanctuarySimulation.WalkSpeed),delta.normalized);
                }
                throw new InvalidOperationException($"第 {index} 殿无法步行到达 ({x}, {z})");
            }
            foreach(var step in Route(index))
            {
                if(step.Action==TempleAction.Polarize) { s.SetEyepiece(step.Eyepiece); continue; }
                if(step.Action==TempleAction.Star) { s.SetStarNormal(step.Yaw,step.Pitch); continue; }
                Walk(step.Feet.x,step.Feet.z);
                if(step.Action==TempleAction.Walk) continue;
                if(Mathf.Abs(s.FeetPos.y-step.Feet.y)>.025f) throw new InvalidOperationException($"第 {index} 殿站位高度不符");
                s.SetPose(s.FeetPos,step.Yaw,step.Pitch);
                switch(step.Action)
                {
                    case TempleAction.Tripod: s.ToggleTripod(); break;
                    case TempleAction.Observe: s.TryLockPerspectiveBridge(); break;
                    case TempleAction.Capture: s.CaptureSpatialSnapshot(); break;
                    case TempleAction.Deploy: s.DeploySpatialSnapshot(); break;
                }
            }
        }
    }
}
