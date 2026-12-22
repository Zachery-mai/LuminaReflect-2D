// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using Lumina.RenderingVFX;
using UnityEngine;
using UnityEngine.UI;

namespace Lumina.LevelsUI
{
    /// <summary>从正式关卡装配实验台，复用关卡的路线识别、脉冲计时和瞄准算法。实验不参与通关结算。</summary>
    public sealed partial class AlgorithmLabController
    {
        private LevelData specimen;
        private OpticalBenchFraming bench;
        private Vector3 originalCamera;
        private BeamSegmentPool beams;
        private Vector2 originalBeamBounds;
        private Text origin;
        private readonly Button[] samples = new Button[5];
        private readonly float[] sampleValues = new float[5];
        private InteractableOptic aimMirror;
        private Vector2[] aimStars;
        private SurveyField starMap;
        private OpticalChallenge pulseChallenge;
        private VoyageArena arena;

        private void BindBench()
        {
            var camera = input.WorldCamera ? input.WorldCamera : Camera.main;
            if (camera && camera.gameObject.scene == gameObject.scene &&
                camera.TryGetComponent(out bench))
                originalCamera = bench.transform.position;
            beams = GetComponent<BeamSegmentPool>();
            if (beams) originalBeamBounds = beams.VisibleHalfSize;
        }

        /// <summary>把完整关卡的世界原点对齐左侧实验区，裁去射向按钮区的逸出光束。</summary>
        private void FrameBench(bool gameplay)
        {
            if (!bench) return;
            var area = Rect.MinMaxRect(24, 116, 1330, 1056);
            bench.FrameLab(gameplay);
            var world = bench.WorldArea(area);
            var offset = (Vector2)bench.transform.position - world.center;
            bench.transform.position = gameplay
                ? new Vector3(offset.x, offset.y, originalCamera.z)
                : originalCamera;
            if (beams) beams.VisibleHalfSize = gameplay ? world.size * .5f : originalBeamBounds;
            if (overlay) overlay.MeasurementArea = bench.WorldArea(area);
        }

        private void BuildAppliedControls(Transform frame, Transform header)
        {
            origin = RuntimeUIBuilder.Label(header, string.Empty, 90, 44, 356, 30, 20,
                RuntimeUIBuilder.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < samples.Length; i++)
            {
                int slot = i;
                samples[i] = RuntimeUIBuilder.ActionButton(frame, "LabSample" + (i + 1),
                    0, 32, 152, 64, () => SetParameter(sampleValues[slot]));
                samples[i].gameObject.SetActive(false);
            }
        }

        private void ReleaseApplied()
        {
            if (specimen == null) return;
            if (pulseChallenge != null && simulation.Challenge == pulseChallenge) simulation.Challenge = null;
            pulseChallenge = null;
            input.BoardPressed -= AimAtStar;
            starMap?.Dispose();
            starMap = null;
            aimStars = null;
            aimMirror = null;
            specimen = null;
            arena?.Dispose();
            arena = null;
            if (!origin) return;
            origin.text = string.Empty;
            title.rectTransform.anchoredPosition = new Vector2(90, 0);
            if (!IsApplied || !isActiveAndEnabled)
                foreach (var button in samples) button.gameObject.SetActive(false);
        }

