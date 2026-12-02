// Module 1: 激光路径计算与反射算法 (陈嘉一)
using System;
using UnityEngine;

namespace Lumina.OpticsCore
{
    /// <summary>用三个独立位表示光束携带的 RGB 分量。</summary>
    [Flags]
    public enum LaserColor
    {
        None = 0, Red = 1, Green = 2, Blue = 4,
        Yellow = Red | Green, Cyan = Green | Blue, Magenta = Red | Blue, White = Red | Green | Blue
    }

    /// <summary>光谱筛选、叠加与界面显示共用的颜色运算。</summary>
    public static class LaserColorExtensions
    {
        public static Color ToUnityColor(this LaserColor color) => new Color(
            (color & LaserColor.Red) != 0 ? 1f : 0f,
            (color & LaserColor.Green) != 0 ? 1f : 0f,
            (color & LaserColor.Blue) != 0 ? 1f : 0f);

        public static LaserColor Filter(this LaserColor incoming, LaserColor filter) => incoming & filter;
        public static LaserColor Combine(this LaserColor a, LaserColor b) => a | b;

        /// <summary>要求 None 表示任意有光输入；复合色要求其全部分量均已到达。</summary>
        public static bool MatchesRequirement(this LaserColor hitColor, LaserColor requiredColor) =>
            MatchesRequirement(hitColor, requiredColor, false);

        /// <summary>exact 为 true 时要求精确纯色匹配（禁止白光或杂色分量混入）。</summary>
        public static bool MatchesRequirement(this LaserColor hitColor, LaserColor requiredColor, bool exact)
        {
            if (hitColor == LaserColor.None) return false;
            if (requiredColor == LaserColor.None) return true;
            return exact ? hitColor == requiredColor : (hitColor & requiredColor) == requiredColor;
        }

        public static string ToChineseName(this LaserColor color)
        {
            switch (color)
            {
                case LaserColor.None: return "无色";
                case LaserColor.Red: return "红色";
                case LaserColor.Green: return "绿色";
                case LaserColor.Blue: return "蓝色";
                case LaserColor.Yellow: return "黄色";
                case LaserColor.Cyan: return "青色";
                case LaserColor.Magenta: return "品红色";
                case LaserColor.White: return "白色";
                default: return "未知";
            }
        }
    }
}
