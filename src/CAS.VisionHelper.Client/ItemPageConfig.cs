using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "物品标记"页面的配置：CAS_Data/VisionHelper/setup/item.json
    ///
    /// 说明：
    ///   · 启用 / 遮挡剔除 / 精确标记 读写 BepInEx 里已有的项目；
    ///   · 热键与刷新配置先落盘保存，引擎暂未按物品单独生效（后续补）。
    /// </summary>
    internal sealed class ItemPageConfig
    {
        private const string FileName = "item.json";

        public string ItemHotkey { get; set; } = "None";

        public string RefreshMode { get; set; } = "始终";

        public string RefreshHotkey { get; set; } = "None";

        public float RefreshSeconds { get; set; } = 4f;

        public string Fade { get; set; } = "从不";

        /// <summary>标记外观："简单" = 倒三角；"标准" = 类型图标（立方体）。</summary>
        public string MarkerStyle { get; set; } = "标准";

        /// <summary>右下角刷新状态 HUD 是否跟踪本页的刷新节拍。</summary>
        public bool TrackRefresh { get; set; } = true;

        public string SortMode { get; set; } = "名称（A-Z）";

        /// <summary>物品类别预设（是否显示 + 自定义颜色）。</summary>
        public Dictionary<string, CategoryPreset> Categories { get; set; } =
            new Dictionary<string, CategoryPreset>(StringComparer.Ordinal);

        public int ItemPresetVersion { get; set; }



        internal sealed class CategoryPreset
        {
            public bool Visible { get; set; } = true;

            public string Color { get; set; } = string.Empty;
        }

        /// <summary>页面展示顺序（与草图一致）。</summary>
        internal static readonly string[] CategoryKeys =
        {
            "StoryQuestItem", "SideQuestItem", "StoryRequiredItem", "SideRequiredItem", "Wishlist", "Kappa"
        };

        /// <summary>重复归属时的优先级：前者覆盖后者。</summary>
        internal static readonly string[] CategoryPriority =
        {
            "Kappa", "StoryRequiredItem", "SideRequiredItem", "Wishlist", "StoryQuestItem", "SideQuestItem"
        };

        /// <summary>主线 / 支线任务物品与主线剧情 / 任务需求物品可用，其余类别暂时关闭（界面置灰）。</summary>
        internal static bool IsCategoryAvailable(string key)
        {
            return key == "StoryQuestItem" || key == "SideQuestItem"
                || key == "StoryRequiredItem" || key == "SideRequiredItem";
        }

        internal static readonly string[] SortModes =
        {
            "名称（A-Z）", "名称（Z-A）", "ID（A-Z）", "ID（Z-A）"
        };

        internal static string CategoryName(string key)
        {
            switch (key)
            {
                case "StoryQuestItem":
                    return "主线剧情任务物品";
                case "SideQuestItem":
                    return "支线任务物品";
                case "StoryRequiredItem":
                    return "主线剧情需求物品";
                case "SideRequiredItem":
                    return "任务需求物品";
                case "Wishlist":
                    return "愿望单物品";
                case "Kappa":
                    return "3x4安全箱任务要求物品";
                default:
                    return key;
            }
        }

        internal static string DefaultCategoryColor(string key)
        {
            switch (key)
            {
                case "StoryQuestItem":
                    return "FFB347";
                case "SideQuestItem":
                    return "66E0FF";
                case "StoryRequiredItem":
                    return "FFC46B";
                case "SideRequiredItem":
                    return "7FE08A";
                case "Wishlist":
                    return "C08CFF";
                case "Kappa":
                    return "FFD24D";
                default:
                    return "66E0FF";
            }
        }

        internal static Color DefaultCategoryColorValue(string key)
        {
            Color parsed;
            return EnemyPageConfig.TryParseHex(DefaultCategoryColor(key), out parsed)
                ? parsed
                : new Color(0.40f, 0.88f, 1f);
        }

        internal CategoryPreset GetCategory(string key)
        {
            if (Categories == null)
            {
                Categories = new Dictionary<string, CategoryPreset>(StringComparer.Ordinal);
            }

            CategoryPreset preset;
            if (!Categories.TryGetValue(key, out preset) || preset == null)
            {
                preset = new CategoryPreset
                {
                    Visible = IsCategoryAvailable(key),
                    Color = DefaultCategoryColor(key)
                };
                Categories[key] = preset;
            }

            return preset;
        }

        internal static bool CategoryVisible(string key)
        {
            if (!IsCategoryAvailable(key))
            {
                return false;
            }

            CategoryPreset preset = Current.GetCategory(key);
            return preset == null || preset.Visible;
        }

        internal static Color CategoryColor(string key, Color fallback)
        {
            CategoryPreset preset = Current.GetCategory(key);
            Color parsed;
            if (preset != null && EnemyPageConfig.TryParseHex(preset.Color, out parsed))
            {
                return parsed;
            }

            return fallback;
        }

        internal void EnsureCategoryDefaults()
        {
            // v2 → v3：旧的"局内任务道具"拆分为"主线剧情任务物品"与"支线任务物品"，
            // 旧配置沿用为支线任务物品，主线默认开启并使用默认色。
            if (ItemPresetVersion < 3 && Categories != null)
            {
                CategoryPreset legacy;
                if (Categories.TryGetValue("RaidQuestItem", out legacy) && legacy != null)
                {
                    CategoryPreset side = GetCategory("SideQuestItem");
                    side.Visible = legacy.Visible;

                    Color parsedLegacy;
                    if (EnemyPageConfig.TryParseHex(legacy.Color, out parsedLegacy))
                    {
                        side.Color = legacy.Color;
                    }

                    Categories.Remove("RaidQuestItem");
                }
            }

            // v3 → v4：开放"任务需求物品"（普通战利品，但被进行中任务要求上交 / 寻找），默认开启
            if (ItemPresetVersion < 4)
            {
                CategoryPreset required = GetCategory("SideRequiredItem");
                required.Visible = true;
            }

            // v4 → v5：旧的"任务需求物品"拆分为"主线剧情需求物品"与"任务需求物品"，
            // 旧配置（FindInRaid）沿用为任务需求物品，主线剧情需求默认开启并使用默认色。
            if (ItemPresetVersion < 5 && Categories != null)
            {
                CategoryPreset legacy;
                if (Categories.TryGetValue("FindInRaid", out legacy) && legacy != null)
                {
                    CategoryPreset sideRequired = GetCategory("SideRequiredItem");
                    sideRequired.Visible = legacy.Visible;

                    Color parsedLegacy;
                    if (EnemyPageConfig.TryParseHex(legacy.Color, out parsedLegacy))
                    {
                        sideRequired.Color = legacy.Color;
                    }
                }
            }

            if (Categories != null)
            {
                Categories.Remove("RaidQuestItem");
                Categories.Remove("FindInRaid");
            }

            for (int i = 0; i < CategoryKeys.Length; i++)
            {
                string key = CategoryKeys[i];
                CategoryPreset preset = GetCategory(key);

                Color parsed;
                if (!EnemyPageConfig.TryParseHex(preset.Color, out parsed))
                {
                    preset.Color = DefaultCategoryColor(key);
                }

                // 未开放的类别强制关闭（老配置也一并修正）
                if (!IsCategoryAvailable(key))
                {
                    preset.Visible = false;
                }
            }

            ItemPresetVersion = 5;
            MarkerStyle = EnemyPageConfig.NormalizeMarkerStyle(MarkerStyle);
        }

        private static ItemPageConfig _current;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        internal static ItemPageConfig Current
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

        private static ItemPageConfig Load()
        {
            string path = CasPaths.SetupFile(FileName);

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    ItemPageConfig parsed = JsonSerializer.Deserialize<ItemPageConfig>(json, JsonOptions);
                    if (parsed != null)
                    {
                        parsed.RefreshSeconds = Mathf.Clamp(parsed.RefreshSeconds, 1f, 100f);
                        parsed.RefreshMode = EnemyPageConfig.NormalizeMode(parsed.RefreshMode);
                        parsed.Fade = EnemyPageConfig.NormalizeFade(parsed.Fade, parsed.RefreshSeconds);
                        parsed.EnsureCategoryDefaults();
                        parsed.Save();
                        return parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[配置] 读取 item.json 失败，使用默认值：" + ex.Message);
            }

            var created = new ItemPageConfig();
            created.EnsureCategoryDefaults();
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
                VisionHelperPlugin.Logger?.LogWarning("[配置] 写入 item.json 失败：" + ex.Message);
            }
        }
    }
}
