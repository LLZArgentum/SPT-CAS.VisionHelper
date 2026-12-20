using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "地点标记"页面的配置：CAS_Data/VisionHelper/setup/place.json
    ///
    /// 说明：
    ///   · 总开关（应用地点标记）仍读写 BepInEx 配置（Settings.LocationMarkersEnabled）；
    ///   · 本文件保存界面新增项：热键、四类地点的开关与配色、本页的距离上限。
    ///   · 颜色统一用 "#RRGGBB" 字符串存（BepInEx / JSON 都不接受 Color）。
    /// </summary>
    internal sealed class PlacePageConfig
    {
        private const string FileName = "place.json";

        /// <summary>应用地点标记的开关热键（战局内按下 = 打开/关闭地点标记）。</summary>
        public string Hotkey { get; set; } = "None";

        /// <summary>标记刷新策略：始终 / 周期 / 从不（与敌人、物品页同一套语义）。</summary>
        public string RefreshMode { get; set; } = "始终";

        /// <summary>强制刷新热键（周期 / 从不 模式下按一次刷新一轮）。</summary>
        public string RefreshHotkey { get; set; } = "None";

        public float RefreshSeconds { get; set; } = 4f;

        public string Fade { get; set; } = "从不";

        /// <summary>右下角刷新状态 HUD 是否跟踪本页的刷新节拍。</summary>
        public bool TrackRefresh { get; set; } = true;

        /// <summary>临时路径点热键：按一次记录/更新到脚下（只保留最新一个）。</summary>
        public string TempWaypointHotkey { get; set; } = "None";

        /// <summary>主线剧情任务地点：标记主线剧情要求到达 / 行动的指定地点。</summary>
        public bool StoryQuestEnabled { get; set; } = true;

        /// <summary>支线任务地点：标记支线任务要求到达 / 行动的指定地点。</summary>
        public bool QuestEnabled { get; set; } = true;

        /// <summary>撤离点：可用状态（RegularMode / Countdown）的显示开关。</summary>
        public bool ExtractEnabled { get; set; } = true;

        /// <summary>撤离点：不可用状态的显示开关。</summary>
        public bool ExtractUnavailableEnabled { get; set; } = true;

        /// <summary>转移点：可用状态的显示开关。</summary>
        public bool TransitEnabled { get; set; } = true;

        /// <summary>转移点：不可用状态的显示开关。</summary>
        public bool TransitUnavailableEnabled { get; set; } = true;

        /// <summary>路径点：功能暂未开放，固定关闭。</summary>
        public bool WaypointEnabled { get; set; } = false;

        /// <summary>临时路径点开关与颜色（只保留最新一个）。</summary>
        public bool TempWaypointEnabled { get; set; } = true;

        public string TempWaypointColor { get; set; } = "#FFD24C";

        /// <summary>主线剧情任务地点颜色。</summary>
        public string StoryQuestColor { get; set; } = "#FFB347";

        /// <summary>支线任务地点颜色。</summary>
        public string QuestColor { get; set; } = "#B070FF";

        /// <summary>撤离点可用（RegularMode / Countdown）时的颜色。</summary>
        public string ExtractAvailableColor { get; set; } = "#4CD964";

        /// <summary>撤离点不可用（缺少条件 / 未开放）时的颜色。</summary>
        public string ExtractUnavailableColor { get; set; } = "#FF6B6B";

        public string TransitAvailableColor { get; set; } = "#FF9F43";

        public string TransitUnavailableColor { get; set; } = "#8A8F98";

        public string WaypointColor { get; set; } = "#FFD24C";

        /// <summary>本页的距离上限（米）：超过该距离的地点不显示。</summary>
        public float MaxDistance { get; set; } = 400f;

        private static PlacePageConfig _current;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        internal static PlacePageConfig Current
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

        /// <summary>距离上限，限制在 20~2000 米，避免手改配置写出离谱值。</summary>
        internal float EffectiveDistance
        {
            get { return Mathf.Clamp(MaxDistance, 20f, 2000f); }
        }

        internal Color StoryQuestColorValue
        {
            get { return ParseColor(StoryQuestColor, new Color(1f, 0.70f, 0.28f)); }
        }

        internal Color QuestColorValue
        {
            get { return ParseColor(QuestColor, new Color(0.69f, 0.44f, 1f)); }
        }

        internal Color ExtractAvailableColorValue
        {
            get { return ParseColor(ExtractAvailableColor, new Color(0.30f, 0.85f, 0.39f)); }
        }

        internal Color ExtractUnavailableColorValue
        {
            get { return ParseColor(ExtractUnavailableColor, new Color(1f, 0.42f, 0.42f)); }
        }

        internal Color TransitAvailableColorValue
        {
            get { return ParseColor(TransitAvailableColor, new Color(1f, 0.624f, 0.263f)); }
        }

        internal Color TransitUnavailableColorValue
        {
            get { return ParseColor(TransitUnavailableColor, new Color(0.54f, 0.56f, 0.60f)); }
        }

        internal Color WaypointColorValue
        {
            get { return ParseColor(WaypointColor, new Color(1f, 0.82f, 0.30f)); }
        }

        internal Color TempWaypointColorValue
        {
            get { return ParseColor(TempWaypointColor, new Color(1f, 0.82f, 0.30f)); }
        }

        /// <summary>刷新周期（秒），限制在 1~100。</summary>
        internal float EffectivePeriod
        {
            get { return Mathf.Clamp(RefreshSeconds, 1f, 100f); }
        }

        internal static Color ParseColor(string hex, Color fallback)
        {
            Color color;
            return ColorHex.TryParse(hex, out color) ? color : fallback;
        }

        private static PlacePageConfig Load()
        {
            string path = CasPaths.SetupFile(FileName);

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    bool hasExtractUnavailable = json.IndexOf("\"ExtractUnavailableEnabled\"", StringComparison.Ordinal) >= 0;
                    bool hasTransitUnavailable = json.IndexOf("\"TransitUnavailableEnabled\"", StringComparison.Ordinal) >= 0;
                    PlacePageConfig parsed = JsonSerializer.Deserialize<PlacePageConfig>(json, JsonOptions);
                    if (parsed != null)
                    {
                        // 旧配置迁移：原来一个开关同时控制可用/不可用；拆分后让新开关先跟随旧开关，保持原显示效果
                        if (!hasExtractUnavailable)
                        {
                            parsed.ExtractUnavailableEnabled = parsed.ExtractEnabled;
                        }

                        if (!hasTransitUnavailable)
                        {
                            parsed.TransitUnavailableEnabled = parsed.TransitEnabled;
                        }

                        // 路径点功能暂未开放：强制关闭，避免旧配置或手改文件重新点亮
                        parsed.WaypointEnabled = false;

                        parsed.MaxDistance = Mathf.Clamp(parsed.MaxDistance, 20f, 2000f);
                        parsed.Save();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 place.json 失败，使用默认值：" + ex.Message);
            }

            var created = new PlacePageConfig();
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
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 place.json 失败：" + ex.Message);
            }
        }
    }
}
