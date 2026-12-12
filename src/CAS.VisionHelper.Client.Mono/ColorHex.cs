using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "#RRGGBB" / "#AARRGGBB" 的解析与规范化。
    ///
    /// 单独抽出来是因为它同时被三处使用：
    ///   · 配置读取（Settings.ParseHex）—— 启动/运行时把字符串转成 Color；
    ///   · 配置面板的取色输入框（ColorDrawer）—— 校验与重置；
    ///   · 富文本颜色标签（Textures.ToHex）—— 把 Color 写回 #RRGGBB。
    /// 三处必须用同一套规则，否则"预览里是蓝的、标记却是红的"这类问题会很难查。
    /// </summary>
    internal static class ColorHex
    {
        /// <summary>解析颜色代码。接受 #RRGGBB、RRGGBB、#AARRGGBB（忽略前两位 alpha）。</summary>
        internal static bool TryParse(string text, out Color color)
        {
            color = Color.white;

            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string s = text.Trim();
            if (s.Length > 0 && s[0] == '#')
            {
                s = s.Substring(1);
            }

            if (s.Length == 8)
            {
                // #AARRGGBB：标记颜色不使用 alpha，取后六位
                s = s.Substring(2);
            }

            if (s.Length != 6)
            {
                return false;
            }

            int r;
            int g;
            int b;

            if (!TryByte(s, 0, out r) || !TryByte(s, 2, out g) || !TryByte(s, 4, out b))
            {
                return false;
            }

            color = new Color(r / 255f, g / 255f, b / 255f);
            return true;
        }

        /// <summary>解析并规范化成 "#RRGGBB"（大写）。</summary>
        internal static bool TryNormalize(string text, out string normalized)
        {
            normalized = null;

            Color color;
            if (!TryParse(text, out color))
            {
                return false;
            }

            normalized = Format(color);
            return true;
        }

        /// <summary>把 Color 写成 "#RRGGBB"。</summary>
        internal static string Format(Color color)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255);
            return string.Format("#{0:X2}{1:X2}{2:X2}", r, g, b);
        }

        private static bool TryByte(string s, int index, out int value)
        {
            value = 0;

            int hi = HexValue(s[index]);
            int lo = HexValue(s[index + 1]);

            if (hi < 0 || lo < 0)
            {
                return false;
            }

            value = hi * 16 + lo;
            return true;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9')
            {
                return c - '0';
            }

            if (c >= 'a' && c <= 'f')
            {
                return c - 'a' + 10;
            }

            if (c >= 'A' && c <= 'F')
            {
                return c - 'A' + 10;
            }

            return -1;
        }
    }
}
