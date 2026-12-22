// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Lumina.GameplayLogic;
using Lumina.LevelsUI;
using UnityEngine;

namespace Lumina.Editor
{
    /// <summary>先检查原始 JSON，再使用正式关卡加载器。这样缺失的坐标、角度不会被 JsonUtility 补零后漏检。</summary>
    public static class LevelJsonValidator
    {
        public static LevelData Read(int id)
        {
            string resource = $"Levels/Level_{id:00}";
            var asset = Resources.Load<TextAsset>(resource);
            if (!asset) throw new InvalidDataException("未找到 Resources/" + resource);
            var level = Parse(id, asset.text);
            if (id >= 4 && (level.routes == null || level.routes.Length < 2))
                throw new InvalidDataException(resource + " 缺少多条参考光路");
            return level;
        }

        /// <summary>使用 .NET 的 JSON 读取器保留字段存在性及类型；元素名称与关卡模型的公开字段一一对应。</summary>
        public static LevelData Parse(int id, string json)
        {
            try
            {
                using (var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max))
                {
                    var root = XDocument.Load(reader).Root;
                    CheckValue(root, typeof(LevelData), $"Level_{id:00}");
                }
                LevelData data = LevelCatalog.Parse(id, json);
                CheckGeometry(data);
                return data;
            }
            catch (Exception ex) when (ex is XmlException || ex is SerializationException || ex is ArgumentException)
            {
                throw new InvalidDataException($"Level_{id:00} JSON 解析失败：{ex.Message}", ex);
            }
        }

        private static void CheckValue(XElement node, Type type, string path)
        {
            string kind = (string)node.Attribute("type");
            if (type.IsArray)
            {
                Demand(kind == "array", path, "应为数组");
                int index = 0;
                foreach (var item in node.Elements()) CheckValue(item, type.GetElementType(), $"{path}[{index++}]");
                return;
            }
            if (type == typeof(int))
            {
                Demand(kind == "number" && int.TryParse(node.Value, NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out _), path, "应为 32 位整数");
                return;
            }
            if (type == typeof(float))
            {
                Demand(kind == "number" && float.TryParse(node.Value, NumberStyles.Float, CultureInfo.InvariantCulture,
                    out float value) && !float.IsNaN(value) && !float.IsInfinity(value), path, "应为有限数值");
                return;
            }
            if (type == typeof(bool) || type == typeof(string))
            {
                Demand(kind == (type == typeof(bool) ? "boolean" : "string"), path,
                    type == typeof(bool) ? "应为布尔值" : "应为字符串");
                return;
            }

            Demand(kind == "object", path, "应为对象");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in node.Elements())
            {
                string name = (string)member.Attribute("item") ?? member.Name.LocalName;
                string memberPath = path + "." + name;
                Demand(names.Add(name), memberPath, "字段重复");
                var field = type.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                Demand(field != null, memberPath, "未知字段");
                CheckValue(member, field.FieldType, memberPath);
                if (field.FieldType == typeof(string) && name != "tutorial")
                    Demand(!string.IsNullOrWhiteSpace(member.Value), memberPath, "字段不能为空");
            }

            void Require(params string[] required)
            {
                foreach (string name in required) Demand(names.Contains(name), path + "." + name, "缺少字段");
            }

