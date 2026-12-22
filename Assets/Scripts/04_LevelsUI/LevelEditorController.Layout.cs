// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lumina.GameplayLogic;
using Lumina.OpticsCore;
using UnityEngine;

namespace Lumina.LevelsUI
{
    /// <summary>工坊以关卡模型作为蓝图，复用正式关卡的装配与校验。编辑用的临时手柄不属于蓝图。</summary>
    public sealed partial class LevelEditorController
    {
        private string[] versions = Array.Empty<string>();
        private int versionIndex;
        private string directoryOverride;

        /// <summary>默认沿用旧版自制关卡目录，测试可切换到独立的临时目录。</summary>
        public string CustomDirectory
        {
            get => directoryOverride ?? Path.Combine(Application.persistentDataPath, "CustomLevels");
            set { directoryOverride = value; versions = Array.Empty<string>(); versionIndex = 0; }
        }

        /// <summary>按原始 ID 把场上位姿写回副本，避免从碰撞体猜测墙体、闸门、开关类型及可交互性。</summary>
        private LevelData SnapshotCurrentLevel()
        {
            var d = JsonUtility.FromJson<LevelData>(JsonUtility.ToJson(loader.Current));
            var poses = simulation.Optics.ToDictionary(o => o.OpticId, o => o.Pose);
            foreach (var o in d.optics)
            {
                if (!poses.TryGetValue(o.id, out var p)) continue;
                if (p.Near(new OpticPose(o.initialPos, o.initialAngleDeg))) continue;
                o.initialPos = p.Position;
                o.initialAngleDeg = p.AngleDeg;
                if (!o.interactive)
                {
                    o.solutionPos = p.Position;
                    o.solutionAngleDeg = p.AngleDeg;
                }
                else
                {
                    var c = o.constraints.ToConstraints();
                    o.solutionPos = c.ClampPosition(o.solutionPos, p.Position);
                    o.solutionAngleDeg = c.ClampAngle(o.solutionAngleDeg, p.AngleDeg);
                }
            }
            foreach (var item in d.obstacles.Concat(d.receivers).Concat(d.switches).Concat(d.gates).Concat(d.hazards))
            {
                var p = poses[item.id];
                if (p.Near(new OpticPose(item.position, item.angleDeg))) continue;
                if (item is GateData g) g.openPosition += p.Position - g.position;
                item.position = p.Position;
                item.angleDeg = p.AngleDeg;
            }
            return d;
        }

        private bool CheckLayout(LevelData d)
        {
            if (d == null) { SetStatus("文件中没有关卡数据。"); return false; }
            try
            {
                LevelCatalog.Validate(d);
                var inventory = d.optics.Where(o => o.fromInventory).ToArray();
                if (inventory.Length > 4 || inventory.Any(o => !o.interactive ||
                    o.constraints.ToConstraints().MoveMode == MoveConstraintMode.Locked))
                {
                    SetStatus("背包最多放入四个元件，且每个元件都须允许移动。");
                    return false;
                }
                foreach (var o in d.optics)
                {
                    o.type = LevelCatalog.Named<OpticalSurfaceType>(o.type).ToString();
                    if (o.type == "Portal" && o.linkId == 0) o.linkId = 1;
                }
                if (d.optics.Where(o => o.type == "Portal").GroupBy(o => o.linkId).Any(g => g.Count() != 2))
                {
                    SetStatus("虫洞配对错误。同一编号必须恰好对应两个虫洞。");
                    return false;
                }
                return true;
            }
            catch (InvalidDataException ex)
            {
                SetStatus("布局无效。\n" + ex.Message);
                return false;
            }
        }

        private void SwapLayout(LevelData d)
        {
            if (playTestMode || !CheckLayout(d)) return;
            var old = SnapshotCurrentLevel();
            d.id = 900;
            d.chapter = "星穹工坊";
            previousDraft = old;
            showingBlueprints = false;
            loader.LoadLevelData(d);
            SetStatus("布局已切换。可在蓝图页换回上一份布局。");
        }

        private void ApplyEdit(LevelData d, int selectedId, string message)
        {
            // 机关和几何可能已改变，不能继续用原关卡的路线标签作判定。
            d.routes = null;
            if (!CheckLayout(d)) return;
            loader.LoadLevelData(d);
            if (selectedId != 0) simulation.Select(simulation.Optics.First(o => o.OpticId == selectedId));
            SetStatus(message);
        }

        private static int FreeId(LevelData d)
        {
            var used = new HashSet<int>(d.emitters.Select(e => e.id).Concat(d.optics.Select(o => o.id)));
            foreach (var i in d.obstacles.Concat(d.receivers).Concat(d.switches).Concat(d.gates).Concat(d.hazards))
                used.Add(i.id);
            int id = 500;
            while (used.Contains(id) || used.Contains(id + 1)) id++;
            return id;
        }

