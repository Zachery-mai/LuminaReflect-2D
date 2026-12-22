// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>将设备输入翻译为选择、拖动或离散命令。关卡加载器也可调用同样的世界坐标入口。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RotationHandleGizmo))]
    public sealed class OpticalInputController : LevelPart
    {
        public Camera WorldCamera;
        public bool SnapEnabled = true;
        public LayerMask PickLayers = ~0;
        [Min(.01f)] public float SnapDegrees = 5f, FineDegrees = .5f;
        /// <summary>指针按下且未选中可拖动元件或手柄时，通知关卡处理场景坐标。</summary>
        public event Action<Vector2> BoardPressed;
        public event Action OverlayToggleRequested, EscapeRequested, ResetRequested;
        public Func<Vector2,bool> PointerBlocked { get; set; }
        private InputAdapter input;
        private RotationHandleGizmo gizmo;
        private InteractableOptic gesture,hover;
        public bool HasGesture => gesture;
        private bool turning;
        private Vector2 anchor;
        private OpticPose before;
        private readonly List<Collider2D> picked = new List<Collider2D>();

        private void Awake() => gizmo = GetComponent<RotationHandleGizmo>();
        internal override void Bind(LaserSimulationManager owner)
        {
            if (ReferenceEquals(Simulation,owner)) return;
            if (Simulation) Simulation.OnSelectionChanged -= SelectionChanged;
            base.Bind(owner);
            if (owner && Simulation == owner)
            {
                // 登记回调可能在本次绑定尚未返回时重新启用控制器。
                owner.OnSelectionChanged -= SelectionChanged;
                owner.OnSelectionChanged += SelectionChanged;
            }
        }
        private void SelectionChanged(InteractableOptic selected)
        {
            if (gesture && gesture != selected)
            {
                Simulation.History.Record(gesture,before);
                gesture = null;
            }
            if (!selected) SetHover(null);
            if (gizmo) gizmo.Present(selected);
        }
        protected override void OnEnable() { input = new InputAdapter(); base.OnEnable(); }
        protected override void OnDisable()
        {
            EndGesture(true);
            SetHover(null);
            if (gizmo) gizmo.Present(null);
            input = null;
            base.OnDisable();
        }
        private void OnApplicationFocus(bool focused) { if (!focused) EndGesture(true); }
        private void LateUpdate() => gizmo.Present(Simulation ? Simulation.Selected : null);

        /// <summary>以屏幕射线和世界 z=0 平面求交，包含斜置相机与透视相机。</summary>
        public bool TryScreenToWorld(Vector2 screen,out Vector2 world)
        {
            Camera cam = WorldCamera ? WorldCamera : Camera.main;
            world = default;
            if (!cam) return false;
            var ray = cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.z) < 1e-6f) return false;
            float distance = -ray.origin.z / ray.direction.z;
            if (distance < 0f) return false;
            world = ray.GetPoint(distance);
            return true;
        }
        private InteractableOptic Pick(Vector2 point)
        {
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = PickLayers };
            Physics2D.OverlapPoint(point,filter,picked);
            InteractableOptic best = null, gravityCandidate = null;
            foreach (var c in picked)
            {
                var optic = c.GetComponentInParent<InteractableOptic>();
                if (!optic || !optic.isActiveAndEnabled || optic.Simulation != Simulation) continue;
                var surf = optic.GetComponent<OpticalSurfaceBehaviour>();
                if (surf && surf.SurfaceType == OpticsCore.OpticalSurfaceType.GravityWell)
                {
                    float corePick = Mathf.Max(0.85f, surf.EventHorizonRadius * 2.1f);
                    if (Vector2.Distance(point, surf.WellCenter) <= corePick &&
                        (!gravityCandidate || optic.OpticId < gravityCandidate.OpticId))
                        gravityCandidate = optic;
                    continue;
                }
                if (optic.IsSelected) return optic;
                if (!best || optic.OpticId < best.OpticId) best = optic;
            }
            return best ? best : gravityCandidate;
        }
        private void SetHover(InteractableOptic optic)
        {
            if (hover) hover.IsHovered = false;
            hover = optic;
            if (hover) hover.IsHovered = true;
        }
        public void BeginGesture(Vector2 point)
        {
            if (!Simulation) return;
            EndGesture(true);
            turning = gizmo.HitsHandle(Simulation.Selected,point);
            if (!turning) Simulation.Select(Pick(point));
            gesture = Simulation.Selected;
            if (!gesture) return;
            before = gesture.Pose;
            anchor = before.Position - point;
        }

        public void DragTo(Vector2 point,bool fine = false)
        {
            if (!gesture || !Simulation || gesture != Simulation.Selected) { gesture = null; return; }
            if (!turning) gesture.TryMoveTo(point + anchor);
            else
            {
                Vector2 d = point - gesture.Pose.Position;
                if (d.sqrMagnitude < .000001f) return;
                float step = Step(fine);
                float angle = Mathf.Atan2(d.y,d.x) * Mathf.Rad2Deg;
                gesture.TryRotateTo(SnapEnabled ? Mathf.Round(angle / step) * step : angle);
            }
        }
        public void EndGesture(bool commit)
        {
            var optic = gesture;
            gesture = null;
            if (!optic || !Simulation || Simulation.Selected != optic) return;
            if (commit) Simulation.History.Record(optic,before);
            else optic.Restore(before);
        }
        private float Step(bool fine) => Mathf.Max(.01f,fine ? FineDegrees : SnapDegrees);
        public void RotateSelection(int steps,bool fine = false)
        {
            var optic = Simulation ? Simulation.Selected : null;
            if (!optic || steps == 0) return;
            EndGesture(true);
            var old = optic.Pose;
            float step = Step(fine);
            float baseAngle = SnapEnabled ? Mathf.Round(old.AngleDeg / step) * step : old.AngleDeg;
            if (optic.TryRotateTo(baseAngle + steps * step))
                Simulation.History.Record(optic,old);
        }
        private void Update()
        {
            if (!Simulation) return;
            ProcessInput(input.ReadFrame());
        }
        public void ProcessInput(OpticalInputFrame f)
        {
            if (!Simulation) return;
            if (f.Tab) OverlayToggleRequested?.Invoke();
            if (f.R)
            {
                EndGesture(false);
                if (ResetRequested != null) ResetRequested();
                else Simulation.ResetAllOpticsToInitial();
                return;
            }
            if (f.Escape || f.RightDown)
            {
                EndGesture(false); Simulation.Select(null); SetHover(null);
                if (f.Escape) EscapeRequested?.Invoke();
                return;
            }
            if (f.Undo || f.Redo)
            {
                EndGesture(true);
                if (f.Undo) Simulation.History.Undo(); else Simulation.History.Redo();
                return;
            }
            bool blocked = PointerBlocked?.Invoke(f.MousePosition) == true;
            if (f.HasMouse && TryScreenToWorld(f.MousePosition,out Vector2 world))
            {
                if (!gesture) SetHover(blocked ? null : Pick(world));
                if (f.LeftDown && !blocked)
                {
                    BeginGesture(world);
                    if (!gesture) BoardPressed?.Invoke(world);
                }
                if (gesture && (f.LeftHeld || f.LeftUp)) DragTo(world,f.Shift);
            }
            if (f.LeftUp || !f.HasMouse) EndGesture(true);
            if (gesture) return;
            int steps = f.Q || f.LeftArrow ? -1 : f.E || f.RightArrow ? 1 : 0;
            if (!blocked && f.Scroll != 0f) steps += f.Scroll > 0f ? 1 : -1;
            RotateSelection(steps,f.Shift);
        }
    }
}