        /// <summary>取新关卡副本，在启用碰撞器前布置参考解。一次只改变一项实验条件，避免写入玩家的布局。</summary>
        private void BuildApplied()
        {
            int choice = Mathf.RoundToInt(ParameterValue);
            string sourceName;
            switch (CurrentExperiment)
            {
                case Experiment.Routes:
                    specimen = LevelCatalog.Read(8);
                    sourceName = "基础 08";
                    break;
                case Experiment.Portal:
                    specimen = CampaignLayout.Rift(5);
                    sourceName = "基础 05 · 秘境";
                    break;
                case Experiment.Amplifier:
                    specimen = CampaignLayout.Rift(8);
                    sourceName = "基础 08 · 秘境";
                    break;
                case Experiment.Pulse:
                    specimen = TrialCatalog.Read(5);
                    sourceName = "星穹试炼";
                    break;
                case Experiment.Aiming:
                    specimen = VoyageCatalog.Read(2);
                    sourceName = "远征 02";
                    // 把接收器移到当前星点，让两种追踪引擎均能报告该星点的实际命中情况。
                    aimStars = VoyageSurvey.LineStars();
                    specimen.receivers[0].position = aimStars[choice - 1];
                    break;
                case Experiment.Counterattack:
                    specimen = VoyageCatalog.Read(8);
                    sourceName = "远征 08";
                    if (choice == 2)
                    {
                        specimen.emitters[0].position *= -1;
                        specimen.emitters[0].direction *= -1;
                    }
                    break;
                default: throw new InvalidOperationException("没有对应的实战实验。");
            }
            origin.text = sourceName + " · " + specimen.title;
            title.rectTransform.anchoredPosition = new Vector2(90, 14);
            foreach (var optic in specimen.optics)
            {
                var pose = new OpticPose(optic.solutionPos, optic.solutionAngleDeg);
                if (CurrentExperiment == Experiment.Routes)
                    pose = specimen.routes[choice - 1].Pose(optic.id, pose);
                optic.initialPos = pose.Position;
                optic.initialAngleDeg = pose.AngleDeg;
                optic.fromInventory = false;
                // 前四项以控制台作单变量对照，远征两项还允许玩家直接转镜验证。
                optic.interactive &= CurrentExperiment == Experiment.Aiming || CurrentExperiment == Experiment.Counterattack;
                switch (CurrentExperiment)
                {
                    case Experiment.Portal:
                        if (optic.id == 12) optic.initialAngleDeg = ParameterValue;
                        break;
                    case Experiment.Amplifier:
                        if (optic.id == 14) optic.amplificationFactor = ParameterValue;
                        break;
                    case Experiment.Pulse:
                        // 上路的两次反射共享同一横坐标，保留各自镀膜面的厚度偏移。
                        if (optic.id == 11 || optic.id == 12) optic.initialPos.x += ParameterValue - 4.9f;
                        break;
                    case Experiment.Counterattack:
                        if (choice == 3 && optic.id == 10) optic.initialAngleDeg = 135;
                        if (choice == 3 && optic.id == 15) optic.initialAngleDeg = -45;
                        break;
                }
            }
            LevelLoader.Assemble(apparatus, specimen, new List<LevelLoader.InventorySlot>());
            foreach (var receiver in apparatus.GetComponentsInChildren<TargetReceiver>(true))
                receiver.RequiredForClear = false;
        }

        /// <summary>镜面碰撞体启用后再反推瞄准角，使用与星座遗迹相同的迭代交点和转动约束。</summary>
        private void StartApplied()
        {
            if (CurrentExperiment == Experiment.Pulse)
                simulation.Challenge = pulseChallenge = new OpticalChallenge(simulation, ChallengeRule.Synchronize);
            if (CurrentExperiment == Experiment.Aiming)
            {
                if (TryGetComponent<ProceduralSpriteFactory>(out var factory))
                    starMap = new SurveyField(factory, aimStars, false);
                input.BoardPressed += AimAtStar;
                aimMirror = apparatus.GetComponentInChildren<InteractableOptic>();
                var emitter = specimen.emitters[0];
                if (VoyageSurvey.TryAimAngle(aimMirror, emitter.position, emitter.direction,
                    specimen.receivers[0].position, out float angle))
                    aimMirror.TryRotateTo(angle);
            }
            if (CurrentExperiment == Experiment.Counterattack && TryGetComponent<ProceduralSpriteFactory>(out var art))
                arena = new VoyageArena(art, true);
        }

        private void AimAtStar(Vector2 point)
        {
            for (int i = 0; i < aimStars.Length; i++)
            {
                if (Vector2.Distance(point, aimStars[i]) > .5f) continue;
                SetParameter(i + 1);
                return;
            }
        }

        private void RefreshApplied()
        {
            int count = 0;
            void Sample(float value, string label)
            {
                var button = samples[count];
                sampleValues[count++] = value;
                button.gameObject.SetActive(true);
                RuntimeUIBuilder.ReplaceCaption(button, label);
                SetHighlight(button, Mathf.Abs(ParameterValue - value) < .001f);
            }

            switch (CurrentExperiment)
            {
                case Experiment.Routes:
                    parameter.text = $"参考路线   {ParameterValue:F0} / {specimen.routes.Length}";
                    for (int i = 0; i < specimen.routes.Length; i++) Sample(i + 1, specimen.routes[i].name);
                    break;
                case Experiment.Portal:
                    parameter.text = $"出口转角   {ParameterValue:F0}°";
                    Sample(-105, "顺时针偏转");
                    Sample(-90, "水平出射");
                    Sample(-75, "逆时针偏转");
                    break;
                case Experiment.Amplifier:
                    parameter.text = $"分光前增益   {ParameterValue:F2} 倍";
                    Sample(1.05f, "低增益");
                    Sample(1.35f, "临界增益");
                    Sample(1.65f, "关卡增益");
                    Sample(2.25f, "高增益");
                    break;
                case Experiment.Pulse:
                    parameter.text = $"反射点横坐标   {ParameterValue:F1} u";
                    Sample(3.6f, "上路先到");
                    Sample(4.9f, "同时到达");
                    Sample(5.9f, "下路先到");
                    break;
                case Experiment.Aiming:
                    parameter.text = $"目标星点   {ParameterValue:F0} / 5";
                    for (int i = 1; i <= 5; i++) Sample(i, "星点 " + i);
                    break;
                case Experiment.Counterattack:
                    parameter.text = $"反击阶段   {ParameterValue:F0} / 3";
                    Sample(1, "右上反击");
                    Sample(2, "左下反击");
                    Sample(3, "右下反击");
                    break;
            }
            for (int i = 0; i < count; i++)
            {
                var rect = (RectTransform)samples[i].transform;
                rect.anchoredPosition = new Vector2(917 + (i - (count - 1) * .5f) * 164, -64);
            }
            for (int i = count; i < samples.Length; i++) samples[i].gameObject.SetActive(false);
        }