        /// <summary>用旋转包围盒检测空位，成对添加时同时给第一件保留间隔，避免新生成的机关相互叠放。</summary>
        private bool FindSpace(Vector2 size, float angle, out Vector2 position, Vector2? reserved = null)
        {
            Physics2D.SyncTransforms();
            var radius = size.magnitude * .5f;
            for (int k = 0; k < 240; k++)
            {
                float theta = k * 137.508f * Mathf.Deg2Rad;
                float r = Mathf.Sqrt(k) * .43f;
                position = new Vector2(Mathf.Cos(theta) * r, Mathf.Sin(theta) * r * .62f);
                if (Mathf.Abs(position.x) + radius > 7.5f || Mathf.Abs(position.y) + radius > 4.1f) continue;
                if (reserved.HasValue && Vector2.Distance(position, reserved.Value) < radius + 1.1f) continue;
                if (Physics2D.OverlapBox(position, size + Vector2.one * .18f, angle)) continue;
                return true;
            }
            position = default;
            SetStatus("没有足够的空位。请先移动或删除部分元件。");
            return false;
        }

        private void AddOptic(string type, Vector2 size, float angle, LaserColor color = LaserColor.White)
        {
            if (!FindSpace(size, angle, out var p)) return;
            var d = SnapshotCurrentLevel();
            int id = FreeId(d);
            var optic = new OpticData {
                id = id, type = type, color = color.ToString(), size = size, interactive = true,
                initialPos = p, solutionPos = p, initialAngleDeg = angle, solutionAngleDeg = angle,
                constraints = FullBenchConstraints(type != "EnergyAmplifier" && type != "GravityWell")
            };
            if (type == "RefractiveBlock")
            {
                optic.polygon = new[] { new Vector2(-1.4f, -.8f), new Vector2(1.4f, -.8f), new Vector2(0f, 1.62f) };
                optic.refractiveIndex = 1.54f;
                optic.isDispersive = true;
            }
            if (type == "GravityWell") optic.gravityStrength = .6f;
            if (type == "Portal")
            {
                if (!FindSpace(size, -angle, out var other, p)) return;
                int link = 1;
                while (d.optics.Any(o => o.type == "Portal" && o.linkId == link)) link++;
                optic.linkId = link;
                var mate = new OpticData {
                    id = id + 1, type = type, size = size, color = "White", interactive = true,
                    linkId = link, initialPos = other, solutionPos = other,
                    initialAngleDeg = -angle, solutionAngleDeg = -angle, constraints = FullBenchConstraints()
                };
                d.optics = d.optics.Append(mate).ToArray();
            }
            d.optics = d.optics.Append(optic).ToArray();
            ApplyEdit(d, id, type == "Portal" ? $"新增虫洞对 #{optic.linkId}。删除一端会同时移除另一端。" : "已添加" + OpticName(optic) + "。");
        }

        private void AddBody(string name, Vector2 size)
        {
            if (!FindSpace(size, 0, out var p)) return;
            var d = SnapshotCurrentLevel();
            int id = FreeId(d);
            switch (name)
            {
                case "接收器":
                    d.receivers = d.receivers.Append(new ReceiverData { id = id, position = p, size = size, requiredColor = "None" }).ToArray();
                    break;
                case "危险核":
                    d.hazards = d.hazards.Append(new HazardData { id = id, position = p, size = size }).ToArray();
                    break;
                case "黑曜墙":
                    d.obstacles = d.obstacles.Append(new ObstacleData { id = id, position = p, size = size }).ToArray();
                    break;
                case "开关与闸门":
                    var swSize = Vector2.one * .55f;
                    if (!FindSpace(swSize, 0, out var pad, p)) return;
                    d.switches = d.switches.Append(new SwitchData {
                        id = id, position = pad, size = swSize, requiredColor = "None", mode = "Hold"
                    }).ToArray();
                    d.gates = d.gates.Append(new GateData {
                        id = id + 1, position = p, size = size, logic = "Any", switchIds = new[] { id },
                        openPosition = p + Vector2.right * (p.x > 0 ? -1.8f : 1.8f)
                    }).ToArray();
                    break;
            }
            ApplyEdit(d, id, "已添加" + name + "。");
        }

