// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lumina.LevelsUI
{
    /// <summary>星系投影共用的观测状态。星图上的坐标同时供星球和点击区域使用。</summary>
    internal sealed class RevivalView
    {
        internal static readonly Vector2[] Points = {
            new Vector2(215, 662), new Vector2(248, 416), new Vector2(544, 327), new Vector2(918, 334),
            new Vector2(1152, 466), new Vector2(1114, 714), new Vector2(814, 804), new Vector2(482, 795)
        };
        internal static readonly Color[] Tints = {
            new Color32(89,228,255,255), new Color32(97,255,209,255), new Color32(245,191,128,255),
            new Color32(238,142,186,255), new Color32(177,147,255,255), new Color32(123,166,255,255),
            new Color32(255,194,99,255), new Color32(255,116,146,255)
        };
        internal StarChart.Node[] Nodes;
        internal int Lit, Selected;
        internal float Yaw, Tilt = .39f, Zoom = 1;

        internal void Home()
        {
            Yaw = 0;
            Tilt = .39f;
            Zoom = 1;
        }
    }

    /// <summary>由 uGUI 转发鼠标与触控拖动，不直接依赖特定输入系统。</summary>
    internal sealed class OrbitDrag : MonoBehaviour, IDragHandler, IScrollHandler
    {
        internal RevivalView View;
        public void OnDrag(PointerEventData data)
        {
            float unit = 1920f / Mathf.Max(1, Screen.width);
            View.Yaw = Mathf.Repeat(View.Yaw + data.delta.x * unit * .3f, 360);
            View.Tilt = Mathf.Clamp(View.Tilt + data.delta.y * unit * .0015f, .15f, .51f);
        }

        public void OnScroll(PointerEventData data)
        {
            View.Zoom = Mathf.Clamp(View.Zoom + Mathf.Sign(data.scrollDelta.y) * .055f, .64f, 1.08f);
        }
    }
}
