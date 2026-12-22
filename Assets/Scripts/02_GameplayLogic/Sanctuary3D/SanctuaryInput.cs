// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using System;
using System.Collections.Generic;
using System.Reflection;
#endif

namespace Lumina.GameplayLogic.Sanctuary3D
{
    /// <summary>可由设备或测试提供的一帧输入，鼠标转向为像素位移。</summary>
    public struct SanctuaryInputFrame
    {
        public Vector2 Move, MouseDelta, Pointer;
        public float Turn, Tilt, PolarStep;
        public bool Drag, Click, Hand, Tripod, Capture, Deploy, Star, Overlay, Blueprint;
    }

    /// <summary>两个输入后端在编译期互斥。新系统仅在设备切换时重建控件委托。</summary>
    public sealed class SanctuaryInput
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        /// <summary>缓存可选包中的设备与公开读取方法，支持拔插和无设备测试。</summary>
        private sealed class Device
        {
            private readonly PropertyInfo current;
            private object device;
            private readonly Dictionary<string,Func<bool>> keys=new Dictionary<string,Func<bool>>();
            private readonly Dictionary<string,Func<Vector2>> vectors=new Dictionary<string,Func<Vector2>>();
            public Device(string name)
            {
                current=Type.GetType("UnityEngine.InputSystem."+name+", Unity.InputSystem")?.GetProperty("current",
                    BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly);
            }
            public void Bind()
            {
                object next=current?.GetValue(null);
                if (ReferenceEquals(next,device)) return;
                device=next; keys.Clear(); vectors.Clear();
            }
            private Func<T> Getter<T>(string control,string method)
            {
                var target=device.GetType().GetProperty(control).GetValue(device);
                return (Func<T>)target.GetType().GetMethod(method,Type.EmptyTypes).CreateDelegate(typeof(Func<T>),target);
            }
            public bool Key(string name,bool down=false)
            {
                if (device==null) return false;
                string key=down?name+"!":name;
                if (!keys.TryGetValue(key,out var read)) keys[key]=read=Getter<bool>(name,down?"get_wasPressedThisFrame":"get_isPressed");
                return read();
            }
            public Vector2 Vector(string name)
            {
                if (device==null) return Vector2.zero;
                if (!vectors.TryGetValue(name,out var read)) vectors[name]=read=Getter<Vector2>(name,"ReadValue");
                return read();
            }
        }
        private readonly Device keyboard=new Device("Keyboard"), mouse=new Device("Mouse");
        public SanctuaryInputFrame Read()
        {
            keyboard.Bind(); mouse.Bind();
            int Axis(string plus,string minus) => (keyboard.Key(plus)?1:0)-(keyboard.Key(minus)?1:0);
            return new SanctuaryInputFrame {
                Move=new Vector2(Axis("dKey","aKey"),Axis("wKey","sKey")),
                Turn=Mathf.Clamp(Axis("eKey","qKey")+Axis("rightArrowKey","leftArrowKey"),-1,1), Tilt=Axis("upArrowKey","downArrowKey"),
                MouseDelta=mouse.Vector("delta"),Pointer=mouse.Vector("position"),Drag=mouse.Key("rightButton"),Click=mouse.Key("leftButton",true),
                Hand=keyboard.Key("hKey",true),Tripod=keyboard.Key("fKey",true),Capture=keyboard.Key("cKey",true),Deploy=keyboard.Key("xKey",true),
                Overlay=keyboard.Key("tabKey",true),Blueprint=keyboard.Key("vKey",true),Star=keyboard.Key("rKey",true),
                PolarStep=System.Math.Sign(mouse.Vector("scroll").y)+Axis("rightBracketKey","leftBracketKey") };
        }
#else
        private Vector2 previous;
        private bool sampled;
        public SanctuaryInputFrame Read()
        {
            int Axis(KeyCode plus,KeyCode minus) => (Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0);
            Vector2 p=Input.mousePosition;
            var frame=new SanctuaryInputFrame {
                Move=new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S)),
                Turn=Mathf.Clamp(Axis(KeyCode.E,KeyCode.Q)+Axis(KeyCode.RightArrow,KeyCode.LeftArrow),-1,1), Tilt=Axis(KeyCode.UpArrow,KeyCode.DownArrow),
                MouseDelta=sampled?p-previous:Vector2.zero, Pointer=p, Drag=Input.GetMouseButton(1), Click=Input.GetMouseButtonDown(0),
                Hand=Input.GetKeyDown(KeyCode.H),Tripod=Input.GetKeyDown(KeyCode.F),Capture=Input.GetKeyDown(KeyCode.C),Deploy=Input.GetKeyDown(KeyCode.X),
                Overlay=Input.GetKeyDown(KeyCode.Tab),Blueprint=Input.GetKeyDown(KeyCode.V),Star=Input.GetKeyDown(KeyCode.R),
                PolarStep=System.Math.Sign(Input.mouseScrollDelta.y)+Axis(KeyCode.RightBracket,KeyCode.LeftBracket) };
            sampled=true; previous=p; return frame;
        }
#endif
    }
}