        /// <summary>观测值来自本次追踪的实际交点、光段父链与接收器。切换后端或手动调镜时重新计算。</summary>
        private string MeasureApplied(RayTraceResult result)
        {
            bool received = result.HitSummaries.ContainsKey(80);
            switch (CurrentExperiment)
            {
                case Experiment.Routes:
                    var route = RouteResult.Measure(specimen, result);
                    if (route.Index < 0) return "尚未识别出有效路线";
                    return $"{specimen.routes[route.Index].name}   ·   有效光程 {route.Length:F2} u\n接收能量 {route.Energy:F3}";
                case Experiment.Portal:
                    foreach (var ray in result.Segments)
                    {
                        if (ray.ParentSegmentId < 0 || result.Segments[ray.ParentSegmentId].HitSurfaceId != 11) continue;
                        string status = result.HitSummaries.ContainsKey(60) ? "已照亮" : "未照亮";
                        return $"出射角 {DirectionAngle(ray):F1}°   ·   开关{status}\n接收器{(received ? "已命中" : "未命中")}";
                    }
                    return "未检测到虫洞出射光";
                case Experiment.Amplifier:
                    return EnergyLine("红光", 80) + "\n" + EnergyLine("蓝光", 81);
                case Experiment.Pulse:
                    var pulse = simulation.Challenge;
                    if (!pulse.BothHit) return "两路光束尚未全部命中";
                    return $"上路 {pulse.PathA:F2} u   /   下路 {pulse.PathB:F2} u\n" +
                        $"光程差 {pulse.Difference:F2} u   ·   {(pulse.Aligned ? "已同步" : "未同步")}";
                case Experiment.Aiming:
                    starMap?.Refresh(result, Time.time, 0, (int)ParameterValue - 1, true, received);
                    float mirrorAngle = Mathf.DeltaAngle(0, aimMirror.Pose.AngleDeg);
                    foreach (var ray in result.Segments)
                        if (ray.DidHit && ray.HitSurfaceId == 10)
                            return $"镜面转角 {mirrorAngle:F1}°   ·   {(received ? "已命中" : "未命中")}星点\n" +
                                $"入射角 {ray.IncidentAngleDeg:F1}°   /   反射角 {ray.ReflectedAngleDeg:F1}°";
                    return "未命中镜面";
                case Experiment.Counterattack:
                    return MeasureLock(result);
                default: throw new InvalidOperationException("未选择实战实验。");
            }

            string EnergyLine(string color, int id)
            {
                float energy = result.HitSummaries.TryGetValue(id, out var hit) ? hit.TotalEnergy : 0f;
                foreach (var target in simulation.Receivers)
                {
                    if (target.Surface.SurfaceId != id) continue;
                    return $"{color}   {energy:F3} / {target.MinRequiredEnergy:F2}   ·   {(target.IsLit ? "达标" : "不足")}";
                }
                return color + "接收器未安装";
            }
        }

        /// <summary>出射光的世界方位角。横轴正向为 0°，按逆时针方向计正角。</summary>
        private static float DirectionAngle(RaySegment ray) =>
            Mathf.Atan2(ray.Direction.y, ray.Direction.x) * Mathf.Rad2Deg;

        /// <summary>噬星者第一层由上向下入射，后两层由下向上入射。使用真实命中段与要求方向的点积。</summary>
        private string MeasureLock(RayTraceResult result)
        {
            int phase = (int)ParameterValue;
            bool locked = false;
            string observation = "未击中核心";
            var required = phase == 1 ? Vector2.down : Vector2.up;
            foreach (var ray in result.Segments)
            {
                if (!ray.DidHit || ray.HitSurfaceId != 80) continue;
                float alignment = Vector2.Dot(ray.Direction, required);
                locked = alignment > .91f;
                observation = $"方向点积 {alignment:F3}   ·   {(locked ? "已锁定" : "方向不符")}";
                if (locked) break;
            }
            arena?.DrawBoss(Time.time, phase - 1, 1, locked, locked, 0, 0, 0);
            return $"要求{(phase == 1 ? "向下" : "向上")}入射   ·   点积须大于 0.91\n{observation}";
        }
    }
}
