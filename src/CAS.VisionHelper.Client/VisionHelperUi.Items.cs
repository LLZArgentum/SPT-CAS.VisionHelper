using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 物品标记页（与敌人/地点页统一：左侧预览 + 总开关/遮挡/距离/精确，右侧 常规 / 刷新 / 高级 三标签页）。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private static float _itemPreviewEpoch;
        private static string _itemPreviewKey;
        private static string _itemRefreshBuffer;
        private static int _itemCategoryTab;
        private static int _itemTabIndex;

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

        private static void DrawItemPage()
        {
            ItemPageConfig config = ItemPageConfig.Current;
            bool on = Settings.QuestItemMarkers != null && Settings.QuestItemMarkers.Value;

            // 顶栏右侧只保留启用状态胶囊（键帽移到左栏"启用物品标记"行）
            DrawTopBar("画面标记", "物品标记", on ? "已启用" : "已停用", on);

            float x = DsContentX;
            float y = DrawPageTitle("物品标记", "按类别管理物品标记、刷新规则与显示样式", "box.png", false);
            float bottom = _window.y + H - U(22f);
            float gridH = Mathf.Max(U(320f), bottom - y);
            float leftW = U(310f);
            float gap = U(16f);

            DrawItemPreviewCard(new Rect(x, y, leftW, gridH), on, config);
            DrawItemControlCard(new Rect(x + leftW + gap, y, DsContentW - leftW - gap, gridH), on, config);
        }

        // ------------------------------------------------------------------ 左栏：预览与快速开关

        private static void DrawItemPreviewCard(Rect rect, bool on, ItemPageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float pad = U(14f);
            float ix = rect.x + pad;
            float iw = rect.width - pad * 2f;
            float captionH = U(20f);
            float rowH = U(28f);
            float stageH = Mathf.Max(U(140f), rect.height - pad * 2f - captionH - rowH * 4f - U(8f));

            var stage = new Rect(ix, rect.y + pad, iw, stageH);
            DsSq(stage.x - U(1f), stage.y - U(1f), stage.width + U(2f), stage.height + U(2f), 13f, Divider, NCard);
            DrawItemPreview(stage);

            float capY = stage.yMax + U(2f);
            DsLabel(ix, capY, iw * 0.55f, captionH, "实时预览", 9f, TextSecondary);
            DsLabel(ix, capY, iw, captionH, "任务物品示例", 9f, TextFaint, false, TextAnchor.MiddleRight);

            float ry = stage.yMax + captionH + U(8f);

            // 1) 启用物品标记（模块热键 + 开关）
            DsLabel(ix, ry, iw - U(52f), rowH, "启用物品标记", 10f, TextPrimary);
            var swRect = new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f));
            string toggleKey = EnemyPageConfig.KeyLabel(config.ItemHotkey);
            float toggleKw = Mathf.Max(U(34f), DsMeasure(toggleKey, 10f, true).x + U(14f));
            var toggleKeyRect = new Rect(swRect.x - U(8f) - toggleKw, ry + (rowH - U(24f)) * 0.5f, toggleKw, U(24f));
            if (DsKeycapButton(toggleKeyRect, "itemHotkey", toggleKey, _closing))
            {
                _capturingKeyId = "itemHotkey";
            }

            if (DsSwitch("itemEnabled", swRect, on, _closing))
            {
                bool old = on;
                RecordUndo(() => Settings.QuestItemMarkers.Value = old);
                Settings.QuestItemMarkers.Value = !old;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 2) 遮挡剔除
            DsLabel(ix, ry, iw - U(52f), rowH, "遮挡剔除", 10f, TextPrimary);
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
            Dropdown(new Rect(ix + iw - U(84f), ry + (rowH - U(24f)) * 0.5f, U(84f), U(24f)),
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
            DsLabel(ix, ry, iw - U(52f), rowH, "精确标记", 10f, TextPrimary);
            if (DsSwitch("itemPrecise", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool old = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = old);
                Settings.ShowMarkerPoint.Value = !old;
            }
        }

        // ------------------------------------------------------------------ 右栏：三标签页

        private static void DrawItemControlCard(Rect rect, bool on, ItemPageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float tabsH = U(42f);
            _itemTabIndex = Mathf.Clamp(_itemTabIndex, 0, 2);

            string[] catKeys = ItemPageConfig.CategoryKeys;
            int enabledCats = 0;
            for (int i = 0; i < catKeys.Length; i++)
            {
                if (ItemPageConfig.IsCategoryAvailable(catKeys[i]) && config.GetCategory(catKeys[i]).Visible)
                {
                    enabledCats++;
                }
            }

            string advSummary = "样式 " + EnemyPageConfig.NormalizeMarkerStyle(config.MarkerStyle) + " · 类别 " +
                                enabledCats + "/" + catKeys.Length + " 开启";
            DrawMarkerTabs(rect, tabsH, MarkerTabs, _itemTabIndex, i => _itemTabIndex = i, advSummary);

            float ix = rect.x + U(16f);
            float iw = rect.width - U(32f);
            float top = rect.y + tabsH + U(12f);
            float bottom = rect.yMax - U(12f);

            if (_itemTabIndex == 1)
            {
                DrawItemRefreshTab(ix, top, iw, bottom, on, config);
            }
            else if (_itemTabIndex == 2)
            {
                DrawItemAdvancedTab(ix, top, iw, bottom, on, config);
            }
            else
            {
                DrawItemGeneralTab(ix, top, iw, bottom, on, config);
            }
        }

        /// <summary>常规：6 个类别的分段切换 + 当前类别详情 + 自定义物品配置入口。</summary>
        private static void DrawItemGeneralTab(float ix, float y, float iw, float bottom, bool on, ItemPageConfig config)
        {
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

            // 「任务需求物品」专属：任务管理入口（按支线任务启用 / 禁用需求物品标记）
            if (key == "SideRequiredItem")
            {
                float manageH = U(46f);
                var manage = new Rect(ix, y, iw, manageH);
                DsSq(manage, 12f, Divider, NCard);
                DsSq(manage.x + di, manage.y + di, manage.width - di * 2f, manage.height - di * 2f, 11f, Surface2, NCard);
                var mIcon = new Rect(manage.x + U(12f), manage.y + (manageH - U(30f)) * 0.5f, U(30f), U(30f));
                DsIconBadge(mIcon, "flag.png", Surface3, TextSecondary, 9f, NControl, 0.50f);
                DsLabel(manage.x + U(50f), manage.center.y - U(17f), iw - U(140f), U(18f), "任务管理", 11.5f,
                    TextPrimary, true);
                DsLabel(manage.x + U(50f), manage.center.y + U(1f), iw - U(140f), U(16f), "按支线任务启用 / 禁用需求物品标记",
                    9.5f, TextSecondary, false, TextAnchor.MiddleLeft, false, true);
                var gotoManage = new Rect(manage.xMax - U(12f) - U(72f), manage.center.y - U(14f), U(72f), U(28f));
                if (DsButton(gotoManage, "管理", false, _closing || _inputBlocked, null, 9f))
                {
                    OpenRequiredQuestManager();
                }

                y += manageH + U(10f);
            }

            // 自定义物品配置入口
            float customH = U(48f);
            var custom = new Rect(ix, y, iw, customH);
            DsSq(custom, 12f, Divider, NCard);
            DsSq(custom.x + di, custom.y + di, custom.width - di * 2f, custom.height - di * 2f, 11f, Surface2, NCard);
            var cIcon = new Rect(custom.x + U(12f), custom.y + (customH - U(30f)) * 0.5f, U(30f), U(30f));
            DsIconBadge(cIcon, "box.png", Surface3, TextSecondary, 9f, NControl, 0.50f);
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
            if (y < bottom - U(4f))
            {
                DsLabel(ix, y, iw, U(18f), "类别颜色与开关会立即作用于战场标记；自定义物品可单独添加单个物品。",
                    9.5f, TextSecondary);
            }
        }

        /// <summary>高级：标记样式与说明。</summary>
        private static void DrawItemAdvancedTab(float ix, float y, float iw, float bottom, bool on, ItemPageConfig config)
        {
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
            DsLine(ix, ix + iw, y + styleH - U(1f), Divider);
            y += styleH + U(10f);

            DsLabel(ix, y, iw, U(18f), "标记样式对全部物品类别与自定义物品生效。", 9.5f, TextSecondary);
            DsLabel(ix, y + U(20f), iw, U(18f), "遮挡剔除、标记距离与精确标记位于左侧预览栏。", 9.5f, TextFaint);
            _ = bottom;
        }

        /// <summary>刷新：策略 / 周期 / 渐隐 / 强制刷新热键 / 刷新追踪（与敌人、地点页一致）。</summary>
        private static void DrawItemRefreshTab(float ix, float top, float iw, float bottom, bool on,
            ItemPageConfig config)
        {
            float rowH = U(32f);
            float y = top;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodEnabled = on && mode == "周期";

            // 刷新策略
            EnemyRowLabel(ix, y, iw, "刷新策略", on, rowH);
            Dropdown(new Rect(ix + iw - U(110f), y + U(3f), U(110f), U(26f)), "itemRefreshMode", mode,
                EnemyPageConfig.RefreshModes,
                v =>
                {
                    string oldMode = config.RefreshMode;
                    string oldFade = config.Fade;
                    RecordUndo(() =>
                    {
                        config.RefreshMode = oldMode;
                        config.Fade = oldFade;
                        config.Save();
                        _itemPreviewKey = null;
                    });
                    config.RefreshMode = EnemyPageConfig.NormalizeMode(v);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                    _itemPreviewKey = null;
                },
                null, on && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 刷新周期
            EnemyRowLabel(ix, y, iw, "刷新周期（秒）", periodEnabled, rowH);
            DsPeriodInput(new Rect(ix + iw - U(76f), y + U(4f), U(76f), U(24f)), "cas_item_refresh_seconds",
                _itemRefreshBuffer, config.RefreshSeconds, periodEnabled, v => _itemRefreshBuffer = v,
                v =>
                {
                    config.RefreshSeconds = Mathf.Clamp(v, 1f, 100f);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                    _itemPreviewKey = null;
                });
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 渐隐
            EnemyRowLabel(ix, y, iw, "渐隐", periodEnabled, rowH);
            float currentPeriod = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            Dropdown(new Rect(ix + iw - U(110f), y + U(3f), U(110f), U(26f)), "itemFade",
                EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod), EnemyPageConfig.FadeOptions,
                v =>
                {
                    string oldFade = config.Fade;
                    RecordUndo(() =>
                    {
                        config.Fade = oldFade;
                        config.Save();
                        _itemPreviewKey = null;
                    });
                    config.Fade = EnemyPageConfig.NormalizeFade(v, config.RefreshSeconds);
                    config.Save();
                    _itemPreviewKey = null;
                },
                option => !(option == "短周期" && currentPeriod <= 5f),
                periodEnabled && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 强制刷新热键
            bool refreshKeyEnabled = on && mode != "始终";
            EnemyRowLabel(ix, y, iw, "强制刷新热键", refreshKeyEnabled, rowH);
            string refreshKey = EnemyPageConfig.KeyLabel(config.RefreshHotkey);
            float kw = Mathf.Max(U(34f), DsMeasure(refreshKey, 10f, true).x + U(14f));
            if (DsKeycapButton(new Rect(ix + iw - kw, y + U(3f), kw, U(26f)), "itemRefresh", refreshKey,
                    !refreshKeyEnabled || _closing))
            {
                _capturingKeyId = "itemRefresh";
            }

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 启用刷新追踪
            EnemyRowLabel(ix, y, iw, "启用刷新追踪", on, rowH);
            if (DsSwitch("itemTrackRefresh", new Rect(ix + iw - U(40f), y + U(5f), U(40f), U(22f)),
                    config.TrackRefresh, !on || _closing))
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

            y += rowH + U(8f);
            DsLabel(ix, y, iw, U(32f),
                mode == "周期"
                    ? "周期模式按「刷新周期」刷新标记，并在「渐隐」时长内淡出。"
                    : mode == "从不"
                        ? "从不模式不会自动刷新；可配置强制刷新热键手动刷新。"
                        : "始终模式持续显示标记；周期与渐隐设置仅在周期模式生效。",
                9.5f, TextSecondary, false, TextAnchor.UpperLeft);
            _ = bottom;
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
            float stackPx = U(DemoMarkerStack(demoScale));
            float scale = _scale * demoScale;
            float sx = rect.center.x;
            float sy = rect.y + (rect.height + stackPx) * 0.5f - U(2f);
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