        private void DeleteSelected()
        {
            if (!simulation.Selected) { SetStatus("请先选中要删除的元件。"); return; }
            int id = simulation.Selected.OpticId;
            var d = SnapshotCurrentLevel();
            if (d.receivers.Length == 1 && d.receivers[0].id == id)
            {
                SetStatus("请至少保留一个接收器。");
                return;
            }
            var portal = d.optics.FirstOrDefault(o => o.id == id && o.type == "Portal");
            var gate = d.gates.FirstOrDefault(g => g.id == id);
            d.optics = d.optics.Where(o => o.id != id && (portal == null || o.type != "Portal" || o.linkId != portal.linkId)).ToArray();
            d.receivers = d.receivers.Where(r => r.id != id).ToArray();
            d.hazards = d.hazards.Where(h => h.id != id).ToArray();
            d.obstacles = d.obstacles.Where(w => w.id != id).ToArray();
            foreach (var g in d.gates) g.switchIds = g.switchIds.Where(i => i != id).ToArray();
            d.gates = d.gates.Where(g => g.id != id && g.switchIds.Length > 0).ToArray();
            int oldCount = d.switches.Length + loader.Current.gates.Length;
            d.switches = d.switches.Where(s => s.id != id && (gate == null || !gate.switchIds.Contains(s.id) ||
                d.gates.Any(g => g.switchIds.Contains(s.id)))).ToArray();
            bool pair = oldCount - d.switches.Length - d.gates.Length > 1;
            ApplyEdit(d, 0, portal != null ? "已删除整对虫洞。" : pair ? "已移除闸门及对应开关。" : "已删除所选元件。");
        }

        private void ChangeSource(bool rotate)
        {
            var d = SnapshotCurrentLevel();
            var e = d.emitters[0];
            if (rotate) e.direction = Quaternion.Euler(0, 0, 15) * e.direction;
            else e.color = NextColor(e.color, false);
            var angle = Mathf.RoundToInt(Mathf.Atan2(e.direction.y, e.direction.x) * Mathf.Rad2Deg);
            ApplyEdit(d, 0, $"光源  ·  {ColorName(e.color)}  /  {angle}°");
        }

        private void ReadVersions()
        {
            try
            {
                versions = Directory.Exists(CustomDirectory)
                    ? Directory.GetFiles(CustomDirectory, "custom_level*.json").OrderByDescending(p => p, StringComparer.Ordinal).ToArray()
                    : Array.Empty<string>();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                versions = Array.Empty<string>();
                SetStatus("无法访问自制关卡目录。");
            }
            versionIndex = 0;
            UpdateVersionButton();
        }

        private void NextVersion()
        {
            if (versions.Length == 0) return;
            versionIndex = (versionIndex + 1) % versions.Length;
            UpdateVersionButton();
            SetStatus("已选择存档\n" + Path.GetFileName(versions[versionIndex]));
        }

        private void UpdateVersionButton()
        {
            versionButton.interactable = versions.Length > 1;
            versionButton.GetComponentInChildren<UnityEngine.UI.Text>(true).text = versions.Length == 0
                ? "尚无存档" : versions.Length == 1 ? "存档  1 / 1" : $"存档  {versions.Length - versionIndex} / {versions.Length}  ·  切换";
            versionHint.text = versions.Length == 0 ? "导出 JSON 可新建存档" :
                versions.Length == 1 ? "点击「载入 JSON」打开" : "点击切换，载入后生效";
        }

        private void ExportJson()
        {
            if (playTestMode) return;
            var d = SnapshotCurrentLevel();
            if (!CheckLayout(d)) return;
            try
            {
                Directory.CreateDirectory(CustomDirectory);
                int number = 1;
                string path;
                do
                {
                    string file = number == 1 ? "custom_level.json" : $"custom_level_{number:0000}.json";
                    path = Path.Combine(CustomDirectory, file);
                    number++;
                } while (File.Exists(path));
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream)) writer.Write(JsonUtility.ToJson(d, true));
                GameFlowManager.Instance.CustomEditorLevel = d;
                ReadVersions();
                versionIndex = Array.IndexOf(versions, path);
                if (versionIndex < 0) versionIndex = 0;
                UpdateVersionButton();
                SetStatus($"已导出至 CustomLevels\n{Path.GetFileName(path)}");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                SetStatus("无法写入文件。请检查目录权限和剩余空间。");
            }
        }

        private void ImportJson()
        {
            if (playTestMode) return;
            if (versions.Length == 0) ReadVersions();
            if (versions.Length == 0) { SetStatus("没有可载入的关卡。请先导出 JSON。"); return; }
            try
            {
                var d = JsonUtility.FromJson<LevelData>(File.ReadAllText(versions[versionIndex]));
                SwapLayout(d);
                if (ReferenceEquals(loader.Current, d)) GameFlowManager.Instance.CustomEditorLevel = d;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                SetStatus("文件无法读取或格式错误。原布局已保留。");
            }
        }
    }
}
