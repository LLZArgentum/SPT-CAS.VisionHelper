using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 界面字体：优先 HarmonyOS Sans TC（随插件分发在 fonts/ 目录）。
    ///
    /// Unity 没有"从字节流创建动态字体"的公开接口，所以做法是：
    ///   1. 用 GDI 的 AddFontResourceEx(FR_PRIVATE) 把 TTF 注册到**当前进程**，不污染系统字体；
    ///   2. 再用 Font.CreateDynamicFontFromOSFont 按家族名取字体。
    /// 取不到时按顺序回退到系统字体（微软雅黑），保证界面可读。
    /// </summary>
    internal static class UiFonts
    {
        // 注：HarmonyOS Sans **TC 是繁体字库**，u7b80/u4f53字形（视/觉/组/开/启…）会缺字，
        // 所以界面正文用 SC（简体）字体，TC 作为回退保留。
        internal const string FamilyName = "HarmonyOS Sans SC";
        private const string FontFile = "HarmonyOS_Sans_SC_Regular.ttf";
        private const string FallbackFile = "HarmonyOS_Sans_TC_Regular.ttf";
        private const uint FR_PRIVATE = 0x10;

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int AddFontResourceEx(string fileName, uint flags, IntPtr reserved);

        private static bool _registered;
        private static bool _registerTried;
        private static bool _loggedFallback;
        private static readonly Dictionary<int, Font> Fonts = new Dictionary<int, Font>(24);
        private static readonly Dictionary<int, Font> MonoFonts = new Dictionary<int, Font>(16);

        internal static Font Get(int size)
        {
            size = Mathf.Clamp(size, 8, 64);

            Font cached;
            if (Fonts.TryGetValue(size, out cached) && cached != null)
            {
                return cached;
            }

            EnsureRegistered();

            Font font = null;

            try
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", FamilyName, "HarmonyOS Sans TC", "Segoe UI" },
                    size);
            }
            catch
            {
                font = null;
            }

            if (font == null)
            {
                try
                {
                    font = GUI.skin != null ? GUI.skin.font : null;
                }
                catch
                {
                    font = null;
                }

                if (!_loggedFallback)
                {
                    _loggedFallback = true;
                    VisionHelperPlugin.Logger?.LogWarning("[界面] 无法加载 HarmonyOS Sans TC，已回退到系统字体。");
                }
            }

            Fonts[size] = font;
            return font;
        }

        /// <summary>等宽字体（物品 ID / 键帽等）：优先 Consolas / Cascadia Code。</summary>
        internal static Font GetMono(int size)
        {
            size = Mathf.Clamp(size, 8, 48);

            Font cached;
            if (MonoFonts.TryGetValue(size, out cached) && cached != null)
            {
                return cached;
            }

            Font font = null;
            try
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Cascadia Code", "Consolas", "Courier New", "Microsoft YaHei UI" }, size);
            }
            catch
            {
                font = null;
            }

            if (font == null)
            {
                font = Get(size);
            }

            MonoFonts[size] = font;
            return font;
        }

        private static void EnsureRegistered()
        {
            if (_registered || _registerTried)
            {
                return;
            }

            _registerTried = true;

            try
            {
                string path = FindFontFile();
                if (path == null)
                {
                    VisionHelperPlugin.Logger?.LogWarning(
                        "[界面] 未找到 fonts/" + FontFile + "，将使用系统字体。");
                    return;
                }

                int added = AddFontResourceEx(path, FR_PRIVATE, IntPtr.Zero);

                // 同时注册 TC 作为回退（存在才注册）
                string fallback = Path.Combine(Path.GetDirectoryName(path) ?? ".", FallbackFile);
                if (File.Exists(fallback))
                {
                    AddFontResourceEx(fallback, FR_PRIVATE, IntPtr.Zero);
                }

                _registered = added > 0;

                if (_registered)
                {
                    VisionHelperPlugin.Logger?.LogInfo($"[界面] 已加载字体：{FamilyName}（{path}）");
                }
                else
                {
                    VisionHelperPlugin.Logger?.LogWarning("[界面] AddFontResourceEx 失败，将使用系统字体。");
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[界面] 注册字体失败：" + ex.Message);
            }
        }

        private static string FindFontFile()
        {
            string[] candidates =
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "plugins", "CAS.VisionHelper", "fonts", FontFile),
                Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".", "fonts", FontFile),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "plugins", "CAS.VisionHelper", FontFile)
            };

            foreach (string candidate in candidates)
            {
                try
                {
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                    // 忽略
                }
            }

            return null;
        }
    }
}
