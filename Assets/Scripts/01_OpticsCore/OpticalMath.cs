// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>玻璃内部的一段传播。NextDirection 是穿出或全内反射后的单位方向。</summary>
    public struct InternalRayStep
    {
        public Vector2 StartPoint, EndPoint, Normal, NextDirection;
        public bool DidHit, IsTIR;
    }

    /// <summary>世界空间二维几何；角度单位为度，法线指向入射介质。</summary>
    public static class OpticalMath
    {
        internal static bool IsFinite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        internal static bool IsFinite(Vector2 v) => IsFinite(v.x) && IsFinite(v.y);
        private static double Cross(Vector2 a, Vector2 b) => (double)a.x * b.y - (double)a.y * b.x;

        /// <summary>由夹角余弦求角度，同时钳制浮点舍入引起的越界。</summary>
        internal static float AngleDeg(Vector2 a, Vector2 b)
        {
            double dot = (double)a.x * b.x + (double)a.y * b.y;
            double length = Math.Sqrt(((double)a.x * a.x + (double)a.y * a.y) *
                                      ((double)b.x * b.x + (double)b.y * b.y));
            if (length == 0) return 0f;
            return (float)(Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot / length))) * 180.0 / Math.PI);
        }

        /// <summary>反射方向；背向、零向量或无效输入返回零向量。</summary>
        public static Vector2 Reflect(Vector2 incidentDir, Vector2 normal) =>
            Reflect(incidentDir, normal, out _, out _);

        /// <summary>分解切向与法向分量，只将法向分量取反，即 R = D - 2(D·N)N。</summary>
        public static Vector2 Reflect(Vector2 incidentDir, Vector2 normal,
            out float incidentAngleDeg, out float reflectedAngleDeg)
        {
            incidentAngleDeg = reflectedAngleDeg = 0f;
            Vector2 d = incidentDir.normalized;
            Vector2 n = normal.normalized;
            float dot = Vector2.Dot(d, n);
            if (!IsFinite(dot) || dot >= 0f) return Vector2.zero;
            Vector2 reflected = (d - 2f * dot * n).normalized;
            incidentAngleDeg = AngleDeg(-d, n);
            reflectedAngleDeg = AngleDeg(reflected, n);
            return reflected;
        }

        /// <summary>镀膜面与几何法线须同向超过 0.7；薄边吸收，双面元件也允许反向镀膜。</summary>
        public static bool TryResolveMirrorNormal(Vector2 incidentDir, Vector2 hitNormal,
            Vector2 reflectiveNormal, bool isDoubleSided, out Vector2 normal)
        {
            Vector2 semantic = reflectiveNormal.normalized;
            float alignment = Vector2.Dot(hitNormal.normalized, semantic);
            if (isDoubleSided && alignment < 0f)
            {
                semantic = -semantic;
                alignment = -alignment;
            }
            if (alignment > 0.7f && Vector2.Dot(incidentDir, semantic) < 0f)
            {
                normal = semantic;
                return true;
            }
            normal = Vector2.zero;
            return false;
        }

        /// <summary>由斯涅尔定律求透射方向。全反射时返回 false 并置 isTIR；非法输入仅返回 false。</summary>
        public static bool TryRefract(Vector2 dir, Vector2 normal, float n1, float n2,
            out Vector2 refractedDir, out bool isTIR)
        {
            refractedDir = Vector2.zero;
            isTIR = false;
            if (!IsFinite(n1) || !IsFinite(n2) || n1 <= 0f || n2 <= 0f) return false;
            Vector2 d = dir.normalized;
            Vector2 n = normal.normalized;
            if (d == Vector2.zero || n == Vector2.zero || !IsFinite(d) || !IsFinite(n)) return false;
            // 切向分量满足 n1*sin(i) = n2*sin(t)。用叉积直接求 sin(i)，避免小角度消减。
            double cosI = -Vector2.Dot(d, n);
            if (cosI < 0) return false;
            double eta = (double)n1 / n2;
            double sinT = eta * Cross(n, d);
            double k = 1.0 - sinT * sinT;
            if (k < -1e-7)
            {
                isTIR = true;
                return false;
            }
            // 等价于 eta*D + (eta*cos(i)-sqrt(k))*N，切向/法向正交分解更稳定。
            Vector2 tangent = new Vector2(-n.y, n.x);
            refractedDir = ((float)sinT * tangent - (float)Math.Sqrt(Math.Max(0.0, k)) * n).normalized;
            return true;
        }

        /// <summary>联立 O+tD=A+u(B-A)，分别叉乘边向量与射线方向求 t、u；距离以世界单位计。</summary>
        public static bool IntersectRaySegment(Vector2 origin, Vector2 direction, Vector2 a, Vector2 b,
            out float distance, out Vector2 point, float minDistance = 0f)
        {
            distance = 0f;
            point = Vector2.zero;
            Vector2 edge = b - a;
            double directionLength = Math.Sqrt((double)direction.x * direction.x + (double)direction.y * direction.y);
            double edgeLength = Math.Sqrt((double)edge.x * edge.x + (double)edge.y * edge.y);
            // 先使用原方向解参数，再把 t 转为世界距离。过早单精度归一化会使恰好命中顶点的 u 越界。
            double denominator = Cross(direction, edge);
            if (Math.Abs(denominator) <= 1e-10 * directionLength * edgeLength) return false;
            Vector2 delta = a - origin;
            double t = Cross(delta, edge) / denominator * directionLength;
            double u = Cross(delta, direction) / denominator;
            if (!(t > Math.Max(0.0, minDistance) && t <= float.MaxValue) || double.IsNaN(u)) return false;
            var intersection = new Vector2((float)(a.x + u * edge.x), (float)(a.y + u * edge.y));
            // 追踪引擎传入的方向已经归一化。越界时仅接纳舍入后与端点坐标完全相等的交点。
            if ((u < 0.0 && !intersection.Equals(a)) || (u > 1.0 && !intersection.Equals(b))) return false;
            distance = (float)t;
            point = intersection;
            return true;
        }

        // 以第一个顶点为局部原点求有向面积，平移不改变绕序。
        internal static int Winding(IReadOnlyList<Vector2> polygon)
        {
            double twiceArea = 0;
            for (int i = 2; i < polygon.Count; i++)
                twiceArea += Cross(polygon[i - 1] - polygon[0], polygon[i] - polygon[0]);
            return twiceArea > 0 ? 1 : twiceArea < 0 ? -1 : 0;
        }

        // 面向约束既选中入/出射壁，也排除了刚离开的内壁，无需把起点推过很薄的玻璃。
        internal static bool TryPolygonHit(IReadOnlyList<Vector2> polygon, int winding, Vector2 origin,
            Vector2 dir, bool fromInside, float maxDistance, out Vector2 point, out Vector2 normal,
            out float distance)
        {
            point = normal = Vector2.zero;
            distance = maxDistance;
            bool found = false;
            int edgeCount = polygon.Count == 2 ? 1 : polygon.Count;
            if (polygon.Count != 2 && winding == 0) return false;
            for (int i = 0; i < edgeCount; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                Vector2 edge = b - a;
                Vector2 outward = new Vector2(edge.y, -edge.x).normalized;
                if (winding < 0) outward = -outward;
                if (polygon.Count == 2 && Vector2.Dot(dir, outward) > 0f) outward = -outward;
                Vector2 facing = fromInside ? -outward : outward;
                if (Vector2.Dot(dir, facing) >= 0f) continue;
                if (!IntersectRaySegment(origin, dir, a, b, out float t, out Vector2 p) || t > distance) continue;
                // 顶点击中两条边时，取更正对入射方向的一面。
                if (found && t == distance && Vector2.Dot(dir, facing) >= Vector2.Dot(dir, normal)) continue;
                found = true;
                point = p;
                normal = facing;
                distance = t;
            }
            return found;
        }

        /// <summary>2D 虫洞刚体仿射变换：将入射点与方向从入口局部坐标系映射到出口局部坐标系。</summary>
        public static void TransformThroughPortal(Vector2 hitPoint, Vector2 incomingDir,
            Vector2 inCenter, Vector2 inNormal, Vector2 inTangent,
            Vector2 outCenter, Vector2 outNormal, Vector2 outTangent,
            out Vector2 exitOrigin, out Vector2 exitDirection)
        {
            Vector2 nIn = inNormal.normalized, tIn = inTangent.normalized;
            Vector2 nOut = outNormal.normalized, tOut = outTangent.normalized;
            // 入射偏移沿入口切向投影并反向镜像，确保穿越虫洞后左右手系一致。
            float localOffset = Vector2.Dot(hitPoint - inCenter, tIn);
            float dirT = Vector2.Dot(incomingDir.normalized, tIn);
            float dirN = Vector2.Dot(incomingDir.normalized, nIn);
            // 无论从虫洞哪一侧射入，出射方向都从出口法线正向射出，保留入射切向夹角。
            float forwardComp = Mathf.Abs(dirN);
            exitDirection = (nOut * forwardComp - tOut * dirT).normalized;
            if (exitDirection == Vector2.zero) exitDirection = nOut;
            exitOrigin = outCenter - tOut * localOffset;
        }

        /// <summary>曲面镜连续法线计算：基于圆弧曲率中心计算击中点的精确局部反射法线。</summary>
        public static bool TryResolveCurvedMirrorNormal(Vector2 hitPoint, Vector2 incidentDir,
            Vector2 mirrorCenter, Vector2 baseNormal, float curvatureRadius, bool isConcave, out Vector2 normal)
        {
            Vector2 nBase = baseNormal.normalized;
            float r = Mathf.Max(0.4f, curvatureRadius);
            // 凹面镜曲率中心在镜面前方 +nBase*r；凸面镜在镜面后方 -nBase*r。
            Vector2 focalOrigin = mirrorCenter + (isConcave ? nBase : -nBase) * r;
            Vector2 radial = isConcave ? (focalOrigin - hitPoint) : (hitPoint - focalOrigin);
            if (radial.sqrMagnitude < 1e-6f) radial = nBase;
            normal = radial.normalized;
            if (Vector2.Dot(normal, nBase) < 0.25f) normal = nBase;
            return Vector2.Dot(incidentDir.normalized, normal) < -0.001f;
        }

        /// <summary>引力透镜四阶龙格-库塔（RK4）光线步进：返回弯曲折线采样点，并判定是否落入事件视界被吞噬。</summary>
        public static List<Vector2> TraceGravityWellRK4(Vector2 entryPoint, Vector2 entryDir,
            Vector2 wellCenter, float strength, float horizonRadius, float influenceRadius,
            int maxSteps, float stepSize, out Vector2 exitDir, out bool swallowed)
        {
            var points = new List<Vector2>(32) { entryPoint };
            Vector2 pos = entryPoint;
            Vector2 dir = entryDir.normalized;
            swallowed = false;
            float rMaxSq = influenceRadius * influenceRadius * 1.02f;
            float rHorSq = horizonRadius * horizonRadius;
            float gm = Mathf.Clamp(strength, 0.05f, 12f);

            Vector2 Accel(Vector2 p)
            {
                Vector2 toCenter = wellCenter - p;
                float distSq = Mathf.Max(toCenter.sqrMagnitude, rHorSq * 0.45f);
                float dist = Mathf.Sqrt(distSq);
                // 广义相对论类比有效偏折加速度 a = GM * r_hat / r^2.15（仅保留垂直速度分量以保持光速恒定 c=1）
                Vector2 g = toCenter / (dist * distSq + 0.08f) * gm;
                return g;
            }

            for (int step = 0; step < maxSteps; step++)
            {
                // RK4 积分保持单位光速方向
                Vector2 k1x = dir;
                Vector2 k1v = Accel(pos);
                k1v -= Vector2.Dot(k1v, dir) * dir;

                Vector2 d2 = (dir + 0.5f * stepSize * k1v).normalized;
                Vector2 k2x = d2;
                Vector2 k2v = Accel(pos + 0.5f * stepSize * k1x);
                k2v -= Vector2.Dot(k2v, d2) * d2;

                Vector2 d3 = (dir + 0.5f * stepSize * k2v).normalized;
                Vector2 k3x = d3;
                Vector2 k3v = Accel(pos + 0.5f * stepSize * k2x);
                k3v -= Vector2.Dot(k3v, d3) * d3;

                Vector2 d4 = (dir + stepSize * k3v).normalized;
                Vector2 k4x = d4;
                Vector2 k4v = Accel(pos + stepSize * k3x);
                k4v -= Vector2.Dot(k4v, d4) * d4;

                pos += (stepSize / 6f) * (k1x + 2f * k2x + 2f * k3x + k4x);
                dir = (dir + (stepSize / 6f) * (k1v + 2f * k2v + 2f * k3v + k4v)).normalized;
                points.Add(pos);

                float distSq = (pos - wellCenter).sqrMagnitude;
                if (distSq <= rHorSq)
                {
                    swallowed = true;
                    break;
                }
                if (step > 1 && distSq >= rMaxSq)
                    break;
            }
            exitDir = dir;
            return points;
        }

        /// <summary>按柯西色散规律返回 RGB 三原色对应的有效折射率（红光偏低、蓝光偏高）。</summary>
        public static float DispersionIndex(float baseIndex, LaserColor primary, float strength)
        {
            float s = Mathf.Clamp(strength, 0f, 0.35f);
            float offset = primary == LaserColor.Red ? -s : primary == LaserColor.Blue ? s * 1.15f : 0f;
            return Mathf.Max(1.01f, baseIndex + offset);
        }

        /// <summary>将复色光拆分为所含的独立三原色通道（红/绿/蓝），用于色散分光。</summary>
        public static LaserColor[] SplitPrimaries(LaserColor color)
        {
            int count = ((color & LaserColor.Red) != 0 ? 1 : 0) +
                        ((color & LaserColor.Green) != 0 ? 1 : 0) +
                        ((color & LaserColor.Blue) != 0 ? 1 : 0);
            if (count == 0) return Array.Empty<LaserColor>();
            var channels = new LaserColor[count];
            int idx = 0;
            if ((color & LaserColor.Red) != 0) channels[idx++] = LaserColor.Red;
            if ((color & LaserColor.Green) != 0) channels[idx++] = LaserColor.Green;
            if ((color & LaserColor.Blue) != 0) channels[idx++] = LaserColor.Blue;
            return channels;
        }

        /// <summary>从入射点沿玻璃内方向逐壁求交。每次迭代产生一段，调用方可在任一步剪枝。</summary>
        public static IEnumerable<InternalRayStep> TraceInsideConvexPolygon(IReadOnlyList<Vector2> polygon,
            Vector2 start, Vector2 internalDir, float refractiveIndex, int maxSegments = 64,
            float maxRayDistance = 40f)
        {
            if (polygon == null || polygon.Count < 3 || !IsFinite(refractiveIndex) || refractiveIndex <= 0f ||
                !IsFinite(maxRayDistance) || maxRayDistance <= 0f) yield break;
            Vector2 dir = internalDir.normalized;
            int winding = Winding(polygon);
            if (winding == 0 || dir == Vector2.zero || !IsFinite(dir)) yield break;
            for (int i = 0; i < maxSegments; i++)
            {
                var step = new InternalRayStep { StartPoint = start };
                if (!TryPolygonHit(polygon, winding, start, dir, true, maxRayDistance,
                        out step.EndPoint, out step.Normal, out _))
                {
                    step.EndPoint = start + dir * maxRayDistance;
                    yield return step;
                    yield break;
                }
                step.DidHit = true;
                TryRefract(dir, step.Normal, refractiveIndex, 1f, out step.NextDirection, out step.IsTIR);
                if (step.IsTIR) step.NextDirection = Reflect(dir, step.Normal);
                yield return step;
                if (!step.IsTIR) yield break;
                start = step.EndPoint;
                dir = step.NextDirection;
            }
        }
    }
}
