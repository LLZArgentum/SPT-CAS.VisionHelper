using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 三个标记页共用的行项：
    ///   · 标记距离配置（全局最大距离）；
    ///   · 敌人/物品预设的内联列表（名称 / 颜色 / 开关，不再单独页面）。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private static bool _enemyPresetExpanded = true;
        private static bool _corpseExpanded = true;
        private static bool _itemPresetExpanded = true;
        private static bool _placeRefreshExpanded = true;
        private static bool _placePresetExpanded = true;

        private static readonly string[] DistanceOptions =
        {
            "100", "200", "300", "400", "500", "600", "800", "1000", "1500"
        };

        /// <summary>标记距离配置：写 Settings.MaxDistance（三个页面共用同一值）。</summary>
        private static void DrawDistanceRow(float x, float y, bool enabled, Color titleColor, Color descColor)
        {
            float current = Settings.MaxDistance != null ? Settings.MaxDistance.Value : 400f;
            string label = Mathf.RoundToInt(current).ToString();

            Badge(x, y + U(4f), "circle.png");
            GUI.Label(new Rect(x + U(48f), y, U(420f), U(24f)), "标记距离配置",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), y + U(22f), U(520f), U(18f)), "超过该距离的目标不显示",
                Style(UInt(10f), descColor));

            Dropdown(new Rect(_window.x + W - RightPad - U(110f), y + U(3f), U(110f), U(24f)),
                "markerDistance", label, DistanceOptions,
                v =>
                {
                    float parsed;
                    if (!float.TryParse(v, out parsed))
                    {
                        return;
                    }

                    float oldValue = Settings.MaxDistance.Value;
                    RecordUndo(() => Settings.MaxDistance.Value = oldValue);
                    Settings.MaxDistance.Value = Mathf.Clamp(parsed, 20f, 2000f);
                },
                null, enabled);
        }

        // ------------------------------------------------------------------ 敌人预设（内联）

        private static void DrawEnemyPresetInline(float x, float y, bool on, Color titleColor, Color descColor)
        {
            DrawPresetHeader(x, y, on, titleColor, descColor,
                "敌人/队友标记预设配置", "配置各阵营是否显示与配色",
                ref _enemyPresetExpanded, "enemyPresetInline");

            if (!_enemyPresetExpanded)
            {
                return;
            }

            EnemyPageConfig config = EnemyPageConfig.Current;
            string[] keys = EnemyPageConfig.PresetFactionKeys;

            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                EnemyPageConfig.FactionPreset preset = config.GetFaction(key);
                float rowY = y + U(34f) + U(40f) * i;

                GUI.Label(new Rect(x + U(16f), rowY, U(420f), U(40f)),
                    EnemyPageConfig.PresetFactionName(key), Style(UInt(14f), titleColor));

                DrawPresetControls(rowY, preset.Visible, !on || _closing,
                    EnemyPageConfig.ColorForKey(key, Settings.ColorOf(EnemyPageConfig.KindOfKey(key))),
                    () => OpenColorModal(key),
                    v =>
                    {
                        bool oldVisible = preset.Visible;
                        RecordUndo(() =>
                        {
                            preset.Visible = oldVisible;
                            config.Save();
                        });

                        preset.Visible = v;
                        config.Save();
                    },
                    "factionInline_" + key);
            }
        }

        // ------------------------------------------------------------------ 目标尸体（内联）

        /// <summary>显示目标尸体：总开关 + 可折叠抽屉（各阵营尸体标记的遮挡开关 / 显示开关）。</summary>
        private static void DrawCorpseInline(float x, float y, bool pageOn)
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            bool showCorpses = config.ShowCorpses;
            bool active = pageOn && showCorpses;

            Color titleColor = active ? TextPrimary : Dim(TextPrimary);
            Color descColor = active ? TextSecondary : Dim(TextSecondary);

            float toggleX = _window.x + W - RightPad - U(44f);
            var masterTrack = new Rect(toggleX, y + U(4f), U(44f), U(24f));
            float chevronX = toggleX - U(10f) - U(14f);

            // 标题区域（不含右侧总开关）可点击展开/收起抽屉
            var headerRect = new Rect(x, y, chevronX + U(14f) - x, U(32f));
            bool headerHover = pageOn && !_closing && headerRect.Contains(MouseInContent());

            if (headerHover)
            {
                GUI.color = C(Color.white);
                GUI.DrawTexture(headerRect, UiTextures.RoundedColor((int)headerRect.width,
                    (int)headerRect.height, UInt(6f), new Color(1f, 1f, 1f, 0.05f)));
            }

            Badge(x, y + U(2f), "skull.png", U(30f), U(18f), active);
            GUI.Label(new Rect(x + U(48f), y - U(2f), U(420f), U(22f)), "显示目标尸体",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), y + U(16f), U(460f), U(16f)), "标记被击杀目标的尸体位置",
                Style(UInt(10f), descColor));

            GUI.color = C(pageOn ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(new Rect(chevronX, y + U(7f), U(14f), U(14f)),
                UiTextures.FromResource(_corpseExpanded ? "chevron-up.png" : "chevron-down.png"));
            GUI.color = C(Color.white);

            if (pageOn && !_closing && !_inputBlocked && GUI.Button(headerRect, GUIContent.none, GUIStyle.none))
            {
                _corpseExpanded = !_corpseExpanded;
            }

            if (ToggleSwitch("enemyShowCorpses", masterTrack, showCorpses, !pageOn || _closing))
            {
                bool oldShow = showCorpses;
                RecordUndo(() =>
                {
                    config.ShowCorpses = oldShow;
                    config.Save();
                });

                config.ShowCorpses = !oldShow;
                config.Save();
            }

            if (!_corpseExpanded)
            {
                return;
            }

            string[] keys = EnemyPageConfig.PresetFactionKeys;
            bool rowsEnabled = active && !_closing;

            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                EnemyPageConfig.FactionPreset preset = config.GetFaction(key);
                float rowY = y + U(34f) + U(40f) * i;

                GUI.Label(new Rect(x + U(16f), rowY, U(360f), U(40f)),
                    EnemyPageConfig.PresetFactionName(key),
                    Style(UInt(14f), active ? TextPrimary : Dim(TextPrimary)));

                // 右侧从左到右：遮挡图标 + 遮挡开关；I/O 图标 + 显示开关
                float visToggleX = toggleX;
                float visIconX = visToggleX - U(8f) - U(18f);
                float occToggleX = visIconX - U(14f) - U(44f);
                float occIconX = occToggleX - U(8f) - U(18f);
                float iconY = rowY + (U(40f) - U(18f)) * 0.5f;

                DrawTintIcon(occIconX, iconY, "occlusion.png", rowsEnabled);
                var occTrack = new Rect(occToggleX, rowY + U(8f), U(44f), U(24f));
                if (ToggleSwitch("corpseOcc_" + key, occTrack, preset.CorpseOcclusion, !rowsEnabled))
                {
                    bool oldOcc = preset.CorpseOcclusion;
                    RecordUndo(() =>
                    {
                        preset.CorpseOcclusion = oldOcc;
                        config.Save();
                    });

                    preset.CorpseOcclusion = !oldOcc;
                    config.Save();
                }

                DrawTintIcon(visIconX, iconY, "io.png", rowsEnabled);
                var visTrack = new Rect(visToggleX, rowY + U(8f), U(44f), U(24f));
                if (ToggleSwitch("corpseVis_" + key, visTrack, preset.CorpseVisible, !rowsEnabled))
                {
                    bool oldVis = preset.CorpseVisible;
                    RecordUndo(() =>
                    {
                        preset.CorpseVisible = oldVis;
                        config.Save();
                    });

                    preset.CorpseVisible = !oldVis;
                    config.Save();
                }
            }
        }

        private static void DrawTintIcon(float x, float y, string iconFile, bool enabled)
        {
            Texture2D icon = UiTextures.FromResource(iconFile);
            if (icon == null)
            {
                return;
            }

            GUI.color = C(enabled ? TextSecondary : Dim(TextSecondary));
            GUI.DrawTexture(new Rect(x, y, U(18f), U(18f)), icon);
            GUI.color = C(Color.white);
        }

        // ------------------------------------------------------------------ 物品预设（内联）

        private static void DrawItemPresetInline(float x, float y, bool on, Color titleColor, Color descColor)
        {
            DrawPresetHeader(x, y, on, titleColor, descColor,
                "物品标记预设配置", "配置各物品类别是否显示与配色",
                ref _itemPresetExpanded, "itemPresetInline");

            if (!_itemPresetExpanded)
            {
                return;
            }

            ItemPageConfig config = ItemPageConfig.Current;

            for (int i = 0; i < ItemPageConfig.CategoryKeys.Length; i++)
            {
                string key = ItemPageConfig.CategoryKeys[i];
                ItemPageConfig.CategoryPreset preset = config.GetCategory(key);
                bool available = ItemPageConfig.IsCategoryAvailable(key);
                float rowY = y + U(34f) + U(40f) * i;

                string name = ItemPageConfig.CategoryName(key) + (available ? string.Empty : "（暂不可用）");
                GUI.Label(new Rect(x + U(16f), rowY, U(520f), U(40f)), name,
                    Style(UInt(14f), available ? titleColor : Dim(titleColor)));

                DrawPresetControls(rowY, preset.Visible, !on || !available || _closing,
                    ItemPageConfig.CategoryColor(key, Color.white),
                    () => OpenItemColorModal(key),
                    v =>
                    {
                        bool oldVisible = preset.Visible;
                        RecordUndo(() =>
                        {
                            preset.Visible = oldVisible;
                            config.Save();
                        });

                        preset.Visible = v;
                        config.Save();
                    },
                    "itemCategoryInline_" + key);
            }
        }

        /// <summary>预设分组标题（可折叠）。</summary>
        private static void DrawPresetHeader(float x, float y, bool on, Color titleColor, Color descColor,
            string title, string description, ref bool expanded, string buttonId)
        {
            var headerRect = new Rect(x, y, W - ContentX - RightPad, U(30f));
            bool hover = on && !_closing && headerRect.Contains(MouseInContent());

            if (hover)
            {
                GUI.color = C(Color.white);
                GUI.DrawTexture(headerRect, UiTextures.RoundedColor((int)headerRect.width,
                    (int)headerRect.height, UInt(6f), new Color(1f, 1f, 1f, 0.05f)));
            }

            Badge(x, y + U(2f), "preset.png", U(30f), U(18f), on);

            GUI.Label(new Rect(x + U(48f), y - U(2f), U(420f), U(22f)), title,
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), y + U(16f), U(460f), U(16f)), description,
                Style(UInt(10f), descColor));

            GUI.color = C(on ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(new Rect(_window.x + W - RightPad - U(16f), y + U(7f), U(14f), U(14f)),
                UiTextures.FromResource(expanded ? "chevron-up.png" : "chevron-down.png"));
            GUI.color = C(Color.white);

            if (on && !_closing && !_inputBlocked && GUI.Button(headerRect, GUIContent.none, GUIStyle.none))
            {
                expanded = !expanded;
            }
        }

        /// <summary>预设行右侧的色块 + 开关。</summary>
        private static void DrawPresetControls(float rowY, bool value, bool disabled, Color swatchColor,
            Action openColor, Action<bool> setValue, string toggleKey)
        {
            float toggleX = _window.x + W - RightPad - U(44f);
            var track = new Rect(toggleX, rowY + U(8f), U(44f), U(24f));
            var swatch = new Rect(toggleX - U(14f) - U(24f), rowY + U(7f), U(24f), U(24f));

            GUI.color = C(new Color(1f, 1f, 1f, disabled ? 0.14f : 0.28f));
            GUI.DrawTexture(new Rect(swatch.x - 1.5f, swatch.y - 1.5f, swatch.width + 3f, swatch.height + 3f),
                UiTextures.RoundedColor((int)(swatch.width + 3f), (int)(swatch.height + 3f), UInt(5f), Color.white));

            Color fill = swatchColor;
            fill.a = disabled ? 0.45f : 1f;
            GUI.color = C(fill);
            GUI.DrawTexture(swatch, UiTextures.RoundedColor((int)swatch.width, (int)swatch.height, UInt(4f), Color.white));
            GUI.color = C(Color.white);

            if (!disabled && !_closing && !_inputBlocked && GUI.Button(swatch, GUIContent.none, GUIStyle.none))
            {
                openColor?.Invoke();
            }

            if (ToggleSwitch(toggleKey, track, value, disabled))
            {
                setValue(!value);
            }
        }
    }
}