            if (type == typeof(Vector2)) Require("x", "y");
            else if (type == typeof(LevelData)) Require("id", "chapter", "title", "parMoves", "emitters", "receivers");
            else if (type == typeof(CampaignRoute)) Require("name", "clue", "via", "overrides");
            else if (type == typeof(RoutePose)) Require("id", "position", "angleDeg");
            else if (type == typeof(EmitterData)) Require("id", "position", "direction", "color");
            else if (type == typeof(OpticData))
            {
                Require("id", "type", "interactive", "initialPos", "solutionPos", "initialAngleDeg", "solutionAngleDeg");
                if (node.Element("polygon")?.HasElements != true) Require("size");
                if ((string)node.Element("interactive") == "true") Require("constraints");
                if (string.Equals((string)node.Element("type"), "ColorFilter", StringComparison.OrdinalIgnoreCase)) Require("color");
            }
            else if (type == typeof(MovementData))
            {
                Require("moveMode", "canRotate");
                string mode = (string)node.Element("moveMode");
                if (string.Equals(mode, "Rail", StringComparison.OrdinalIgnoreCase)) Require("railStart", "railEnd");
                if (string.Equals(mode, "Area", StringComparison.OrdinalIgnoreCase)) Require("areaMin", "areaMax");
                if ((string)node.Element("useAngleLimit") == "true") Require("minAngleDeg", "maxAngleDeg");
            }
            else if (typeof(ObstacleData).IsAssignableFrom(type))
            {
                Require("id", "position", "size");
                if (type == typeof(GateData)) Require("logic", "switchIds", "openPosition");
                if (type == typeof(SwitchData)) Require("requiredColor", "mode");
                if (type == typeof(ReceiverData)) Require("requiredColor");
            }
        }

        private static void CheckGeometry(LevelData level)
        {
            if (level.routes != null)
                foreach (var route in level.routes)
                    foreach (var pose in route.overrides) InWorld(pose.position, $"{route.name} #{pose.id}.position");
            foreach (var emitter in level.emitters) InWorld(emitter.position, $"emitters #{emitter.id}.position");
            foreach (var optic in level.optics)
            {
                string path = $"optics #{optic.id}";
                InWorld(optic.initialPos, path + ".initialPos");
                InWorld(optic.solutionPos, path + ".solutionPos");
                if (optic.polygon != null && optic.polygon.Length != 0) CheckPolygon(optic.polygon, path + ".polygon");
                if (string.Equals(optic.type, "RefractiveBlock", StringComparison.OrdinalIgnoreCase))
                    Demand(optic.refractiveIndex > 0f, path + ".refractiveIndex", "折射率必须为正");
                if (optic.constraints == null) continue;
                var limits = optic.constraints.ToConstraints();
                if (limits.MoveMode == MoveConstraintMode.Rail)
                {
                    InWorld(limits.RailStart, path + ".railStart");
                    InWorld(limits.RailEnd, path + ".railEnd");
                }
                if (limits.MoveMode == MoveConstraintMode.Area)
                {
                    InWorld(limits.AreaMin, path + ".areaMin");
                    InWorld(limits.AreaMax, path + ".areaMax");
                    Demand(limits.AreaMin.x <= limits.AreaMax.x && limits.AreaMin.y <= limits.AreaMax.y,
                        path, "areaMin 超过 areaMax");
                }

                // 固定元件也可能带有限角配置；独立检查扇区，避免 CanRotate=false 掩盖非法开局角。
                limits.CanRotate = true;
                CheckPose(optic.initialPos, optic.initialAngleDeg, "initial");
                CheckPose(optic.solutionPos, optic.solutionAngleDeg, "solution");
                void CheckPose(Vector2 pos, float angle, string name)
                {
                    Demand(Vector2.Distance(limits.ClampPosition(pos, optic.initialPos), pos) <= .001f &&
                        Mathf.Abs(Mathf.DeltaAngle(angle, limits.ClampAngle(angle, angle))) <= .01f,
                        path + "." + name, $"位姿 {pos} / {angle}° 超出约束");
                }
            }
            foreach (var wall in level.obstacles) InWorld(wall.position, $"obstacles #{wall.id}.position");
            foreach (var sw in level.switches)
            {
                InWorld(sw.position, $"switches #{sw.id}.position");
                Demand(sw.releaseDelay >= 0, $"switches #{sw.id}.releaseDelay", "失光延迟不能为负");
            }
            foreach (var gate in level.gates)
            {
                InWorld(gate.position, $"gates #{gate.id}.position");
                InWorld(gate.openPosition, $"gates #{gate.id}.openPosition");
                Demand(gate.speed > 0, $"gates #{gate.id}.speed", "门速必须为正");
            }
            foreach (var hazard in level.hazards) InWorld(hazard.position, $"hazards #{hazard.id}.position");
            foreach (var target in level.receivers)
            {
                InWorld(target.position, $"receivers #{target.id}.position");
                Demand(target.chargeDuration > 0, $"receivers #{target.id}.chargeDuration", "充能时长必须为正");
            }
        }

        private static void InWorld(Vector2 pos, string path) =>
            Demand(Mathf.Abs(pos.x) <= 8f && Mathf.Abs(pos.y) <= 4.5f, path, $"世界坐标 {pos} 超出光学台");

        // 凸多边形的每条有向边应把所有点留在同一半平面；这也能识别绕序交叉的星形。
        private static void CheckPolygon(Vector2[] polygon, string path)
        {
            Demand(polygon.Length >= 3 && polygon.Distinct().Count() == polygon.Length, path, "至少需要三个互异顶点");
            int side = 0;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i], edge = polygon[(i + 1) % polygon.Length] - a;
                foreach (var vertex in polygon)
                {
                    Vector2 v = vertex - a;
                    double cross = (double)edge.x * v.y - (double)edge.y * v.x;
                    if (Math.Abs(cross) < 1e-10) continue;
                    int sign = Math.Sign(cross);
                    if (side == 0) side = sign;
                    Demand(sign == side, path, "轮廓非凸或顶点绕序交叉");
                }
            }
            Demand(side != 0, path, "多边形面积为零");
        }

        private static void Demand(bool valid, string path, string reason)
        {
            if (!valid) throw new InvalidDataException($"{path}：{reason}");
        }
    }
}
