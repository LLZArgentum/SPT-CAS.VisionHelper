using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "敌人/队友标记"页面的配置：CAS_Data/VisionHelper/setup/enemy.json
    ///
    /// 说明：
    ///   · 启用标记 / 遮挡剔除 / 精确标记等引擎项仍读写 BepInEx 配置；
    ///   · 本文件保存界面新增项：热键、刷新策略/周期/渐隐、阵营预设（显示 + 颜色）。
    /// </summary>
    internal sealed class EnemyPageConfig
    {
        private const string FileName = "enemy.json";

        public string EnemyHotkey { get; set; } = "None";

        public string RefreshMode { get; set; } = "始终";

        public string RefreshHotkey { get; set; } = "None";

        public float RefreshSeconds { get; set; } = 4f;

        public string Fade { get; set; } = "从不";

        /// <summary>标记外观："简单" = 倒三角；"标准" = 类型图标（人形 / 立方体）。</summary>
        public string MarkerStyle { get; set; } = "标准";

        /// <summary>右下角刷新状态 HUD 是否跟踪本页的刷新节拍。</summary>
        public bool TrackRefresh { get; set; } = true;

        /// <summary>"显示目标尸体"总开关：独立于启用敌人/队友标记的开关，控制是否标记被击杀目标的尸体。</summary>
        public bool ShowCorpses { get; set; } = true;

        /// <summary>预设结构版本：2 = 已修复白色占位。</summary>
        public int PresetVersion { get; set; }

        /// <summary>每个阵营的预设：是否显示 + 自定义颜色（6 位 RGB，空表示用默认色）。</summary>
        public Dictionary<string, FactionPreset> Factions { get; set; } =
            new Dictionary<string, FactionPreset>(StringComparer.Ordinal);

        internal sealed class FactionPreset
        {
            public bool Visible { get; set; } = true;

            public string Color { get; set; } = string.Empty;

            /// <summary>该阵营的尸体标记是否显示（I/O 开关）。</summary>
            public bool CorpseVisible { get; set; } = true;

            /// <summary>该阵营的尸体标记是否启用遮挡剔除（遮挡图标开关）。</summary>
            public bool CorpseOcclusion { get; set; } = true;
        }

        /// <summary>预设页里列出的阵营（键与 FactionKind 对应）。</summary>
        internal static readonly string[] PresetFactionKeys =
        {
            "Usec", "Bear", "Scav", "Raider", "BlackDiv", "Rogue", "Sniper", "Btr",
            "Civilian", "Boss", "Guard", "Cultist", "Infected", "Other"
        };

        internal static readonly string[] RefreshModes = { "始终", "周期", "从不" };
        internal static readonly string[] FadeOptions = { "从不", "短周期", "一半周期", "完整周期" };
        internal static readonly string[] MarkerStyles = { "简单", "标准" };

        /// <summary>只接受"简单"/"标准"，其他值一律回落到"标准"。</summary>
        internal static string NormalizeMarkerStyle(string value)
        {
            return string.Equals(value, "简单", StringComparison.Ordinal) ? "简单" : "标准";
        }

        /// <summary>最近一次绑定热键的时间，用于避免"设置即触发"。</summary>
        internal static float LastBindAt = -100f;

        private static EnemyPageConfig _current;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        internal static EnemyPageConfig Current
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

        private static EnemyPageConfig Load()
        {
            string path = CasPaths.SetupFile(FileName);

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    EnemyPageConfig parsed = JsonSerializer.Deserialize<EnemyPageConfig>(json, JsonOptions);
                    if (parsed != null)
                    {
                        parsed.RefreshSeconds = Mathf.Clamp(parsed.RefreshSeconds, 1f, 100f);
                        parsed.EnsureDefaults();
                        parsed.Save();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 enemy.json 失败，使用默认值：" + ex.Message);
            }

            var created = new EnemyPageConfig();
            created.EnsureDefaults();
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
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 enemy.json 失败：" + ex.Message);
            }
        }

        internal FactionPreset GetFaction(string key)
        {
            if (Factions == null)
            {
                Factions = new Dictionary<string, FactionPreset>(StringComparer.Ordinal);
            }

            FactionPreset preset;
            if (!Factions.TryGetValue(key, out preset) || preset == null)
            {
                preset = new FactionPreset
                {
                    Color = DefaultColorHex(key),
                    Visible = true
                };
                Factions[key] = preset;
            }

            return preset;
        }

        /// <summary>
        /// 补齐缺失的阵营条目 / 空颜色。
        /// PresetVersion &lt; 2 的文件（早期在配置绑定前写入过白色占位）会重刷默认颜色。
        /// </summary>
        internal void EnsureDefaults()
        {
            if (Factions == null)
            {
                Factions = new Dictionary<string, FactionPreset>(StringComparer.Ordinal);
            }

            bool migrate = PresetVersion < 2;

            for (int i = 0; i < PresetFactionKeys.Length; i++)
            {
                string key = PresetFactionKeys[i];
                FactionPreset preset = GetFaction(key);

                Color parsed;
                bool invalid = !TryParseHex(preset.Color, out parsed);
                bool placeholder = string.IsNullOrEmpty(preset.Color)
                                   || string.Equals(preset.Color, "FFFFFF", StringComparison.OrdinalIgnoreCase);

                if (invalid || (migrate && placeholder))
                {
                    preset.Color = DefaultColorHex(key);
                }
            }

            PresetVersion = 2;
            MarkerStyle = NormalizeMarkerStyle(MarkerStyle);
        }

        /// <summary>阵营默认色（硬编码，不依赖 Settings 是否已绑定）。</summary>
        internal static string DefaultColorHex(string key)
        {
            switch (key)
            {
                case "Usec":
                    return "4AA3FF";
                case "Bear":
                    return "FF5C5C";
                case "Scav":
                    return "D8C46A";
                case "Raider":
                    return "FF9430";
                case "BlackDiv":
                    return "FF2E63";
                case "Rogue":
                    return "30D5C8";
                case "Sniper":
                    return "FFE14A";
                case "Btr":
                    return "9AA7B4";
                case "Civilian":
                    return "E0E0E0";
                case "Boss":
                    return "FF3FD2";
                case "Guard":
                    return "FFB03F";
                case "Cultist":
                    return "B070FF";
                case "Infected":
                    return "7FBF5F";
                default:
                    return "FFFFFF";
            }
        }

        /// <summary>阵营键 → FactionKind（BlackDiv 共用 Raider 的判定结果，仅预设里单列）。</summary>
        internal static FactionKind KindOfKey(string key)
        {
            switch (key)
            {
                case "Usec":
                    return FactionKind.Usec;
                case "Bear":
                    return FactionKind.Bear;
                case "Scav":
                    return FactionKind.Scav;
                case "Raider":
                case "BlackDiv":
                    return FactionKind.Raider;
                case "Rogue":
                    return FactionKind.Rogue;
                case "Sniper":
                    return FactionKind.Sniper;
                case "Btr":
                    return FactionKind.Btr;
                case "Civilian":
                    return FactionKind.Civilian;
                case "Boss":
                    return FactionKind.Boss;
                case "Guard":
                    return FactionKind.Guard;
                case "Cultist":
                    return FactionKind.Cultist;
                case "Infected":
                    return FactionKind.Infected;
                default:
                    return FactionKind.Other;
            }
        }

        /// <summary>按"阵营 + 游戏内标签"决定预设键：BLACK DIV 单独一行。</summary>
        internal static string KeyFor(FactionKind kind, string label)
        {
            if (string.Equals(label, "BLACK DIV", StringComparison.OrdinalIgnoreCase))
            {
                return "BlackDiv";
            }

            return KeyOf(kind);
        }

        internal static string PresetFactionName(string key)
        {
            switch (key)
            {
                case "Usec":
                    return "PMC USEC";
                case "Bear":
                    return "PMC BEAR";
                case "Scav":
                    return "拾荒者（SCAV）";
                case "Raider":
                    return "掠夺者（RAIDER）";
                case "BlackDiv":
                    return "黑色军团（BLACK DIV）";
                case "Rogue":
                    return "叛变者（ROGUE）";
                case "Sniper":
                    return "狙击手（MARKSMAN）";
                case "Btr":
                    return "BTR";
                case "Civilian":
                    return "平民（CIVILIAN）";
                case "Boss":
                    return "首领（BOSS）";
                case "Guard":
                    return "守卫（GUARD）";
                case "Cultist":
                    return "邪教徒（CULTIST）";
                case "Infected":
                    return "感染者（INFECTED）";
                case "Other":
                    return "其他（OTHER）";
                default:
                    return key;
            }
        }

        private static string KeyOf(FactionKind kind)
        {
            switch (kind)
            {
                case FactionKind.Usec:
                    return "Usec";
                case FactionKind.Bear:
                    return "Bear";
                case FactionKind.Scav:
                    return "Scav";
                case FactionKind.Raider:
                    return "Raider";
                case FactionKind.Rogue:
                    return "Rogue";
                case FactionKind.Sniper:
                    return "Sniper";
                case FactionKind.Btr:
                    return "Btr";
                case FactionKind.Civilian:
                    return "Civilian";
                case FactionKind.Boss:
                    return "Boss";
                case FactionKind.Guard:
                    return "Guard";
                case FactionKind.Cultist:
                    return "Cultist";
                case FactionKind.Infected:
                    return "Infected";
                case FactionKind.Other:
                    return "Other";
                default:
                    return null;
            }
        }

        internal static bool IsKeyVisible(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return true;
            }

            FactionPreset preset = Current.GetFaction(key);
            return preset == null || preset.Visible;
        }

        internal static Color ColorForKey(string key, Color fallback)
        {
            if (string.IsNullOrEmpty(key))
            {
                return fallback;
            }

            FactionPreset preset = Current.GetFaction(key);
            Color parsed;
            if (preset != null && TryParseHex(preset.Color, out parsed))
            {
                return parsed;
            }

            return fallback;
        }

        internal static bool IsFactionVisible(FactionKind kind)
        {
            string key = KeyOf(kind);
            if (key == null)
            {
                return true;
            }

            return IsKeyVisible(key);
        }

        internal static Color FactionColor(FactionKind kind, Color fallback)
        {
            string key = KeyOf(kind);
            if (key == null)
            {
                return fallback;
            }

            return ColorForKey(key, fallback);
        }

        /// <summary>该阵营尸体标记的显示开关（I/O）。</summary>
        internal static bool IsCorpseVisible(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return true;
            }

            FactionPreset preset = Current.GetFaction(key);
            return preset == null || preset.CorpseVisible;
        }

        /// <summary>该阵营尸体标记是否启用遮挡剔除。</summary>
        internal static bool IsCorpseOcclusionEnabled(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return true;
            }

            FactionPreset preset = Current.GetFaction(key);
            return preset == null || preset.CorpseOcclusion;
        }

        internal static string NormalizeMode(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "始终";
            }

            foreach (string mode in RefreshModes)
            {
                if (string.Equals(value, mode, StringComparison.Ordinal))
                {
                    return mode;
                }
            }

            return "始终";
        }

        internal static string NormalizeFade(string value, float period)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "从不";
            }

            if (string.Equals(value, "短周期", StringComparison.Ordinal) && period <= 5f)
            {
                return "一半周期";
            }

            foreach (string option in FadeOptions)
            {
                if (string.Equals(value, option, StringComparison.Ordinal))
                {
                    return option;
                }
            }

            // 旧版本的"完整渐隐"映射为"完整周期"
            if (value.StartsWith("完整", StringComparison.Ordinal))
            {
                return "完整周期";
            }

            return "从不";
        }

        internal static float FadeSeconds(EnemyPageConfig config)
        {
            if (config == null)
            {
                return 0f;
            }

            return FadeSeconds(config.RefreshMode, config.Fade, config.RefreshSeconds);
        }

        internal static float FadeSeconds(string modeValue, string fadeValue, float seconds)
        {
            string mode = NormalizeMode(modeValue);
            if (mode == "始终")
            {
                return 0f;
            }

            float period = Mathf.Clamp(seconds, 1f, 100f);
            string fade = NormalizeFade(fadeValue, period);

            switch (fade)
            {
                case "短周期":
                    return 5f;
                case "一半周期":
                    return period * 0.5f;
                case "完整周期":
                    return period;
                default:
                    return 0f;
            }
        }

        internal static KeyCode ParseKey(string value)
        {
            if (string.IsNullOrEmpty(value) || string.Equals(value, "None", StringComparison.OrdinalIgnoreCase))
            {
                return KeyCode.None;
            }

            try
            {
                return (KeyCode)Enum.Parse(typeof(KeyCode), value, true);
            }
            catch
            {
                return KeyCode.None;
            }
        }

        internal static string KeyLabel(string value)
        {
            KeyCode key = ParseKey(value);
            return key == KeyCode.None ? "未定义" : key.ToString();
        }

        internal static bool TryParseHex(string text, out Color color)
        {
            color = Color.white;

            if (string.IsNullOrEmpty(text) || text.Length != 6)
            {
                return false;
            }

            for (int i = 0; i < 6; i++)
            {
                char c = text[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok)
                {
                    return false;
                }
            }

            int r = Convert.ToInt32(text.Substring(0, 2), 16);
            int g = Convert.ToInt32(text.Substring(2, 2), 16);
            int b = Convert.ToInt32(text.Substring(4, 2), 16);
            color = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return true;
        }

        internal static string ToHex(Color color)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255);
            return r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
        }
    }
}
