using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>"物品标记"页（与敌人/队友标记页同一套视觉与交互）。</summary>
    internal static partial class VisionHelperUi
    {
        private static string _itemRefreshBuffer;
        private static float _itemPreviewEpoch;
        private static string _itemPreviewKey;

        /// <summary>物品预览的刷新节拍（周期循环 / 从不只演示一次）。</summary>
        private static float ItemPreviewAlpha()
        {
            ItemPageConfig config = ItemPageConfig.Current;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            if (mode == "始终")
            {
                return 1f;
            }

            float period = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            float fade = EnemyPageConfig.FadeSeconds(config.RefreshMode, config.Fade, config.RefreshSeconds);
            if (fade <= 0f)
            {
                return 1f;
            }

            string key = mode + ":" + period.ToString("0.#") + ":" + fade.ToString("0.#");
            if (!string.Equals(_itemPreviewKey, key, StringComparison.Ordinal))
            {
                _itemPreviewKey = key;
                _itemPreviewEpoch = Time.unscaledTime;
            }

            float elapsed = Time.unscaledTime - _itemPreviewEpoch;
            if (mode == "周期")
            {
                elapsed %= Mathf.Max(0.01f, period);
            }

            return Mathf.Clamp01(1f - elapsed / fade);
        }

        private static int _itemCategoryTab;

        private static void DrawItemPage()
        {
            ItemPageConfig config = ItemPageConfig.Current;
            bool on = Settings.QuestItemMarkers != null && Settings.QuestItemMarkers.Value;
            string hotkey = EnemyPageConfig.KeyLabel(config.ItemHotkey);

            DrawTopBar("画面标记", "物品标记", on ? "已启用" : "已停用", on, "itemHotkey", hotkey);

            float x = DsContentX;
            float y = DrawPageTitle("物品标记", "按类别管理物品标记、刷新规则与显示样式", "box.png", false);
            float bottom = _window.y + H - U(22f);
            float gridH = Mathf.Max(U(320f), bottom - y);
            float leftW = U(310f);
            float gap = U(16f);

            DrawItemPreviewCard(new Rect(x, y, leftW, gridH), on, config);
            DrawItemControlCard(new Rect(x + leftW + gap, y, DsContentW - leftW - gap, gridH), on, config);
        }

        private static void DrawItemPreviewCard(Rect rect, bool on, ItemPageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float pad = U(14f);
            float ix = rect.x + pad;
            float iw = rect.width - pad * 2f;
            float captionH = U(20f);
            float rowH = U(25f);
            float stageH = Mathf.Max(U(84f), rect.height - pad * 2f - captionH - rowH * 9f - U(8f));

            var stage = new Rect(ix, rect.y + pad, iw, stageH);
            DsSq(stage.x - U(1f), stage.y - U(1f), stage.width + U(2f), stage.height + U(2f), 13f, Divider, NCard);
            DrawItemPreview(stage);

            float capY = stage.yMax + U(3f);
            DsLabel(ix, capY, iw * 0.55f, captionH, "实时预览", 9f, TextSecondary);
            DsLabel(ix, capY, iw, captionH, "任务物品示例", 9f, TextFaint, false, TextAnchor.MiddleRight);

            float ry = rect.y + pad + stageH + captionH + U(6f);

            // 1) 启用物品标记
            DsLabel(ix, ry, iw - U(48f), rowH, "启用物品标记", 10f, TextPrimary);
            if (DsSwitch("itemEnabled", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    on, _closing))
            {
                bool old = on;
                RecordUndo(() => Settings.QuestItemMarkers.Value = old);
                Settings.QuestItemMarkers.Value = !old;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 2) 遮挡剔除
            DsLabel(ix, ry, iw - U(48f), rowH, "遮挡剔除", 10f, TextPrimary);
            bool culling = !Settings.QuestIgnoreOcclusion.Value;
            if (DsSwitch("itemOcclusion", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    culling, !on || _closing))
            {
                bool oldIgnore = Settings.QuestIgnoreOcclusion.Value;
                RecordUndo(() => Settings.QuestIgnoreOcclusion.Value = oldIgnore);
                Settings.QuestIgnoreOcclusion.Value = !oldIgnore;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 3) 标记距离
            DsLabel(ix, ry, U(90f), rowH, "标记距离", 10f, TextPrimary);
            float current = Settings.MaxDistance != null ? Settings.MaxDistance.Value : 400f;
            Dropdown(new Rect(ix + iw - U(78f), ry + (rowH - U(24f)) * 0.5f, U(78f), U(24f)),
                "itemDistance", Mathf.RoundToInt(current).ToString(), DistanceOptions,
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
                null, on && !_closing && !_inputBlocked);

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 4) 精确标记
            DsLabel(ix, ry, iw - U(48f), rowH, "精确标记", 10f, TextPrimary);
            if (DsSwitch("itemPrecise", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool old = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = old);
                Settings.ShowMarkerPoint.Value = !old;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 5-9) 刷新配置（紧凑行）
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodEnabled = on && mode == "周期";
            bool refreshKeyEnabled = on && mode != "始终";

            DsLabel(ix, ry, U(90f), rowH, "刷新策略", 10f, on ? TextPrimary : TextFaint);
            Dropdown(new Rect(ix + iw - U(96f), ry + (rowH - U(24f)) * 0.5f, U(96f), U(24f)),
                "itemRefreshMode", mode, EnemyPageConfig.RefreshModes,
                v =>
                {
                    string oldMode = config.RefreshMode;
                    string oldFade = config.Fade;
                    RecordUndo(() =>
                    {
                        config.RefreshMode = oldMode;
                        config.Fade = oldFade;
                        config.Save();
                    });
                    config.RefreshMode = EnemyPageConfig.NormalizeMode(v);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                },
                null, on && !_closing && !_inputBlocked);

            ry += rowH;
            DsLabel(ix, ry, U(110f), rowH, "强制刷新热键", 10f, refreshKeyEnabled ? TextPrimary : TextFaint);
            string refreshKey = EnemyPageConfig.KeyLabel(config.RefreshHotkey);
            float kw = Mathf.Max(U(34f), DsMeasure(refreshKey, 10f, true, true).x + U(12f));
            if (DsKeycapButton(new Rect(ix + iw - kw, ry + (rowH - U(22f)) * 0.5f, kw, U(22f)), "itemRefresh",
                    refreshKey, !refreshKeyEnabled || _closing))
            {
                _capturingKeyId = "itemRefresh";
            }

            ry += rowH;
            DsLabel(ix, ry, U(110f), rowH, "刷新周期（秒）", 10f, periodEnabled ? TextPrimary : TextFaint);
            ItemNumberInput(new Rect(ix + iw - U(70f), ry + (rowH - U(24f)) * 0.5f, U(70f), U(24f)), config,
                periodEnabled && !_closing && !_inputBlocked);

            ry += rowH;
            DsLabel(ix, ry, U(90f), rowH, "渐隐", 10f, periodEnabled ? TextPrimary : TextFaint);
            float currentPeriod = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            Dropdown(new Rect(ix + iw - U(96f), ry + (rowH - U(24f)) * 0.5f, U(96f), U(24f)),
                "itemFade", EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod), EnemyPageConfig.FadeOptions,
                v =>
                {
                    string oldFade = config.Fade;
                    RecordUndo(() =>
                    {
                        config.Fade = oldFade;
                        config.Save();
                    });
                    config.Fade = EnemyPageConfig.NormalizeFade(v, config.RefreshSeconds);
                    config.Save();
                },
                option => !(option == "短周期" && currentPeriod <= 5f),
                periodEnabled && !_closing && !_inputBlocked);

            ry += rowH;
            DsLabel(ix, ry, iw - U(48f), rowH, "启用刷新跟踪", 10f, on ? TextPrimary : TextFaint);
            if (DsSwitch("itemTrackRefresh", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f),
                    U(22f)), config.TrackRefresh, !on || _closing))
            {
                bool oldTrack = config.TrackRefresh;
                RecordUndo(() =>
                {
                    config.TrackRefresh = oldTrack;
                    config.Save();
                });
                config.TrackRefresh = !oldTrack;
                config.Save();
            }
        }

        private static string ItemCategoryDescription(string key)
        {
            switch (key)
            {
                case "StoryQuestItem":
                    return "进行中主线剧情任务需要的专有任务物品";
                case "SideQuestItem":
                    return "进行中支线任务需要的专有任务物品";
                case "StoryRequiredItem":
                    return "主线剧情任务要求上交 / 寻找的普通战利品";
                case "SideRequiredItem":
                    return "普通任务要求上交 / 寻找的普通战利品";
                case "Wishlist":
                    return "愿望单物品 · 暂未开放";
                case "Kappa":
                    return "3×4 安全箱任务要求物品 · 暂未开放";
                default:
                    return string.Empty;
            }
        }

        private static void DrawItemControlCard(Rect rect, bool on, ItemPageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float ix = rect.x + U(16f);
            float iw = rect.width - U(32f);
            float y = rect.y + U(14f);
            float bottom = rect.yMax - U(12f);

            // 类别分段控件：2 列 × 3 行
            string[] keys = ItemPageConfig.CategoryKeys;
            float gap = U(6f);
            float tabW = (iw - gap) * 0.5f;
            float tabH = U(28f);
            float tabGap = U(5f);
            for (int i = 0; i < keys.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                var tab = new Rect(ix + col * (tabW + gap), y + row * (tabH + tabGap), tabW, tabH);
                bool active = _itemCategoryTab == i;
                bool available = ItemPageConfig.IsCategoryAvailable(keys[i]);
                bool hover = tab.Contains(Event.current.mousePosition);
                Color border = active ? Accent : (hover ? AppLine : Divider);
                Color fill = active ? AccentSoft : (hover ? Surface3 : Surface2);
                DsSq(tab, 8f, border, NControl, 15, active ? 0.85f : 1f);
                float ins = U(1f);
                DsSq(tab.x + ins, tab.y + ins, tab.width - ins * 2f, tab.height - ins * 2f, 7f, fill, NControl);
                Color catColor = ItemPageConfig.CategoryColor(keys[i], Color.white);
                DsSq(tab.x + U(8f), tab.center.y - U(4f), U(8f), U(8f), 3f, available ? catColor : TextFaint,
                    NSwatch, 15, available ? 1f : 0.55f);
                DsLabel(tab.x + U(21f), tab.y, tabW - U(28f), tabH, ItemPageConfig.CategoryName(keys[i]),
                    9.5f, active ? Accent : (available ? TextPrimary : TextFaint), active, TextAnchor.MiddleLeft,
                    false, true);
                if (!_closing && GUI.Button(tab, GUIContent.none, GUIStyle.none))
                {
                    _itemCategoryTab = i;
                }
            }

            y += 3f * tabH + 2f * tabGap + U(10f);

            // 当前类别详情
            _itemCategoryTab = Mathf.Clamp(_itemCategoryTab, 0, keys.Length - 1);
            string key = keys[_itemCategoryTab];
            ItemPageConfig.CategoryPreset preset = config.GetCategory(key);
            bool catAvailable = ItemPageConfig.IsCategoryAvailable(key);
            float detailH = U(66f);
            var detail = new Rect(ix, y, iw, detailH);
            DsSq(detail, 12f, Divider, NCard);
            float di = U(1f);
            DsSq(detail.x + di, detail.y + di, detail.width - di * 2f, detail.height - di * 2f, 11f, Surface2, NCard);

            Color color = ItemPageConfig.CategoryColor(key, Color.white);
            var swatch = new Rect(detail.x + U(14f), detail.y + U(14f), U(24f), U(24f));
            DsSq(swatch, 7f, color, NSwatch, 15, catAvailable ? 1f : 0.45f);
            if (catAvailable)
            {
                var swHit = new Rect(swatch.x - U(4f), swatch.y - U(4f), swatch.width + U(8f), swatch.height + U(8f));
                if (swHit.Contains(Event.current.mousePosition))
                {
                    DsSq(swHit, 9f, HoverBg, NControl);
                    DsSq(swatch, 7f, color, NSwatch);
                }

                if (!_closing && !_inputBlocked && GUI.Button(swHit, GUIContent.none, GUIStyle.none))
                {
                    OpenItemColorModal(key);
                }
            }

            DsLabel(detail.x + U(50f), detail.y + U(10f), iw - U(150f), U(20f),
                ItemPageConfig.CategoryName(key), 12f, catAvailable ? TextPrimary : TextFaint, true);
            DsLabel(detail.x + U(50f), detail.y + U(32f), iw - U(140f), U(20f),
                ItemCategoryDescription(key), 10f, catAvailable ? TextSecondary : TextFaint, false,
                TextAnchor.MiddleLeft, false, true);

            var catSwitch = new Rect(detail.xMax - U(14f) - U(40f), detail.center.y - U(11f), U(40f), U(22f));
            if (catAvailable)
            {
                if (DsSwitch("itemCategory__" + key, catSwitch, preset.Visible, !on || _closing))
                {
                    bool oldVisible = preset.Visible;
                    RecordUndo(() =>
                    {
                        preset.Visible = oldVisible;
                        config.Save();
                    });
                    preset.Visible = !oldVisible;
                    config.Save();
                }
            }
            else
            {
                DsSwitch("itemCategory__" + key, catSwitch, false, true);
                DsLabel(detail.xMax - U(150f), detail.y, U(90f), detailH, "暂不可用", 9f, TextFaint, false,
                    TextAnchor.MiddleRight);
            }

            y += detailH + U(12f);

            // 自定义物品配置入口
            float customH = U(48f);
            var custom = new Rect(ix, y, iw, customH);
            DsSq(custom, 12f, Divider, NCard);
            DsSq(custom.x + di, custom.y + di, custom.width - di * 2f, custom.height - di * 2f, 11f, Surface2, NCard);
            var cIcon = new Rect(custom.x + U(12f), custom.y + (customH - U(30f)) * 0.5f, U(30f), U(30f));
            DsIconBadge(cIcon, "box.png", Surface3, TextAccentOrSecondary(false), 9f, NControl, 0.50f);
            DsLabel(custom.x + U(50f), custom.center.y - U(17f), iw - U(140f), U(18f), "自定义物品配置", 11.5f,
                TextPrimary, true);
            DsLabel(custom.x + U(50f), custom.center.y + U(1f), iw - U(140f), U(16f), "增删自定义物品标记与配色",
                9.5f, TextSecondary);
            var gotoCustom = new Rect(custom.xMax - U(12f) - U(72f), custom.center.y - U(14f), U(72f), U(28f));
            if (DsButton(gotoCustom, "配置", false, _closing || _inputBlocked, null, 9f))
            {
                Navigate(PageItemCustom);
            }

            y += customH + U(12f);

            // 标记样式
            float styleH = U(34f);
            DsLabel(ix, y, iw - U(130f), styleH, "标记样式", 10.5f, on ? TextPrimary : TextFaint);
            string style = EnemyPageConfig.NormalizeMarkerStyle(config.MarkerStyle);
            Dropdown(new Rect(ix + iw - U(110f), y + U(4f), U(110f), U(26f)), "itemMarkerStyle", style,
                EnemyPageConfig.MarkerStyles,
                v =>
                {
                    string oldStyle = config.MarkerStyle;
                    RecordUndo(() =>
                    {
                        config.MarkerStyle = oldStyle;
                        config.Save();
                    });
                    config.MarkerStyle = EnemyPageConfig.NormalizeMarkerStyle(v);
                    config.Save();
                },
                null, on && !_closing && !_inputBlocked);

            y += styleH + U(8f);
            DsLine(ix, ix + iw, y, Divider);
            y += U(8f);
            DsLabel(ix, y, iw, U(18f), "类别颜色与开关会立即作用于战场标记；自定义物品可添加单个物品。",
                9.5f, TextSecondary);
            DsLabel(ix, y + U(20f), iw, U(18f), "不可用类别仍然保留，并说明暂未开放的原因。", 9.5f, TextFaint);
            _ = bottom;
        }

        private static Color TextAccentOrSecondary(bool accent)
        {
            return accent ? Accent : TextSecondary;
        }

        private static void ItemConfigRow(float x, float y, string iconFile, string title, string description,
            int targetPage)
        {
            Badge(x, y + U(4f), iconFile);
            GUI.Label(new Rect(x + U(48f), y, U(460f), U(24f)), title, Style(UInt(15f), TextPrimary));
            GUI.Label(new Rect(x + U(48f), y + U(22f), U(560f), U(18f)), description,
                Style(UInt(10f), TextSecondary));

            var button = new Rect(_window.x + W - RightPad - U(64f), y + U(3f), U(64f), U(26f));

            GUI.color = C(Color.white);
            GUI.DrawTexture(button, UiTextures.RoundedColor((int)button.width, (int)button.height, UInt(5f), ControBg));
            GUI.Label(button, "配置", Style(UInt(11f), TextSecondary, FontStyle.Normal, TextAnchor.MiddleCenter));

            if (!_closing && !_inputBlocked && GUI.Button(button, GUIContent.none, GUIStyle.none))
            {
                Navigate(targetPage);
            }
        }

        private static void ItemNumberInput(Rect rect, ItemPageConfig config, bool enabled)
        {
            if (_itemRefreshBuffer == null)
            {
                _itemRefreshBuffer = config.RefreshSeconds.ToString("0.#");
            }

            GUI.color = C(enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(5f),
                _refreshInvalid ? new Color(1f, 0.35f, 0.35f, 0.10f) : ControBg));
            GUI.color = C(Color.white);

            if (!enabled)
            {
                GUI.Label(new Rect(rect.x, rect.y, rect.width, rect.height),
                    config.RefreshSeconds.ToString("0.#"),
                    Style(UInt(11f), Dim(TextPrimary), FontStyle.Normal, TextAnchor.MiddleCenter));
                return;
            }

            GUI.SetNextControlName("cas_item_refresh_seconds");
            string typed = GUI.TextField(
                new Rect(rect.x + U(8f), rect.y + U(2f), rect.width - U(16f), rect.height - U(4f)),
                _itemRefreshBuffer ?? string.Empty,
                Style(UInt(11f), _refreshInvalid ? new Color(1f, 0.45f, 0.45f) : TextPrimary));

            if (!string.Equals(typed, _itemRefreshBuffer, StringComparison.Ordinal))
            {
                _itemRefreshBuffer = typed;

                if (TryParsePeriod(typed, out float value))
                {
                    _refreshInvalid = false;
                    if (!Mathf.Approximately(value, config.RefreshSeconds))
                    {
                        float oldSeconds = config.RefreshSeconds;
                        RecordUndo(() =>
                        {
                            config.RefreshSeconds = oldSeconds;
                            config.Save();
                            _itemRefreshBuffer = oldSeconds.ToString("0.#");
                        });
                    }

                    config.RefreshSeconds = value;
                    config.Save();
                }
                else
                {
                    _refreshInvalid = true;
                }
            }

            if (GUI.GetNameOfFocusedControl() != "cas_item_refresh_seconds" && _refreshInvalid)
            {
                _itemRefreshBuffer = config.RefreshSeconds.ToString("0.#");
                _refreshInvalid = false;
            }
        }

        private static void DrawItemPreview(Rect rect)
        {
            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(8f), PanelBg));

            // 与战局一致：关闭"启用物品标记"后预览也不显示标记
            if (Settings.QuestItemMarkers == null || !Settings.QuestItemMarkers.Value)
            {
                return;
            }

            TargetInfo demo = MarkerPainter.CreateItemDemoTarget();
            if (demo == null)
            {
                return;
            }

            Textures.Ensure();
            if (Textures.Triangle == null || Textures.NameStyle == null || Textures.DistanceStyle == null)
            {
                return;
            }

            const float demoScale = 0.9f;
            float stack = DemoMarkerStack(demoScale);
            float scale = _scale * demoScale;
            float sx = rect.center.x;
            float sy = rect.y + (rect.height + stack) * 0.5f - U(4f);
            float opacity = Mathf.Clamp01(Settings.Opacity != null ? Settings.Opacity.Value : 1f) * _fade * ItemPreviewAlpha();

            Matrix4x4 old = GUI.matrix;
            Color oldColor = GUI.color;

            GUI.matrix = Matrix4x4.TRS(new Vector3(sx, sy, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));

            MarkerPainter.DrawMarker(
                demo,
                0f,
                0f,
                Mathf.Clamp(Settings.MarkerSize != null ? Settings.MarkerSize.Value : 18f, 6f, 48f),
                opacity,
                MarkerPainter.IsGlyphStyle(),
                25f);

            if (Settings.ShowMarkerPoint != null && Settings.ShowMarkerPoint.Value)
            {
                GUI.color = new Color(1f, 1f, 1f, opacity);
                GUI.DrawTexture(new Rect(-3f, -3f, 6f, 6f), Textures.Dot);
                GUI.color = Color.white;
            }

            GUI.matrix = old;
            GUI.color = oldColor;
        }
    }
}
