// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>运行时旋转环、圆点、轨道和限角弧。绘制与拾取共用世界坐标，不增加碰撞器。</summary>
    [DisallowMultipleComponent]
    public sealed class RotationHandleGizmo : MonoBehaviour
    {
        [Min(.05f)] public float HandleRadius = .12f;
        public bool DrawConstraintGuides { get; set; } = true;
        private const int Steps = 64;
        private GameObject visuals;
        private LineRenderer ring,knob,travel,arc;
        private Material material;
        private static Vector2 Unit(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
        }
        public float Radius(InteractableOptic optic)
        {
            var shape = optic.Shape;
            if (!shape || !shape.enabled) return .85f;
            var b = shape.bounds;
            return Mathf.Max(.65f,Vector2.Distance(optic.transform.position,b.center) + ((Vector2)b.extents).magnitude + .2f);
        }
        public Vector2 HandlePosition(InteractableOptic optic) =>
            (Vector2)optic.transform.position + Radius(optic) * Unit(optic.Pose.AngleDeg);
        public bool HitsHandle(InteractableOptic optic,Vector2 point) => optic && optic.Constraints.CanRotate &&
            Vector2.Distance(point,HandlePosition(optic)) <= HandleRadius * 1.5f;

        private LineRenderer Make(string label,float width,Color color,int order)
        {
            var go = new GameObject(label);
            go.transform.SetParent(visuals.transform,false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.sortingOrder = order;
            foreach (var layer in SortingLayer.layers)
                if (layer.name == "InteractionGizmos") { line.sortingLayerID = layer.id; break; }
            return line;
        }
        private void CreateVisuals()
        {
            visuals = new GameObject("Optic Controls");
            visuals.transform.SetParent(transform,false);
            material = new Material(Shader.Find("Sprites/Default"));
            Color cyan = new Color(.15f,.9f,1f);
            ring = Make("Rotation Ring",.028f,cyan,300);
            knob = Make("Rotation Handle",HandleRadius,Color.white,301);
            travel = Make("Move Limits",.018f,new Color(.3f,.8f,.9f,.65f),299);
            arc = Make("Angle Limits",.045f,new Color(1f,.74f,.25f),300);
        }
        private static void Curve(LineRenderer line,Vector2 center,float radius,float start,float sweep,bool closed)
        {
            line.loop = closed;
            int count = closed ? Steps : Steps + 1;
            line.positionCount = count;
            for (int i = 0; i < count; i++) line.SetPosition(i,center + radius * Unit(start + sweep * i / Steps));
        }

        public void Present(InteractableOptic optic)
        {
            if (!optic)
            {
                if (visuals) visuals.SetActive(false);
                return;
            }
            if (!visuals) CreateVisuals();
            visuals.SetActive(true);
            var c = optic.Constraints;
            Vector2 center = optic.transform.position;
            float radius = Radius(optic);
            ring.enabled = knob.enabled = c.CanRotate;
            if (c.CanRotate)
            {
                Curve(ring,center,radius,0,360,true);
                knob.startWidth = knob.endWidth = HandleRadius;
                Curve(knob,HandlePosition(optic),HandleRadius * .5f,0,360,true);
            }
            arc.enabled = DrawConstraintGuides && c.CanRotate && c.HasLimitedArc;
            if (arc.enabled) Curve(arc,center,radius * 1.08f,c.MinAngleDeg,c.ArcDegrees,false);
            travel.enabled = DrawConstraintGuides && c.MoveMode != MoveConstraintMode.Locked;
            travel.loop = c.MoveMode == MoveConstraintMode.Area;
            if (c.MoveMode == MoveConstraintMode.Rail)
            {
                travel.positionCount = 2;
                travel.SetPosition(0,c.RailStart); travel.SetPosition(1,c.RailEnd);
            }
            if (c.MoveMode == MoveConstraintMode.Area)
            {
                travel.positionCount = 4;
                travel.SetPosition(0,c.AreaMin); travel.SetPosition(1,new Vector2(c.AreaMax.x,c.AreaMin.y));
                travel.SetPosition(2,c.AreaMax); travel.SetPosition(3,new Vector2(c.AreaMin.x,c.AreaMax.y));
            }
        }
        private void OnDisable() => Present(null);
        private void OnDestroy()
        {
            if (visuals) Destroy(visuals);
            if (material) Destroy(material);
        }
    }
}
