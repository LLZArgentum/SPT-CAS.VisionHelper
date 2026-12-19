using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>敌人阵营分类（决定标签文字与默认配色）。</summary>
    internal enum FactionKind
    {
        Usec = 0,
        Bear = 1,
        Scav = 2,
        Raider = 3,
        Rogue = 4,
        Boss = 5,
        Guard = 6,
        Cultist = 7,
        Sniper = 8,
        Btr = 9,
        Infected = 10,
        Civilian = 11,
        Other = 12
    }

    /// <summary>
    /// 客户端配置（BepInEx 配置面板 / cfg 文件）。
    ///
    /// ⚠ BepInEx 6 的配置系统只接受 String / Boolean / 整数 / 浮点 / Decimal / Enum，
    ///   **不接受 UnityEngine.Color**，所以配色统一用 "#RRGGBB" 字符串存。
    ///
    /// 0.1.8 起配置做了收敛：只保留真正会用到的项，去掉场景标记 / 相机 / 多余调试开关。
    /// </summary>
    internal static class Settings
    {
        internal const string SecGeneral = "1. 通用 / General";
        internal const string SecEnemy = "2. 敌人标记 / Enemies";
        internal const string SecQuest = "3. 任务物品 / Quest Items";
        internal const string SecColor = "4. 阵营配色 / Colors";
        internal const string SecAdvanced = "5. 高级 / Advanced";
        internal const string SecQuestLocation = "6. 任务地点 / Quest Locations";
        internal const string SecAssist = "7. 辅助HUD / Assist HUD";

        internal static bool Bound;

        // ---------------- 1. 通用 ----------------

        /// <summary>总开关。</summary>
        internal static ConfigEntry<bool> Enabled;

        /// <summary>游戏内开关热键。</summary>
        /// <summary>整个模组的开关热键（新配置页"开启模组"左侧按钮，默认未定义）。</summary>
        internal static ConfigEntry<KeyCode> MasterHotkey;

        internal static ConfigEntry<KeyCode> ToggleKey;

        /// <summary>打开/关闭新配置界面的热键。</summary>
        internal static ConfigEntry<KeyCode> UiHotkey;

        /// <summary>启用测试 / 未完成功能。</summary>
        internal static ConfigEntry<bool> EnableExperimental;

        // ---------------- 2. 敌人标记 ----------------

        internal static ConfigEntry<bool> ShowFaction;
        internal static ConfigEntry<bool> ShowName;
        internal static ConfigEntry<bool> ShowDistance;

        /// <summary>在敌人头部画一个小圆点（与三角共用遮挡判定）。</summary>
        internal static ConfigEntry<bool> ShowMarkerPoint;

        /// <summary>标记点直径（像素）。</summary>
        internal static ConfigEntry<float> MarkerPointSize;

        /// <summary>无条件显示：跳过遮挡判定（纯透视）。</summary>
        internal static ConfigEntry<bool> IgnoreOcclusion;

        /// <summary>启用敌人/队友标记（只影响敌人与队友）。</summary>
        internal static ConfigEntry<bool> EnemyMarkersEnabled;

        internal static ConfigEntry<bool> ShowTeammates;
        internal static ConfigEntry<float> MaxDistance;
        internal static ConfigEntry<bool> ShowBackdrop;

        /// <summary>三角绘制方式：Triangle（贴图三角）/ Glyph（"▼" 字形）。</summary>
        internal static ConfigEntry<string> MarkerStyle;

        internal static ConfigEntry<float> MarkerSize;
        internal static ConfigEntry<int> FontSize;
        internal static ConfigEntry<float> Opacity;

        // ---------------- 3. 任务物品 ----------------

        /// <summary>标记地图上的任务物品。</summary>
        internal static ConfigEntry<bool> QuestItemMarkers;

        /// <summary>任务物品的无条件显示（独立于敌人的遮挡开关）。</summary>
        internal static ConfigEntry<bool> QuestIgnoreOcclusion;

        // ---------------- 6. 地点标记 ----------------

        /// <summary>地点标记总开关：任务地点 / 撤离点 / 转移点 / 路径点。</summary>
        internal static ConfigEntry<bool> LocationMarkersEnabled;

        /// <summary>[旧] 仅任务地点的开关；0.4.0 起由 LocationMarkersEnabled + place.json 接管。</summary>
        internal static ConfigEntry<bool> QuestLocationMarkers;

        /// <summary>地点标记的无条件显示（独立开关）。</summary>
        internal static ConfigEntry<bool> QuestLocationIgnoreOcclusion;

        // ---------------- 7. 辅助 HUD ----------------

        /// <summary>辅助 HUD：健康状态显示（止疼药生效中倒计时）。</summary>
        internal static ConfigEntry<bool> HealthStatusHudEnabled;

        // ---------------- 4. 配色 ----------------

        internal static ConfigEntry<string> ColorUsec;
        internal static ConfigEntry<string> ColorBear;
        internal static ConfigEntry<string> ColorScav;
        internal static ConfigEntry<string> ColorRaider;
        internal static ConfigEntry<string> ColorRogue;
        internal static ConfigEntry<string> ColorBoss;
        internal static ConfigEntry<string> ColorGuard;
        internal static ConfigEntry<string> ColorCultist;
        internal static ConfigEntry<string> ColorSniper;
        internal static ConfigEntry<string> ColorBtr;
        internal static ConfigEntry<string> ColorInfected;
        internal static ConfigEntry<string> ColorCivilian;
        internal static ConfigEntry<string> ColorOther;
        internal static ConfigEntry<string> ColorQuestItem;
        internal static ConfigEntry<string> ColorQuestLocation;
        internal static ConfigEntry<string> ColorName;
        internal static ConfigEntry<string> ColorDistance;
        internal static ConfigEntry<string> ColorTeammate;

        // ---------------- 5. 高级 ----------------

        /// <summary>忽略的 bot 角色名，逗号分隔（小写）。</summary>
        internal static ConfigEntry<string> IgnoreRoles;

        /// <summary>遮挡测试使用的物理层，逗号分隔。</summary>
        internal static ConfigEntry<string> OccluderLayers;

        /// <summary>薄片判定阈值（米）：沿射线方向的包围盒厚度小于该值视为"无厚度"。</summary>
        internal static ConfigEntry<float> ThinThreshold;

        /// <summary>视线刷新频率（Hz）。绘制本身每帧进行，此值只影响遮挡判定频率。</summary>
        internal static ConfigEntry<float> RefreshHz;

        /// <summary>视线状态翻转需要的连续确认次数（抗抖动）。1 = 立即生效。</summary>
        internal static ConfigEntry<int> ConfirmReads;

        /// <summary>左上角调试 HUD。</summary>
        internal static ConfigEntry<bool> DebugHud;

        /// <summary>每 10 秒输出模组自身耗时统计（排查掉帧用）。</summary>
        internal static ConfigEntry<bool> PerfLog;

        // ---------------- 解析后的值 ----------------

        internal static readonly Dictionary<FactionKind, Color> Colors = new Dictionary<FactionKind, Color>();
        internal static Color NameColor = Color.white;
        internal static Color DistanceColor = new Color(1f, 0.84f, 0.30f);
        internal static Color TeammateColor = new Color(0.40f, 0.80f, 1f);
        internal static Color QuestItemColor = new Color(0.40f, 0.88f, 1f);
        internal static Color QuestLocationColor = new Color(0.69f, 0.44f, 1f);

        private static bool _colorWarningLogged;

        private static readonly Color DefaultName = new Color(0.96f, 0.96f, 0.96f);
        private static readonly Color DefaultDistance = new Color(1f, 0.84f, 0.30f);
        private static readonly Color DefaultTeammate = new Color(0.40f, 0.80f, 1f);
        private static readonly Color DefaultQuest = new Color(0.40f, 0.88f, 1f);
        private static readonly Color DefaultQuestLocation = new Color(0.69f, 0.44f, 1f);

        internal static void Bind(ConfigFile config)
        {
            Enabled = BindEntry(config, SecGeneral, "启用标记", true,
                "总开关。关闭后不绘制任何标记。游戏内按热键也可切换。");

            MasterHotkey = BindEntry(config, SecGeneral, "模块开关热键", KeyCode.None,
                "切换整个模组启用状态的热键（默认未定义，可在配置界面设置）。");

            ToggleKey = BindEntry(config, SecGeneral, "开关热键", KeyCode.None,
                "在战局内按此键切换标记显示。");

            UiHotkey = BindEntry(config, SecGeneral, "界面热键", KeyCode.F9,
                "打开/关闭 CAS 视觉辅助配置界面的热键。");

            EnableExperimental = BindEntry(config, SecGeneral, "启用测试/未完成功能", true,
                "在模组中未完全准备就绪的功能，可能导致游戏崩溃。");

            // 该功能当前固定开启（界面上置灰不可改）
            EnableExperimental.Value = true;

            ShowFaction = BindEntry(config, SecEnemy, "显示阵营", true,
                "在倒三角上方显示阵营（USEC / BEAR / SCAV / RAIDER / BOSS ...）。");

            ShowName = BindEntry(config, SecEnemy, "显示名称", true,
                "显示敌人名称（PMC 昵称 / bot 昵称）。");

            ShowDistance = BindEntry(config, SecEnemy, "显示距离", true,
                "显示玩家到目标的实际距离（米）。");

            ShowMarkerPoint = BindEntry(config, SecEnemy, "显示标记点", false,
                "在敌人头部（任务物品则在物品位置）额外画一个小圆点，遮挡判定与三角一致。");

            MarkerPointSize = BindEntry(config, SecEnemy, "标记点尺寸(像素)", 6f,
                "小圆点的半径（像素），实际直径 = 该值 × 2。");

            IgnoreOcclusion = BindEntry(config, SecEnemy, "无条件显示标记", false,
                "开启后跳过敌人的遮挡判定：被墙/地形挡住的目标也照样显示（纯透视）。" +
                "任务物品有单独的开关（3. 任务物品 分区）。");

            EnemyMarkersEnabled = BindEntry(config, SecEnemy, "启用敌人/队友标记", true,
                "控制敌人与队友标记的显示；关闭后不影响任务物品 / 任务地点标记。");

            ShowTeammates = BindEntry(config, SecEnemy, "显示队友", false,
                "同 GroupId 的队友也标记（带 [队友] 前缀）。");

            MaxDistance = BindEntry(config, SecEnemy, "最大距离(米)", 400f,
                "超过该距离的敌人 / 任务物品不标记。");

            ShowBackdrop = BindEntry(config, SecEnemy, "文字底衬", false,
                "在文字下画一层半透明黑底，提升复杂背景下的可读性。");

            MarkerStyle = BindEntry(config, SecEnemy, "三角样式", "Triangle",
                "Triangle = 贴图三角（边缘平滑）；Glyph = 直接用 \"▼\" 字形绘制。贴图在某些环境下不显示时可改用 Glyph。");

            MarkerSize = BindEntry(config, SecEnemy, "三角尺寸(像素)", 18f,
                "倒三角的边长（像素）。");

            FontSize = BindEntry(config, SecEnemy, "文字字号", 13,
                "阵营/名称/距离文字的字号。");

            Opacity = BindEntry(config, SecEnemy, "不透明度", 1f,
                "0~1。会影响三角、圆点与文字。");

            QuestItemMarkers = BindEntry(config, SecQuest, "任务物品标记", false,
                "标记地图上的任务物品（倒三角 + 物品名 + 距离）。");

            QuestIgnoreOcclusion = BindEntry(config, SecQuest, "任务物品无条件显示", false,
                "任务物品独立于敌人的遮挡开关：开启后被墙挡住的物品也显示。关闭则正常做遮挡判定。");

            LocationMarkersEnabled = BindEntry(config, SecQuestLocation, "启用地点标记", false,
                "地点标记总开关：任务地点 / 撤离点 / 转移点 / 路径点。");

            QuestLocationMarkers = BindEntry(config, SecQuestLocation, "任务地点标记", false,
                "标记进行中任务的地点（倒三角 + 任务名 + 距离）。位置取任务地点对象的中点。");

            QuestLocationIgnoreOcclusion = BindEntry(config, SecQuestLocation, "任务地点无条件显示", false,
                "任务地点独立于其他类别的遮挡开关：开启后被墙挡住的地点也显示。");

            ColorUsec = BindColor(config, "USEC 颜色", "#4AA3FF", "USEC 阵营颜色。");
            ColorBear = BindColor(config, "BEAR 颜色", "#FF5C5C", "BEAR 阵营颜色。");
            ColorScav = BindColor(config, "SCAV 颜色", "#D8C46A", "普通 Scav 颜色。");
            ColorRaider = BindColor(config, "RAIDER 颜色", "#FF9430", "掠夺者颜色。");
            ColorRogue = BindColor(config, "ROGUE 颜色", "#30D5C8", "叛变 USEC（Rogue）颜色。");
            ColorBoss = BindColor(config, "BOSS 颜色", "#FF3FD2", "Boss 颜色。");
            ColorGuard = BindColor(config, "GUARD 颜色", "#FFB03F", "Boss 护卫 / 跟随者颜色。");
            ColorCultist = BindColor(config, "CULTIST 颜色", "#B070FF", "邪教徒颜色。");
            ColorSniper = BindColor(config, "SNIPER 颜色", "#FFE14A", "狙击手颜色。");
            ColorBtr = BindColor(config, "BTR 颜色", "#9AA7B4", "BTR 颜色。");
            ColorInfected = BindColor(config, "INFECTED 颜色", "#7FBF5F", "感染者颜色。");
            ColorCivilian = BindColor(config, "CIVILIAN 颜色", "#E0E0E0", "平民颜色。");
            ColorOther = BindColor(config, "OTHER 颜色", "#FFFFFF", "未分类目标颜色。");
            ColorQuestItem = BindColor(config, "任务物品颜色", "#66E0FF", "任务物品标记颜色。");
            ColorQuestLocation = BindColor(config, "任务地点颜色", "#B070FF", "任务地点标记颜色。");
            ColorName = BindColor(config, "名称颜色", "#F5F5F5", "名称文字颜色。");
            ColorDistance = BindColor(config, "距离颜色", "#FFD64D", "距离文字颜色。");
            ColorTeammate = BindColor(config, "队友标记颜色", "#66CCFF", "队友前缀颜色。");

            IgnoreRoles = BindEntry(config, SecAdvanced, "忽略角色", "civilian",
                "逗号分隔的 WildSpawnType 小写名（如 civilian,infectedassault）。命中的目标永不标记。");

            OccluderLayers = BindEntry(config, SecAdvanced, "遮挡物理层", "HighPolyCollider,Terrain",
                "参与视线遮挡判定的物理层（逗号分隔）。默认只取建筑/地形的高模碰撞体；" +
                "把 LowPolyCollider 或 DoorLowPolyCollider 加进来会让关着的门也开始挡视线。");

            ThinThreshold = BindEntry(config, SecAdvanced, "薄片厚度阈值(米)", 0.06f,
                "沿射线方向的碰撞体包围盒厚度小于该值时视为玻璃/铁丝网一类的无厚度障碍，不参与遮挡。设为 0 可关闭该判定。");

            RefreshHz = BindEntry(config, SecAdvanced, "视线刷新频率(Hz)", 15f,
                "每秒做多少次遮挡判定。绘制每帧进行，调低可省性能。");

            ConfirmReads = BindEntry(config, SecAdvanced, "翻转确认次数", 2,
                "视线状态需要连续多少次读数一致才真正翻转，用于抑制掩体边缘的闪烁。1 = 不抑制。");

            DebugHud = BindEntry(config, SecAdvanced, "调试 HUD", false,
                "左上角显示候选/绘制/遮挡计数与策略开关，用于排查链路。");

            PerfLog = BindEntry(config, SecAdvanced, "性能日志", false,
                "每 10 秒输出一次模组自身耗时（Update / 候选刷新 / 遮挡 / OnGUI）与射线数量，用于排查掉帧。");

            HealthStatusHudEnabled = BindEntry(config, SecAssist, "健康状态显示", true,
                "在屏幕左上角显示止疼药生效中倒计时；关闭后不显示。");
        }

        /// <summary>调试分区保持可见，其余配置只在配置文件/新界面里维护，不在 ConfigurationManager 里显示。</summary>
        private static bool IsDebugSection(string section)
        {
            return section == SecAdvanced;
        }

        private static ConfigurationManagerAttributes HiddenTag()
        {
            return new ConfigurationManagerAttributes { Browsable = false };
        }

        private static ConfigEntry<T> BindEntry<T>(ConfigFile config, string section, string key, T defaultValue,
            string description)
        {
            if (IsDebugSection(section))
            {
                return config.Bind(section, key, defaultValue, description);
            }

            return config.Bind(section, key, defaultValue,
                new ConfigDescription(description, null, HiddenTag()));
        }

        private static ConfigEntry<T> BindEntry<T>(ConfigFile config, string section, string key, T defaultValue,
            ConfigDescription description)
        {
            if (IsDebugSection(section))
            {
                return config.Bind(section, key, defaultValue, description);
            }

            var tags = new System.Collections.Generic.List<object>();
            if (description != null && description.Tags != null)
            {
                tags.AddRange(description.Tags);
            }

            tags.Add(HiddenTag());

            return config.Bind(section, key, defaultValue,
                new ConfigDescription(description != null ? description.Description : string.Empty,
                    description != null ? description.AcceptableValues : null,
                    tags.ToArray()));
        }

        /// <summary>
        /// 绑定一条颜色配置。
        ///
        /// 值仍然是 "#RRGGBB" 字符串 —— BepInEx 6 的配置系统不接受 UnityEngine.Color。
        /// 通过 ConfigurationManagerAttributes.CustomDrawer 把面板里的默认输入框
        /// 换成"输入框 + 实时色块预览"（见 ColorDrawer）。
        /// </summary>
        private static ConfigEntry<string> BindColor(ConfigFile config, string key, string defaultValue, string description)
        {
            var attributes = new ConfigurationManagerAttributes
            {
                DispName = key,
                CustomDrawer = ColorDrawer.Draw
            };

            return BindEntry(config, 
                SecColor,
                key,
                defaultValue,
                new ConfigDescription(
                    description + "格式 #RRGGBB；输入非法值会自动重置。右侧色块实时预览。",
                    null,
                    attributes));
        }

        /// <summary>把 "#RRGGBB" 解析成 Color；失败返回 fallback 并只告警一次。</summary>
        internal static Color ParseHex(string value, Color fallback, string keyName = null)
        {
            Color color;
            if (ColorHex.TryParse(value, out color))
            {
                return color;
            }

            if (!string.IsNullOrEmpty(value))
            {
                WarnColor(value, keyName);
            }

            return fallback;
        }

        private static void WarnColor(string value, string keyName)
        {
            if (_colorWarningLogged)
            {
                return;
            }

            _colorWarningLogged = true;
            VisionHelperPlugin.Logger?.LogWarning(
                $"颜色值无法解析：{keyName ?? "?"} = \"{value}\"（应为 #RRGGBB），已使用默认值。");
        }

        /// <summary>每 5 秒（或配置改动后）刷新一次解析结果，避免每帧解析字符串。</summary>
        internal static void RefreshColors()
        {
            if (!Bound)
            {
                return;
            }

            Colors[FactionKind.Usec] = ParseHex(ColorUsec.Value, new Color(0.29f, 0.64f, 1f), "USEC");
            Colors[FactionKind.Bear] = ParseHex(ColorBear.Value, new Color(1f, 0.36f, 0.36f), "BEAR");
            Colors[FactionKind.Scav] = ParseHex(ColorScav.Value, new Color(0.85f, 0.77f, 0.42f), "SCAV");
            Colors[FactionKind.Raider] = ParseHex(ColorRaider.Value, new Color(1f, 0.58f, 0.19f), "RAIDER");
            Colors[FactionKind.Rogue] = ParseHex(ColorRogue.Value, new Color(0.19f, 0.84f, 0.78f), "ROGUE");
            Colors[FactionKind.Boss] = ParseHex(ColorBoss.Value, new Color(1f, 0.25f, 0.82f), "BOSS");
            Colors[FactionKind.Guard] = ParseHex(ColorGuard.Value, new Color(1f, 0.69f, 0.25f), "GUARD");
            Colors[FactionKind.Cultist] = ParseHex(ColorCultist.Value, new Color(0.69f, 0.44f, 1f), "CULTIST");
            Colors[FactionKind.Sniper] = ParseHex(ColorSniper.Value, new Color(1f, 0.88f, 0.29f), "SNIPER");
            Colors[FactionKind.Btr] = ParseHex(ColorBtr.Value, new Color(0.60f, 0.65f, 0.71f), "BTR");
            Colors[FactionKind.Infected] = ParseHex(ColorInfected.Value, new Color(0.50f, 0.75f, 0.37f), "INFECTED");
            Colors[FactionKind.Civilian] = ParseHex(ColorCivilian.Value, new Color(0.88f, 0.88f, 0.88f), "CIVILIAN");
            Colors[FactionKind.Other] = ParseHex(ColorOther.Value, Color.white, "OTHER");

            NameColor = ParseHex(ColorName.Value, DefaultName, "Name");
            DistanceColor = ParseHex(ColorDistance.Value, DefaultDistance, "Distance");
            TeammateColor = ParseHex(ColorTeammate.Value, DefaultTeammate, "Teammate");
            QuestItemColor = ParseHex(ColorQuestItem.Value, DefaultQuest, "QuestItem");
            QuestLocationColor = ParseHex(ColorQuestLocation.Value, DefaultQuestLocation, "QuestLocation");
        }

        internal static Color ColorOf(FactionKind kind)
        {
            Color c;
            return Colors.TryGetValue(kind, out c) ? c : Color.white;
        }

        internal static void LogSummary(ManualLogSource log)
        {
            if (log == null)
            {
                return;
            }

            log.LogInfo(
                "配置摘要：" +
                $"开关={Enabled?.Value} 热键={ToggleKey?.Value} 距离={MaxDistance?.Value}m " +
                $"无条件显示={IgnoreOcclusion?.Value} 标记点={ShowMarkerPoint?.Value} " +
                $"任务物品={QuestItemMarkers?.Value} 任务地点={QuestLocationMarkers?.Value} 队友={ShowTeammates?.Value} " +
                $"样式={MarkerStyle?.Value} 三角={MarkerSize?.Value}px 字号={FontSize?.Value} " +
                $"遮挡层=[{OccluderLayers?.Value}] 薄片阈值={ThinThreshold?.Value}m " +
                $"刷新={RefreshHz?.Value}Hz 确认={ConfirmReads?.Value}");
        }
    }
}
