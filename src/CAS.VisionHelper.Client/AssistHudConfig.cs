using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "辅助HUD → 健康状态显示"页面的配置：CAS_Data/VisionHelper/setup/assist.json
    ///
    /// 说明：
    ///   · 总开关（启用健康状态显示）仍读写 BepInEx 配置（Settings.HealthStatusHudEnabled）；
    ///   · 本文件保存页内条目：止疼药生效中开关、显示样式（文字/图标）、HUD 归一化屏幕位置。
    /// </summary>
    internal sealed class AssistHudConfig
    {
        private const string FileName = "assist.json";

        internal const string StyleText = "文字";
        internal const string StyleIcon = "图标";

        internal static readonly string[] Styles = { StyleText, StyleIcon };

        /// <summary>健康状态预设 · 止疼药生效中（镇静）是否显示。</summary>
        public bool PainkillerEnabled { get; set; } = true;

        /// <summary>HUD 显示样式：文字 / 图标（默认文字）。</summary>
        public string DisplayStyle { get; set; } = StyleText;

        /// <summary>HUD 左上角位置（相对屏幕的归一化坐标 0~1，默认对应 1920×1080 下的 (76, 22)）。</summary>
        public float PositionX { get; set; } = 76f / 1920f;

        public float PositionY { get; set; } = 22f / 1080f;

        private static AssistHudConfig _current;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        internal static AssistHudConfig Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Load();
                }

                return _current;
            }
        }

        internal static string NormalizeStyle(string style)
        {
            return string.Equals(style, StyleIcon, StringComparison.Ordinal) ? StyleIcon : StyleText;
        }

        internal string EffectiveStyle
        {
            get { return NormalizeStyle(DisplayStyle); }
        }

        internal bool IsIconStyle
        {
            get { return EffectiveStyle == StyleIcon; }
        }

        internal Vector2 NormalizedPosition
        {
            get { return new Vector2(Mathf.Clamp01(PositionX), Mathf.Clamp01(PositionY)); }
        }

        /// <summary>按当前屏幕尺寸把归一化坐标换算为像素位置（左上角），并保证不出屏。</summary>
        internal Vector2 ScreenPosition(float width, float height)
        {
            Vector2 normalized = NormalizedPosition;
            return new Vector2(normalized.x * width, normalized.y * height);
        }

        internal static Vector2 ClampPosition(Vector2 position, Vector2 size)
        {
            return new Vector2(
                Mathf.Clamp(position.x, 0f, Mathf.Max(0f, Screen.width - size.x)),
                Mathf.Clamp(position.y, 0f, Mathf.Max(0f, Screen.height - size.y)));
        }

        private static AssistHudConfig Load()
        {
            string path = CasPaths.SetupFile(FileName);

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    AssistHudConfig parsed = JsonSerializer.Deserialize<AssistHudConfig>(json, JsonOptions);
                    if (parsed != null)
                    {
                        parsed.DisplayStyle = NormalizeStyle(parsed.DisplayStyle);
                        parsed.PositionX = Mathf.Clamp01(parsed.PositionX);
                        parsed.PositionY = Mathf.Clamp01(parsed.PositionY);
                        parsed.Save();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 assist.json 失败，使用默认值：" + ex.Message);
            }

            var created = new AssistHudConfig();
            created.Save();
            return created;
        }

        internal void Save()
        {
            try
            {
                File.WriteAllText(CasPaths.SetupFile(FileName), JsonSerializer.Serialize(this, JsonOptions));
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 assist.json 失败：" + ex.Message);
            }
        }
    }
}
