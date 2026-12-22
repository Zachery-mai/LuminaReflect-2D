// Module 2: 镜面交互与游戏逻辑 (袁张杰)
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.GameplayLogic
{
    /// <summary>可操控元件的姿态、约束及碰撞安全移动。所有玩家输入均经过相同的几何检查。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(OpticalSurfaceBehaviour))]
    public sealed class InteractableOptic : LevelPart
    {
        [SerializeField] private int opticId;
        [SerializeField] private bool authoredPoses;
        [SerializeField] private OpticPose initialPose, solutionPose;
        public OpticConstraints Constraints = new OpticConstraints();
        public LayerMask ObstacleLayers = ~0;
        private readonly List<Collider2D> overlaps = new List<Collider2D>();
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private OpticalSurfaceBehaviour surface;
        private const float Skin = .0002f;
        public int OpticId => opticId != 0 ? opticId : GetInstanceID();
        public OpticPose InitialPose => initialPose;
        public OpticPose SolutionPose => solutionPose;
        public OpticPose Pose => new OpticPose(transform.position,transform.eulerAngles.z);
        public bool IsSelected { get; internal set; }
        public bool IsHovered { get; internal set; }
        public Collider2D Shape => surface.Shape;
        private ContactFilter2D Filter => new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = ObstacleLayers };

        private void Awake()
        {
            surface = GetComponent<OpticalSurfaceBehaviour>();
            // 独立静态碰撞器没有可用于形状扫掠的刚体；为可移动元件创建运动学刚体。
            if (!GetComponentInParent<Rigidbody2D>())
                gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            if (!authoredPoses) initialPose = solutionPose = Pose;
        }

        public void Configure(int id, OpticPose initial, OpticPose solution, OpticConstraints constraints)
        {
            // 编辑模式验证及未激活布局可先于 Awake 配置元件，移动检查同样需要碰撞形状。
            if (!surface) surface = GetComponent<OpticalSurfaceBehaviour>();
            if (Simulation) Simulation.CheckOpticId(this,id == 0 ? GetInstanceID() : id);
            opticId = id;
            initialPose = initial;
            solutionPose = solution;
            authoredPoses = true;
            Constraints = constraints ?? new OpticConstraints();
            Restore(initialPose);
        }

        internal void Restore(OpticPose pose)
        {
            transform.SetPositionAndRotation(new Vector3(pose.Position.x,pose.Position.y,transform.position.z),
                Quaternion.Euler(0,0,pose.AngleDeg));
            MarkDirty();
        }

        private bool IsGravityField => surface && surface.SurfaceType == OpticsCore.OpticalSurfaceType.GravityWell;

        private bool IsObstacle(Collider2D c)
        {
            if (!c || c == Shape || c.transform.IsChildOf(transform)) return false;
            // 黑洞引力场外圈为无形力场而非刚体墙；其他元件可自由进入外围引力晕，仅避开事件视界核心。
            if (c.TryGetComponent<OpticalSurfaceBehaviour>(out var other) &&
                other.SurfaceType == OpticsCore.OpticalSurfaceType.GravityWell)
                return false;
            return true;
        }

        // OverlapBox 是宽阶段；多边形、旋转盒和偏置盒以真实形状距离做窄阶段判定。
        private float Clearance(float margin)
        {
            if (IsGravityField) return GravityCoreClearance(transform.position, margin);
            var bounds = Shape.bounds;
            Physics2D.OverlapBox(bounds.center, (Vector2)bounds.size + Vector2.one * (2f * margin),
                0f,Filter,overlaps);
            float nearest = float.PositiveInfinity;
            foreach (var c in overlaps)
                if (IsObstacle(c)) nearest = Mathf.Min(nearest,Shape.Distance(c).distance);
            return nearest;
        }

        private float GravityCoreClearance(Vector2 center, float margin)
        {
            float coreR = surface.EventHorizonRadius + 0.08f;
            Physics2D.OverlapCircle(center, coreR + margin, Filter, overlaps);
            float nearest = float.PositiveInfinity;
            foreach (var c in overlaps)
            {
                if (!IsObstacle(c)) continue;
                Vector2 closest = c.ClosestPoint(center);
                nearest = Mathf.Min(nearest, Vector2.Distance(center, closest) - coreR);
            }
            return nearest;
        }

        private void SetPosition(Vector2 point)
        {
            transform.position = new Vector3(point.x,point.y,transform.position.z);
            Physics2D.SyncTransforms();
        }

        // Cast 扫过整段而不是只查鼠标终点，单帧跨过薄墙仍会命中。
        private Vector2 Reachable(Vector2 start, Vector2 end)
        {
            Vector2 delta = end - start;
            float length = delta.magnitude;
            if (length < Skin) return start;
            if (IsGravityField) return end;
            Vector2 dir = delta / length;
            Shape.Cast(dir,Filter,hits,length,false);
            float travel = length;
            foreach (var hit in hits)
                if (IsObstacle(hit.collider) && Vector2.Dot(dir,hit.normal) < -.00001f)
                    travel = Mathf.Min(travel,Mathf.Max(0f,hit.distance - Skin));
            return start + dir * travel;
        }

        private Vector2 MoveLeg(Vector2 start,Vector2 target)
        {
            Vector2 end = Reachable(start,target);
            if (end == start) return start;
            SetPosition(end);
            if (Clearance(Skin) >= -0.00001f) return end;
            // 物理扫掠使用接触容差；若终点已微微重合，二分退回最后一个安全点。
            Vector2 safe = start,blocked = end;
            for (int i = 0; i < 16 && (safe-blocked).sqrMagnitude > Skin*Skin; i++)
            {
                Vector2 mid = (safe+blocked)*.5f;
                SetPosition(mid);
                if (Clearance(Skin) < -0.00001f) blocked = mid;
                else safe = mid;
            }
            SetPosition(safe);
            return safe;
        }

        /// <summary>先扫掠到首次碰撞；从该安全点尝试剩余的 X、Y 位移，得到贴墙滑动。</summary>
        public bool TryMoveTo(Vector2 requested)
        {
            if (!Shape || !Shape.enabled) return false;
            Physics2D.SyncTransforms();
            Vector2 start = transform.position;
            Vector2 target = Constraints.ClampPosition(requested,initialPose.Position);
            Vector2 best = MoveLeg(start,target);
            if (Constraints.MoveMode == MoveConstraintMode.Area && (target - best).sqrMagnitude > Skin * Skin)
            {
                best = MoveLeg(best,new Vector2(target.x,best.y));
                best = MoveLeg(best,new Vector2(best.x,target.y));
            }
            if (best == start) return false;
            MarkDirty();
            return true;
        }

        /// <summary>按最小障碍净距限制每步转角，保证边缘移动不超过该净距，不能旋穿薄障碍。</summary>
        public bool TryRotateTo(float requested)
        {
            if (!Constraints.CanRotate || !Shape || !Shape.enabled) return false;
            Physics2D.SyncTransforms();
            float start = transform.eulerAngles.z;
            float target = Constraints.ClampAngle(requested,start);
            float remaining = Constraints.RotationTravel(start,target);
            Vector2 center = transform.position;
            var bounds = Shape.bounds;
            float radius = Vector2.Distance(center,bounds.center) + ((Vector2)bounds.extents).magnitude;
            float angle = start;
            // 净距接近零时停止，防止接触点处产生无限小步。
            for (int i = 0; i < 64 && Mathf.Abs(remaining) > .0001f; i++)
            {
                float arc = Mathf.Abs(remaining) * Mathf.Deg2Rad * radius;
                float gap = Clearance(arc + Skin);
                float step = float.IsPositiveInfinity(gap) || radius == 0f ? Mathf.Abs(remaining) :
                    Mathf.Min(Mathf.Abs(remaining),Mathf.Max(0f,gap - Skin) / radius * Mathf.Rad2Deg);
                if (step < .0001f) break;
                float signedStep = Mathf.Sign(remaining) * step;
                angle += signedStep;
                remaining -= signedStep;
                transform.rotation = Quaternion.Euler(0,0,angle);
                Physics2D.SyncTransforms();
            }
            if (Mathf.Abs(Mathf.DeltaAngle(start,angle)) < .0001f) return false;
            MarkDirty();
            return true;
        }
    }
}
