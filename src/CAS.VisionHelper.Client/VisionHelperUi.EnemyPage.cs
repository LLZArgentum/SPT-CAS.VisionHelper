using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 敌人 / 队友标记页（A · 精密控制台）：
    ///   左栏：实时预览 + 总开关 / 遮挡 / 距离 / 精确标记摘要；
    ///   右栏：常规（刷新策略 + 搜索/全选/清空的 14 阵营矩阵，标记与尸体开关合并）、刷新、高级。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private static int _enemyTabIndex;
        private static string _enemyPresetFilter = string.Empty;

        private static void DrawEnemyPage()
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            bool on = Settings.EnemyMarkersEnabled != null && Settings.EnemyMarkersEnabled.Value;
            string hotkey = EnemyPageConfig.KeyLabel(config.EnemyHotkey);

            DrawTopBar("画面标记", "敌人/队友标记", on ? "已启用" : "已停用", on, "enemy", hotkey);

            float x = DsContentX;
            float y = DrawPageTitle("敌人/队友标记", "标记规则、阵营预设与显示样式", "person.png", false);
            float bottom = _window.y + H - U(22f);
            float gridH = Mathf.Max(U(320f), bottom - y);
            float leftW = U(310f);
            float gap = U(16f);

            DrawEnemyPreviewCard(new Rect(x, y, leftW, gridH), on, config);
            DrawEnemyControlCard(new Rect(x + leftW + gap, y, DsContentW - leftW - gap, gridH), on, config);
        }

        // ------------------------------------------------------------------ 左栏：预览与快速开关

        private static void DrawEnemyPreviewCard(Rect rect, bool on, EnemyPageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float pad = U(14f);
            float ix = rect.x + pad;
            float iw = rect.width - pad * 2f;
            float rowH = U(30f);
            float captionH = U(20f);
            float stageH = Mathf.Max(U(140f), rect.height - pad * 2f - captionH - rowH * 4f - U(10f));

            var stage = new Rect(ix, rect.y + pad, iw, stageH);
            DsSq(stage.x - U(1f), stage.y - U(1f), stage.width + U(2f), stage.height + U(2f), 13f, Divider, NCard);
            DrawScenePreview(stage, on);

            float capY = stage.yMax + U(4f);
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            DsLabel(ix, capY, iw * 0.45f, captionH, "实时预览", 9f, TextSecondary);
            DsLabel(ix, capY, iw, captionH,
                "刷新：" + mode + " · 遮挡剔除：" + (!Settings.IgnoreOcclusion.Value ? "开" : "关"), 9f,
                TextFaint, false, TextAnchor.MiddleRight);

            float ry = rect.y + pad + stageH + captionH + U(8f);

            // 1) 启用敌人/队友标记
            DsLabel(ix, ry, iw - U(52f), rowH, "启用敌人/队友标记", 10f, TextPrimary);
            if (DsSwitch("enemyEnabled", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    on, _closing))
            {
                bool old = on;
                RecordUndo(() => Settings.EnemyMarkersEnabled.Value = old);
                Settings.EnemyMarkersEnabled.Value = !old;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 2) 遮挡剔除
            DsLabel(ix, ry, iw - U(52f), rowH, "遮挡剔除", 10f, TextPrimary);
            bool culling = !Settings.IgnoreOcclusion.Value;
            if (DsSwitch("occlusion", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    culling, !on || _closing))
            {
                bool oldIgnore = Settings.IgnoreOcclusion.Value;
                RecordUndo(() => Settings.IgnoreOcclusion.Value = oldIgnore);
                Settings.IgnoreOcclusion.Value = !oldIgnore;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 3) 标记距离（与地点页共用 Settings.MaxDistance）
            DsLabel(ix, ry, U(120f), rowH, "标记距离", 10f, TextPrimary);
            float current = Settings.MaxDistance != null ? Settings.MaxDistance.Value : 400f;
            string distLabel = Mathf.RoundToInt(current).ToString();
            Dropdown(new Rect(ix + iw - U(84f), ry + (rowH - U(24f)) * 0.5f, U(84f), U(24f)),
                "enemyDistance", distLabel, DistanceOptions,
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
            if (DsSwitch("precise", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool old = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = old);
                Settings.ShowMarkerPoint.Value = !old;
            }
        }

        // ------------------------------------------------------------------ 右栏：分区控制

        private static void DrawEnemyControlCard(Rect rect, bool on, EnemyPageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float tabsH = U(42f);
            string[] tabs = { "常规", "刷新", "高级" };
            float tx = rect.x + U(12f);
            float cy = rect.y + tabsH * 0.5f;
            for (int i = 0; i < tabs.Length; i++)
            {
                float tw = U(58f);
                var tabRect = new Rect(tx + i * (tw + U(4f)), cy - U(14f), tw, U(28f));
                bool active = _enemyTabIndex == i;
                bool hover = tabRect.Contains(Event.current.mousePosition);
                if (active)
                {
                    DsSq(tabRect, 8f, AccentSoft, NControl);
                }
                else if (hover)
                {
                    DsSq(tabRect, 8f, HoverBg, NControl);
                }

                DsLabel(tabRect, tabs[i], 10f, active ? Accent : (hover ? TextPrimary : TextSecondary), true,
                    TextAnchor.MiddleCenter);
                if (!_closing && GUI.Button(tabRect, GUIContent.none, GUIStyle.none))
                {
                    _enemyTabIndex = i;
                }
            }

            // 高级页折叠后的状态摘要（切到其他页时仍可一眼看到）
            string advSummary = "尸体 " + (config.ShowCorpses ? "开" : "关") + " · 样式 " +
                                EnemyPageConfig.NormalizeMarkerStyle(config.MarkerStyle);
            DsLabel(rect.x + U(12f), cy - U(10f), rect.width - U(24f), U(20f), advSummary, 9f,
                _enemyTabIndex == 2 ? TextSecondary : TextFaint, false, TextAnchor.MiddleRight);

            DsLine(rect.x, rect.xMax, rect.y + tabsH, Divider);

            float ix = rect.x + U(16f);
            float iw = rect.width - U(32f);
            float top = rect.y + tabsH + U(10f);
            float bottom = rect.yMax - U(12f);

            if (_enemyTabIndex == 1)
            {
                DrawEnemyRefreshTab(ix, top, iw, bottom, on, config);
            }
            else if (_enemyTabIndex == 2)
            {
                DrawEnemyAdvancedTab(ix, top, iw, bottom, on, config);
            }
            else
            {
                DrawEnemyGeneralTab(ix, top, iw, bottom, on, config);
            }
        }

        private static bool EnemyRowLabel(float ix, float y, float iw, string label, bool enabled, float rowH)
        {
            DsLabel(ix, y, iw - U(110f), rowH, label, 10.5f, enabled ? TextPrimary : TextFaint);
            return true;
        }

        private static void DrawEnemyGeneralTab(float ix, float top, float iw, float bottom, bool on,
            EnemyPageConfig config)
        {
            float rowH = U(28f);
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodDisabled = !on || mode == "始终";
            float y = top;

            // 刷新策略
            EnemyRowLabel(ix, y, iw, "刷新策略", on, rowH);
            Dropdown(new Rect(ix + iw - U(92f), y + U(2f), U(92f), U(24f)), "enemyRefreshMode", mode,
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
                        _previewKey = null;
                    });
                    config.RefreshMode = EnemyPageConfig.NormalizeMode(v);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                    _previewKey = null;
                },
                null, on && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 强制刷新热键
            EnemyRowLabel(ix, y, iw, "强制刷新热键", !periodDisabled, rowH);
            string refreshKey = EnemyPageConfig.KeyLabel(config.RefreshHotkey);
            float kw = Mathf.Max(U(34f), DsMeasure(refreshKey, 10f, true, true).x + U(14f));
            if (DsKeycapButton(new Rect(ix + iw - kw, y + U(1f), kw, U(26f)), "refresh", refreshKey,
                    periodDisabled || _closing))
            {
                _capturingKeyId = "refresh";
            }

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 启用刷新追踪
            EnemyRowLabel(ix, y, iw, "启用刷新追踪", on, rowH);
            if (DsSwitch("enemyTrackRefresh", new Rect(ix + iw - U(40f), y + U(3f), U(40f), U(22f)),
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

            y += rowH + U(4f);
            DrawEnemyPresetMatrix(ix, y, iw, bottom, on, config);
        }

        private static void DrawEnemyPresetMatrix(float ix, float headY, float iw, float bottom, bool on,
            EnemyPageConfig config)
        {
            string[] keys = EnemyPageConfig.PresetFactionKeys;
            int visibleCount = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                EnemyPageConfig.FactionPreset p = config.GetFaction(keys[i]);
                if (p != null && p.Visible)
                {
                    visibleCount++;
                }
            }

            float headH = U(24f);
            float cy = headY + headH * 0.5f;
            DsLabel(ix, headY, U(56f), headH, "阵营预设", 11f, TextPrimary, true);
            DsLabel(ix + U(56f), headY, U(74f), headH, visibleCount + " / " + keys.Length + " 已开启", 9f,
                TextSecondary);

            // 右到左：清空、全选、搜索框
            float btnW = U(38f);
            float btnH = U(22f);
            var clearRect = new Rect(ix + iw - btnW, cy - btnH * 0.5f, btnW, btnH);
            var allRect = new Rect(clearRect.x - U(4f) - btnW, cy - btnH * 0.5f, btnW, btnH);
            if (DsMiniButton(clearRect, "清空", false, _closing || _inputBlocked))
            {
                SetAllEnemyPresetsVisible(false);
            }

            if (DsMiniButton(allRect, "全选", false, _closing || _inputBlocked))
            {
                SetAllEnemyPresetsVisible(true);
            }

            float searchX = ix + U(132f);
            float searchW = Mathf.Max(U(80f), allRect.x - U(6f) - searchX);
            var searchRect = new Rect(searchX, cy - U(11f), searchW, U(22f));
            string typed = DsSearchField(searchRect, "cas_enemy_preset_search", _enemyPresetFilter, "搜索阵营");
            if (!string.Equals(typed, _enemyPresetFilter, StringComparison.Ordinal))
            {
                _enemyPresetFilter = typed;
            }

            // 2 列 × 7 行矩阵
            float gridTop = headY + headH + U(4f);
            float colGap = U(6f);
            float rowH = U(26f);
            float rowGap = U(2f);
            float colW = (iw - colGap) * 0.5f;

            var shown = new List<string>(keys.Length);
            string filter = (_enemyPresetFilter ?? string.Empty).Trim();
            for (int i = 0; i < keys.Length; i++)
            {
                if (filter.Length == 0)
                {
                    shown.Add(keys[i]);
                    continue;
                }

                string name = EnemyPageConfig.PresetFactionName(keys[i]);
                if ((name != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    || keys[i].IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    shown.Add(keys[i]);
                }
            }

            if (shown.Count == 0)
            {
                DsLabel(ix, gridTop + U(8f), iw, U(20f), "没有匹配的阵营", 10f, TextSecondary, false,
                    TextAnchor.MiddleCenter);
                return;
            }

            float swatchW = U(10f);
            float swW = U(20f);
            float swH = U(12f);
            float iconW = U(10f);
            float tinyGap = U(3f);
            float markW = swW + tinyGap + iconW;
            float corpseW = swW + tinyGap + iconW;
            float controlsW = markW + U(6f) + corpseW;

            for (int i = 0; i < shown.Count; i++)
            {
                string key = shown[i];
                EnemyPageConfig.FactionPreset preset = config.GetFaction(key);
                int col = i % 2;
                int row = i / 2;
                float rx = ix + col * (colW + colGap);
                float ry = gridTop + row * (rowH + rowGap);
                if (ry + rowH > bottom + U(2f))
                {
                    break;
                }

                DsSq(rx, ry, colW, rowH, 8f, Surface2, NControl);

                Color swatchColor = EnemyPageConfig.ColorForKey(key,
                    Settings.ColorOf(EnemyPageConfig.KindOfKey(key)));
                var swatch = new Rect(rx + U(8f), ry + (rowH - swatchW) * 0.5f, swatchW, swatchW);
                DsSq(swatch, 3f, swatchColor, NSwatch);
                var swatchHit = new Rect(rx + U(2f), ry + U(2f), U(22f), rowH - U(4f));
                bool swatchHover = swatchHit.Contains(Event.current.mousePosition);
                if (swatchHover)
                {
                    DsSq(swatchHit, 6f, HoverBg, NControl);
                    DsSq(swatch, 3f, swatchColor, NSwatch);
                }

                if (!_closing && !_inputBlocked && GUI.Button(swatchHit, GUIContent.none, GUIStyle.none))
                {
                    OpenColorModal(key);
                }

                float nameX = rx + U(24f);
                float nameW = colW - U(24f) - controlsW - U(14f);
                DsLabel(nameX, ry, nameW, rowH, EnemyPageConfig.PresetFactionName(key), 9.5f, TextPrimary,
                    false, TextAnchor.MiddleLeft, false, true);

                float cxRight = rx + colW - U(7f);
                float controlsLeft = cxRight - controlsW;
                float swCy = ry + (rowH - swH) * 0.5f;
                float iconCy = ry + (rowH - iconW) * 0.5f;

                // 标记开关（左：方块图标 + 迷你开关）
                var markSw = new Rect(controlsLeft + iconW + tinyGap, swCy, swW, swH);
                DsIcon(controlsLeft, iconCy, iconW, "io.png", preset.Visible ? TextSecondary : TextFaint);

                // 尸体开关（右：骷髅图标 + 迷你开关）
                float corpseIconX = controlsLeft + markW + U(6f);
                var corpseSw = new Rect(corpseIconX + iconW + tinyGap, swCy, swW, swH);
                DsIcon(corpseIconX, iconCy, iconW, "skull.png",
                    preset.CorpseVisible ? TextSecondary : TextFaint);
                if (DsMiniSwitch(corpseSw, preset.CorpseVisible, _closing || _inputBlocked))
                {
                    bool old = preset.CorpseVisible;
                    RecordUndo(() =>
                    {
                        preset.CorpseVisible = old;
                        config.Save();
                    });
                    preset.CorpseVisible = !old;
                    config.Save();
                }
                if (DsMiniSwitch(markSw, preset.Visible, _closing || _inputBlocked))
                {
                    bool old = preset.Visible;
                    RecordUndo(() =>
                    {
                        preset.Visible = old;
                        config.Save();
                    });
                    preset.Visible = !old;
                    config.Save();
                }
            }

            if (!on && _enemyTabIndex == 0)
            {
                // 总开关关闭时仅提示，预设仍可配置（与旧版一致：配置不被禁用）
            }
        }

        private static void SetAllEnemyPresetsVisible(bool visible)
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            string[] keys = EnemyPageConfig.PresetFactionKeys;
            var snapshot = new List<KeyValuePair<string, bool>>(keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                EnemyPageConfig.FactionPreset preset = config.GetFaction(keys[i]);
                snapshot.Add(new KeyValuePair<string, bool>(keys[i], preset.Visible));
            }

            RecordUndo(() =>
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    EnemyPageConfig.FactionPreset preset = config.GetFaction(snapshot[i].Key);
                    preset.Visible = snapshot[i].Value;
                }

                config.Save();
            });

            for (int i = 0; i < keys.Length; i++)
            {
                config.GetFaction(keys[i]).Visible = visible;
            }

            config.Save();
        }

        private static void DrawEnemyRefreshTab(float ix, float top, float iw, float bottom, bool on,
            EnemyPageConfig config)
        {
            float rowH = U(32f);
            float y = top;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodEnabled = on && mode == "周期";

            // 刷新策略
            EnemyRowLabel(ix, y, iw, "刷新策略", on, rowH);
            Dropdown(new Rect(ix + iw - U(110f), y + U(3f), U(110f), U(26f)), "enemyRefreshMode", mode,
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
                        _previewKey = null;
                    });
                    config.RefreshMode = EnemyPageConfig.NormalizeMode(v);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                    _previewKey = null;
                },
                null, on && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 刷新周期
            EnemyRowLabel(ix, y, iw, "刷新周期（秒）", periodEnabled, rowH);
            NumberInput(new Rect(ix + iw - U(76f), y + U(4f), U(76f), U(24f)), config,
                periodEnabled && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 渐隐
            EnemyRowLabel(ix, y, iw, "渐隐", periodEnabled, rowH);
            float currentPeriod = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            Dropdown(new Rect(ix + iw - U(110f), y + U(3f), U(110f), U(26f)), "enemyFade",
                EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod), EnemyPageConfig.FadeOptions,
                v =>
                {
                    string oldFade = config.Fade;
                    RecordUndo(() =>
                    {
                        config.Fade = oldFade;
                        config.Save();
                        _previewKey = null;
                    });
                    config.Fade = EnemyPageConfig.NormalizeFade(v, config.RefreshSeconds);
                    config.Save();
                    _previewKey = null;
                },
                option => !(option == "短周期" && currentPeriod <= 5f),
                periodEnabled && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 强制刷新热键
            bool refreshKeyEnabled = on && mode != "始终";
            EnemyRowLabel(ix, y, iw, "强制刷新热键", refreshKeyEnabled, rowH);
            string refreshKey = EnemyPageConfig.KeyLabel(config.RefreshHotkey);
            float kw = Mathf.Max(U(34f), DsMeasure(refreshKey, 10f, true, true).x + U(14f));
            if (DsKeycapButton(new Rect(ix + iw - kw, y + U(3f), kw, U(26f)), "refresh", refreshKey,
                    !refreshKeyEnabled || _closing))
            {
                _capturingKeyId = "refresh";
            }

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 启用刷新追踪
            EnemyRowLabel(ix, y, iw, "启用刷新追踪", on, rowH);
            if (DsSwitch("enemyTrackRefresh", new Rect(ix + iw - U(40f), y + U(5f), U(40f), U(22f)),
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

        private static void DrawEnemyAdvancedTab(float ix, float top, float iw, float bottom, bool on,
            EnemyPageConfig config)
        {
            float rowH = U(34f);
            float y = top;

            EnemyRowLabel(ix, y, iw, "显示目标尸体", on, rowH);
            if (DsSwitch("enemyShowCorpses", new Rect(ix + iw - U(40f), y + U(6f), U(40f), U(22f)),
                    config.ShowCorpses, _closing))
            {
                bool old = config.ShowCorpses;
                RecordUndo(() =>
                {
                    config.ShowCorpses = old;
                    config.Save();
                });
                config.ShowCorpses = !old;
                config.Save();
            }

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            EnemyRowLabel(ix, y, iw, "标记样式", on, rowH);
            string style = EnemyPageConfig.NormalizeMarkerStyle(config.MarkerStyle);
            Dropdown(new Rect(ix + iw - U(110f), y + U(4f), U(110f), U(26f)), "enemyMarkerStyle", style,
                EnemyPageConfig.MarkerStyles,
                v => ApplyEnemyMarkerStyle(v, config),
                null, on && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            DsLabel(ix, y + U(4f), iw, U(18f), "遮挡剔除、标记距离与精确标记位于左侧预览栏。", 9.5f,
                TextSecondary);
            DsLabel(ix, y + U(24f), iw, U(18f), "阵营行右侧两个小开关依次为：标记显示（方块）与尸体显示（骷髅）。",
                9.5f, TextFaint);
        }

        private static void ApplyEnemyMarkerStyle(string value, EnemyPageConfig config)
        {
            string oldStyle = config.MarkerStyle;
            RecordUndo(() =>
            {
                config.MarkerStyle = oldStyle;
                config.Save();
            });
            config.MarkerStyle = EnemyPageConfig.NormalizeMarkerStyle(value);
            config.Save();
        }
    }
}
