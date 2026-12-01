// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using System;
using System.Reflection;
#endif

namespace Lumina.GameplayLogic
{
    /// <summary>一次 Update 内采样的屏幕指针、按键边沿和组合键。</summary>
    public struct OpticalInputFrame
    {
        public Vector2 MousePosition;
        public float Scroll;
        public bool HasMouse, LeftDown, LeftHeld, LeftUp, RightDown, RightHeld, RightUp;
        public bool Q, E, R, Tab, F1, Escape, LeftArrow, RightArrow, Shift, Ctrl, Undo, Redo;
    }

    /// <summary>统一两种 Unity 输入后端；新系统只在设备更换时按公开 API 绑定读取委托。</summary>
    public sealed class InputAdapter
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        // Gameplay 的 asmdef 只依赖 OpticsCore。可选包的成员由同目录 link.xml 保留。
        private static Func<object> Device(string name)
        {
            var type = Type.GetType("UnityEngine.InputSystem." + name + ", Unity.InputSystem",true);
            var getter = type.GetProperty("current",BindingFlags.Public | BindingFlags.Static |
                BindingFlags.DeclaredOnly).GetGetMethod();
            return (Func<object>)getter.CreateDelegate(typeof(Func<object>));
        }
        private static readonly Func<object> CurrentMouse = Device("Mouse"), CurrentKeyboard = Device("Keyboard");
        private static object Control(object device, string name) => device.GetType().GetProperty(name).GetValue(device);
        private static Func<T> Read<T>(object control, string method) => (Func<T>)control.GetType()
            .GetMethod(method,Type.EmptyTypes).CreateDelegate(typeof(Func<T>),control);

        private sealed class Button
        {
            internal readonly Func<bool> Down, Held, Up;
            internal Button(object device,string name)
            {
                var c = Control(device,name);
                Down = Read<bool>(c,"get_wasPressedThisFrame");
                Up = Read<bool>(c,"get_wasReleasedThisFrame");
                Held = Read<bool>(c,"get_isPressed");
            }
        }
        private object mouse, keyboard;
        private Button left,right;
        private Func<Vector2> position,scroll;
        private Button q,e,r,tab,f1,esc,arrowL,arrowR,shiftL,shiftR,ctrlL,ctrlR,z,y;

        public OpticalInputFrame ReadFrame()
        {
            var f = new OpticalInputFrame();
            object m = CurrentMouse(), k = CurrentKeyboard();
            if (!ReferenceEquals(m,mouse))
            {
                mouse = m;
                if (m != null)
                {
                    position = Read<Vector2>(Control(m,"position"),"ReadValue");
                    scroll = Read<Vector2>(Control(m,"scroll"),"ReadValue");
                    left = new Button(m,"leftButton");
                    right = new Button(m,"rightButton");
                }
                else { position = scroll = null; left = right = null; }
            }
            if (!ReferenceEquals(k,keyboard))
            {
                keyboard = k;
                if (k != null)
                {
                    q = new Button(k,"qKey"); e = new Button(k,"eKey"); r = new Button(k,"rKey");
                    f1 = new Button(k,"f1Key"); tab = new Button(k,"tabKey"); esc = new Button(k,"escapeKey");
                    arrowL = new Button(k,"leftArrowKey"); arrowR = new Button(k,"rightArrowKey");
                    shiftL = new Button(k,"leftShiftKey"); shiftR = new Button(k,"rightShiftKey");
                    ctrlL = new Button(k,"leftCtrlKey"); ctrlR = new Button(k,"rightCtrlKey");
                    z = new Button(k,"zKey"); y = new Button(k,"yKey");
                }
                else q = e = r = tab = f1 = esc = arrowL = arrowR = shiftL = shiftR = ctrlL = ctrlR = z = y = null;
            }
            if (m != null)
            {
                f.HasMouse = true; f.MousePosition = position(); f.Scroll = scroll().y;
                f.LeftDown = left.Down(); f.LeftHeld = left.Held(); f.LeftUp = left.Up();
                f.RightDown = right.Down(); f.RightHeld = right.Held(); f.RightUp = right.Up();
            }
            if (k != null)
            {
                f.Q = q.Down(); f.E = e.Down(); f.R = r.Down(); f.Tab = tab.Down(); f.F1 = f1.Down(); f.Escape = esc.Down();
                f.LeftArrow = arrowL.Down(); f.RightArrow = arrowR.Down();
                f.Shift = shiftL.Held() || shiftR.Held(); f.Ctrl = ctrlL.Held() || ctrlR.Held();
                f.Undo = f.Ctrl && z.Down(); f.Redo = f.Ctrl && y.Down();
            }
            return f;
        }
#else
        public OpticalInputFrame ReadFrame()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            return new OpticalInputFrame {
                HasMouse = Input.mousePresent, MousePosition = Input.mousePosition, Scroll = Input.mouseScrollDelta.y,
                LeftDown = Input.GetMouseButtonDown(0), LeftHeld = Input.GetMouseButton(0), LeftUp = Input.GetMouseButtonUp(0),
                RightDown = Input.GetMouseButtonDown(1), RightHeld = Input.GetMouseButton(1), RightUp = Input.GetMouseButtonUp(1),
                Q = Input.GetKeyDown(KeyCode.Q), E = Input.GetKeyDown(KeyCode.E), R = Input.GetKeyDown(KeyCode.R),
                F1 = Input.GetKeyDown(KeyCode.F1), Tab = Input.GetKeyDown(KeyCode.Tab), Escape = Input.GetKeyDown(KeyCode.Escape),
                LeftArrow = Input.GetKeyDown(KeyCode.LeftArrow), RightArrow = Input.GetKeyDown(KeyCode.RightArrow),
                Shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), Ctrl = ctrl,
                Undo = ctrl && Input.GetKeyDown(KeyCode.Z), Redo = ctrl && Input.GetKeyDown(KeyCode.Y)
            };
        }
#endif
    }
}
