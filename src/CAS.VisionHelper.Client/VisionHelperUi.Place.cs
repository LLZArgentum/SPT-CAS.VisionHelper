using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "地点标记"页：任务地点 / 撤离点 / 转移点 / 路径点。
    /// 布局沿用敌人页（预览 + 可滚动内容区）。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private static TargetInfo[] _placePreview;

        private static readonly string[] PlaceDistanceOptions =
        {
            "100", "200", "300", "400", "600", "800", "1000"
        };

        private static readonly string[] PlacePeriodOptions =
        {
            "1", "2", "3", "4", "5", "6", "8", "10", "15", "20", "30", "60"
        };

        private static int _placeTabIndex;
        private static string _placeRefreshBuffer;

        private static void DrawPlacePage()
        {
            PlacePageConfig config = PlacePageConfig.Current;
            bool on = Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value;

            // 顶栏右侧只保留启用状态胶囊（键帽移到左栏"应用地点标记"行）
            DrawTopBar("画面标记", "地点标记", on ? "已启用" : "已停用", on);

            float x = DsContentX;
            float y = DrawPageTitle("地点标记", "任务地点、撤离点、转移点与临时路径点", "flag.png", false);
            float bottom = _window.y + H - U(22f);
            float gridH = Mathf.Max(U(320f), bottom - y);
            float leftW = U(310f);
            float gap = U(16f);

            DrawPlaceLeftCard(new Rect(x, y, leftW, gridH), on, config);
            DrawPlaceRightCard(new Rect(x + leftW + gap, y, DsContentW - leftW - gap, gridH), on, config);
        }

        // ------------------------------------------------------------------ 左栏：预览与快速开关

        private static void DrawPlaceLeftCard(Rect rect, bool on, PlacePageConfig config)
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
            DrawPlacePreview(stage);

            float capY = stage.yMax + U(2f);
            DsLabel(ix, capY, iw * 0.5f, captionH, "实时预览", 9f, TextSecondary);
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            DsLabel(ix, capY, iw, captionH, "刷新：" + mode + " · 遮挡剔除：" +
                (Settings.QuestLocationIgnoreOcclusion == null || !Settings.QuestLocationIgnoreOcclusion.Value ? "开" : "关"),
                9f, TextFaint, false, TextAnchor.MiddleRight);

            float ry = stage.yMax + captionH + U(8f);

            // 1) 应用地点标记（模块热键 + 开关）
            DsLabel(ix, ry, iw - U(52f), rowH, "应用地点标记", 10f, TextPrimary);
            var swRect = new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f));
            string toggleKey = EnemyPageConfig.KeyLabel(config.Hotkey);
            float toggleKw = Mathf.Max(U(34f), DsMeasure(toggleKey, 10f, true).x + U(14f));
            var toggleKeyRect = new Rect(swRect.x - U(8f) - toggleKw, ry + (rowH - U(24f)) * 0.5f, toggleKw, U(24f));
            if (DsKeycapButton(toggleKeyRect, "place", toggleKey, _closing))
            {
                _capturingKeyId = "place";
            }

            if (DsSwitch("placeEnabled", swRect, on, _closing))
            {
                bool old = on;
                RecordUndo(() => Settings.LocationMarkersEnabled.Value = old);
                Settings.LocationMarkersEnabled.Value = !old;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 2) 遮挡剔除
            DsLabel(ix, ry, iw - U(52f), rowH, "遮挡剔除", 10f, TextPrimary);
            bool cull = Settings.QuestLocationIgnoreOcclusion == null || !Settings.QuestLocationIgnoreOcclusion.Value;
            if (DsSwitch("placeOcclusion", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f),
                    U(22f)), cull, !on || _closing))
            {
                bool oldValue = Settings.QuestLocationIgnoreOcclusion.Value;
                RecordUndo(() => Settings.QuestLocationIgnoreOcclusion.Value = oldValue);
                Settings.QuestLocationIgnoreOcclusion.Value = !oldValue;
            }

            ry += rowH;
            DsLine(ix, ix + iw, ry - U(1f), Divider);

            // 3) 标记距离（全局 Settings.MaxDistance）
            DsLabel(ix, ry, U(90f), rowH, "标记距离", 10f, TextPrimary);
            float current = Settings.MaxDistance != null ? Settings.MaxDistance.Value : 400f;
            Dropdown(new Rect(ix + iw - U(84f), ry + (rowH - U(24f)) * 0.5f, U(84f), U(24f)), "placeDistance",
                Mathf.RoundToInt(current).ToString(), PlaceDistanceOptions,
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
            if (DsSwitch("placePrecise", new Rect(ix + iw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f), U(22f)),
                    Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool oldValue = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = oldValue);
                Settings.ShowMarkerPoint.Value = !oldValue;
            }
        }

        // ------------------------------------------------------------------ 右栏：三标签页

        private static void DrawPlaceRightCard(Rect rect, bool on, PlacePageConfig config)
        {
            DsCard(rect, 16f, PanelBg, Divider, NCard);
            float tabsH = U(42f);
            _placeTabIndex = Mathf.Clamp(_placeTabIndex, 0, 2);
            string advSummary = "路径点 锁定 · 临时路径点 " + (config.TempWaypointEnabled ? "开" : "关");
            DrawMarkerTabs(rect, tabsH, MarkerTabs, _placeTabIndex, i => _placeTabIndex = i, advSummary);

            float ix = rect.x + U(16f);
            float iw = rect.width - U(32f);
            float top = rect.y + tabsH + U(12f);
            float bottom = rect.yMax - U(12f);

            if (_placeTabIndex == 1)
            {
                DrawPlaceRefreshTab(ix, top, iw, bottom, on, config);
            }
            else if (_placeTabIndex == 2)
            {
                DrawPlaceAdvancedTab(ix, top, iw, bottom, on, config);
            }
            else
            {
                DrawPlaceGeneralTab(ix, top, iw, bottom, on, config);
            }
        }

        /// <summary>常规：任务地点 + 撤离点 / 转移点。</summary>
        private static void DrawPlaceGeneralTab(float ix, float y, float iw, float bottom, bool on, PlacePageConfig config)
        {
            y = DrawPlaceSectionHeader(ix, y, iw, "任务地点", "主线剧情与支线任务要求到达 / 行动的位置");
            y = DrawPlaceSimpleRow(ix, y, iw, "主线剧情任务地点", "标记主线剧情要求到达或行动的地点", on,
                config.StoryQuestEnabled, v =>
                {
                    bool old = config.StoryQuestEnabled;
                    RecordUndo(() =>
                    {
                        config.StoryQuestEnabled = old;
                        config.Save();
                    });
                    config.StoryQuestEnabled = v;
                    config.Save();
                }, config.StoryQuestColor, () => OpenColorModalFor("主线剧情任务地点颜色",
                    config.StoryQuestColor, () => config.StoryQuestColor, hex =>
                    {
                        config.StoryQuestColor = hex;
                        config.Save();
                    }));
            y = DrawPlaceSimpleRow(ix, y, iw, "支线任务地点", "标记支线任务要求到达或行动的地点", on,
                config.QuestEnabled, v =>
                {
                    bool old = config.QuestEnabled;
                    RecordUndo(() =>
                    {
                        config.QuestEnabled = old;
                        config.Save();
                    });
                    config.QuestEnabled = v;
                    config.Save();
                }, config.QuestColor, () => OpenColorModalFor("支线任务地点颜色", config.QuestColor,
                    () => config.QuestColor, hex =>
                    {
                        config.QuestColor = hex;
                        config.Save();
                    }));

            y += U(6f);
            y = DrawPlaceSectionHeader(ix, y, iw, "撤离点 / 转移点", "可用（A）与不可用（U）独立显示与配色");
            y = DrawPlaceDualRow(ix, y, iw, "撤离点", "分别控制可用 / 不可用撤离点的显示与配色", on,
                config.ExtractEnabled, v =>
                {
                    bool old = config.ExtractEnabled;
                    RecordUndo(() =>
                    {
                        config.ExtractEnabled = old;
                        config.Save();
                    });
                    config.ExtractEnabled = v;
                    config.Save();
                }, config.ExtractAvailableColor, () => OpenColorModalFor("撤离点可用色",
                    config.ExtractAvailableColor, () => config.ExtractAvailableColor, hex =>
                    {
                        config.ExtractAvailableColor = hex;
                        config.Save();
                    }),
                config.ExtractUnavailableEnabled, v =>
                {
                    bool old = config.ExtractUnavailableEnabled;
                    RecordUndo(() =>
                    {
                        config.ExtractUnavailableEnabled = old;
                        config.Save();
                    });
                    config.ExtractUnavailableEnabled = v;
                    config.Save();
                }, config.ExtractUnavailableColor, () => OpenColorModalFor("撤离点不可用色",
                    config.ExtractUnavailableColor, () => config.ExtractUnavailableColor, hex =>
                    {
                        config.ExtractUnavailableColor = hex;
                        config.Save();
                    }));
            y = DrawPlaceDualRow(ix, y, iw, "转移点", "分别控制可用 / 不可用转移点的显示与配色", on,
                config.TransitEnabled, v =>
                {
                    bool old = config.TransitEnabled;
                    RecordUndo(() =>
                    {
                        config.TransitEnabled = old;
                        config.Save();
                    });
                    config.TransitEnabled = v;
                    config.Save();
                }, config.TransitAvailableColor, () => OpenColorModalFor("转移点可用色",
                    config.TransitAvailableColor, () => config.TransitAvailableColor, hex =>
                    {
                        config.TransitAvailableColor = hex;
                        config.Save();
                    }),
                config.TransitUnavailableEnabled, v =>
                {
                    bool old = config.TransitUnavailableEnabled;
                    RecordUndo(() =>
                    {
                        config.TransitUnavailableEnabled = old;
                        config.Save();
                    });
                    config.TransitUnavailableEnabled = v;
                    config.Save();
                }, config.TransitUnavailableColor, () => OpenColorModalFor("转移点不可用色",
                    config.TransitUnavailableColor, () => config.TransitUnavailableColor, hex =>
                    {
                        config.TransitUnavailableColor = hex;
                        config.Save();
                    }));

            if (y < bottom - U(4f))
            {
                DsLabel(ix, y + U(8f), iw, U(18f), "各类别开关与颜色会立即作用于战场标记；点击色块可修改颜色。", 9f,
                    TextFaint);
            }
        }

        /// <summary>高级：路径点（普通路径点锁定；临时路径点开关 / 颜色 / 热键）。</summary>
        private static void DrawPlaceAdvancedTab(float ix, float y, float iw, float bottom, bool on, PlacePageConfig config)
        {
            y = DrawPlaceSectionHeader(ix, y, iw, "路径点", "普通路径点暂未开放；临时路径点只保留最新一个");
            y = DrawPlaceSimpleRow(ix, y, iw, "路径点", "路径点功能暂未开放（锁定关闭）", on,
                config.WaypointEnabled, null, config.WaypointColor, null, true);
            y = DrawPlaceTempRow(ix, y, iw, on, config);

            if (y < bottom - U(4f))
            {
                DsLabel(ix, y + U(6f), iw, U(18f), "锁定项会显示原因并保持关闭；临时路径点按热键在脚下记录 / 更新。", 9f,
                    TextFaint);
            }
        }

        private static void DrawPlaceRefreshTab(float ix, float top, float iw, float bottom, bool on,
            PlacePageConfig config)
        {
            float rowH = U(32f);
            float y = top;
            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodEnabled = on && mode == "周期";

            // 刷新策略
            EnemyRowLabel(ix, y, iw, "刷新策略", on, rowH);
            Dropdown(new Rect(ix + iw - U(110f), y + U(3f), U(110f), U(26f)), "placeRefreshMode", mode,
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
                    });
                    config.RefreshMode = EnemyPageConfig.NormalizeMode(v);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                },
                null, on && !_closing && !_inputBlocked);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 刷新周期
            EnemyRowLabel(ix, y, iw, "刷新周期（秒）", periodEnabled, rowH);
            DsPeriodInput(new Rect(ix + iw - U(76f), y + U(4f), U(76f), U(24f)), "cas_place_refresh_seconds",
                _placeRefreshBuffer, config.RefreshSeconds, periodEnabled, v => _placeRefreshBuffer = v,
                v =>
                {
                    config.RefreshSeconds = Mathf.Clamp(v, 1f, 100f);
                    config.Fade = EnemyPageConfig.NormalizeFade(config.Fade, config.RefreshSeconds);
                    config.Save();
                });
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 渐隐
            EnemyRowLabel(ix, y, iw, "渐隐", periodEnabled, rowH);
            float currentPeriod = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
            Dropdown(new Rect(ix + iw - U(110f), y + U(3f), U(110f), U(26f)), "placeFade",
                EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod), EnemyPageConfig.FadeOptions,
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
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 强制刷新热键
            bool refreshKeyEnabled = on && mode != "始终";
            EnemyRowLabel(ix, y, iw, "强制刷新热键", refreshKeyEnabled, rowH);
            string refreshKey = EnemyPageConfig.KeyLabel(config.RefreshHotkey);
            float kw = Mathf.Max(U(34f), DsMeasure(refreshKey, 10f, true).x + U(14f));
            if (DsKeycapButton(new Rect(ix + iw - kw, y + U(3f), kw, U(26f)), "placeRefresh", refreshKey,
                    !refreshKeyEnabled || _closing))
            {
                _capturingKeyId = "placeRefresh";
            }

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            y += rowH;

            // 启用刷新追踪
            EnemyRowLabel(ix, y, iw, "启用刷新追踪", on, rowH);
            if (DsSwitch("placeTrackRefresh", new Rect(ix + iw - U(40f), y + U(5f), U(40f), U(22f)),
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

        private static float DrawPlaceSectionHeader(float ix, float y, float iw, string title, string desc)
        {
            float h = U(24f);
            DsLabel(ix, y + U(2f), iw * 0.5f, U(18f), title, 11f, TextPrimary, true);
            DsLabel(ix, y + U(2f), iw, U(18f), desc, 9f, TextSecondary, false, TextAnchor.MiddleRight, false,
                true);
            DsLine(ix, ix + iw, y + h - U(1f), Divider);
            return y + h;
        }

        private static void DrawPlaceSwatch(Rect rect, string hex, bool enabled, Action onClick)
        {
            Color color;
            if (!EnemyPageConfig.TryParseHex(hex, out color))
            {
                color = TextFaint;
            }

            DsSq(rect, 6f, color, NSwatch, 15, enabled ? 1f : 0.45f);
            if (!enabled || onClick == null || _closing || _inputBlocked)
            {
                return;
            }

            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover)
            {
                DsSq(rect.x - U(2f), rect.y - U(2f), rect.width + U(4f), rect.height + U(4f), 8f, HoverBg,
                    NControl);
                DsSq(rect, 6f, color, NSwatch);
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                onClick();
            }
        }

        private static float DrawPlaceSimpleRow(float ix, float y, float iw, string title, string desc, bool on,
            bool value, Action<bool> setValue, string colorHex, Action openColor, bool locked = false)
        {
            float rowH = U(42f);
            DsLabel(ix, y + U(4f), iw - U(150f), U(18f), title, 10.5f, on ? TextPrimary : TextFaint);
            DsLabel(ix, y + U(21f), iw - U(150f), U(16f), desc, 9f, TextSecondary, false, TextAnchor.MiddleLeft,
                false, true);

            float right = ix + iw;
            var sw = new Rect(right - U(40f), y + (rowH - U(22f)) * 0.5f, U(40f), U(22f));
            if (locked)
            {
                DsSwitch("placeLocked_" + title, sw, false, true);
                DsLabel(sw.x - U(76f), y + (rowH - U(18f)) * 0.5f, U(66f), U(18f), "已锁定", 9f, TextFaint,
                    false, TextAnchor.MiddleRight);
            }
            else if (DsSwitch("placeType_" + title, sw, value, !on || _closing))
            {
                setValue(!value);
            }

            var swatch = new Rect(sw.x - U(10f) - U(18f), y + (rowH - U(18f)) * 0.5f, U(18f), U(18f));
            DrawPlaceSwatch(swatch, colorHex, on && !locked, openColor);
            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            return y + rowH;
        }

        private static float DrawPlaceDualRow(float ix, float y, float iw, string title, string desc, bool on,
            bool valueA, Action<bool> setA, string colorA, Action openA,
            bool valueU, Action<bool> setU, string colorU, Action openU)
        {
            float rowH = U(48f);
            DsLabel(ix, y + U(5f), iw - U(180f), U(18f), title, 10.5f, on ? TextPrimary : TextFaint);
            DsLabel(ix, y + U(23f), iw - U(180f), U(16f), desc, 9f, TextSecondary, false, TextAnchor.MiddleLeft,
                false, true);

            float cy = y + rowH * 0.5f;
            float right = ix + iw;
            // A 组（可用）在最右
            var swA = new Rect(right - U(40f), cy - U(11f), U(40f), U(22f));
            if (DsSwitch("placeA_" + title, swA, valueA, !on || _closing))
            {
                setA(!valueA);
            }

            var colorRectA = new Rect(swA.x - U(8f) - U(18f), cy - U(9f), U(18f), U(18f));
            DrawPlaceSwatch(colorRectA, colorA, on, openA);
            DsLabel(colorRectA.x - U(13f), cy - U(8f), U(10f), U(16f), "A", 8.5f, on ? TextSecondary : TextFaint,
                true, TextAnchor.MiddleCenter);

            // U 组（不可用）在 A 组左侧
            float ux = colorRectA.x - U(13f) - U(6f) - U(40f);
            var swU = new Rect(ux, cy - U(11f), U(40f), U(22f));
            if (DsSwitch("placeU_" + title, swU, valueU, !on || _closing))
            {
                setU(!valueU);
            }

            var colorRectU = new Rect(swU.x - U(8f) - U(18f), cy - U(9f), U(18f), U(18f));
            DrawPlaceSwatch(colorRectU, colorU, on, openU);
            DsLabel(colorRectU.x - U(13f), cy - U(8f), U(10f), U(16f), "U", 8.5f, on ? TextSecondary : TextFaint,
                true, TextAnchor.MiddleCenter);

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            return y + rowH;
        }

        private static float DrawPlaceTempRow(float ix, float y, float iw, bool on, PlacePageConfig config)
        {
            float rowH = U(42f);
            DsLabel(ix, y + U(4f), iw - U(220f), U(18f), "临时路径点", 10.5f, on ? TextPrimary : TextFaint);
            DsLabel(ix, y + U(21f), iw - U(220f), U(16f), "按热键在脚下记录 / 更新临时路径点", 9f, TextSecondary,
                false, TextAnchor.MiddleLeft, false, true);

            float right = ix + iw;
            float cy = y + rowH * 0.5f;
            var sw = new Rect(right - U(40f), cy - U(11f), U(40f), U(22f));
            if (DsSwitch("placeType_临时路径点", sw, config.TempWaypointEnabled, !on || _closing))
            {
                bool old = config.TempWaypointEnabled;
                RecordUndo(() =>
                {
                    config.TempWaypointEnabled = old;
                    config.Save();
                });
                config.TempWaypointEnabled = !old;
                config.Save();
            }

            var colorRect = new Rect(sw.x - U(8f) - U(18f), cy - U(9f), U(18f), U(18f));
            DrawPlaceSwatch(colorRect, config.TempWaypointColor, on, () => OpenColorModalFor("临时路径点颜色",
                config.TempWaypointColor, () => config.TempWaypointColor, hex =>
                {
                    config.TempWaypointColor = hex;
                    config.Save();
                }));

            string hk = EnemyPageConfig.KeyLabel(config.TempWaypointHotkey);
            float kw = Mathf.Max(U(34f), DsMeasure(hk, 10f, true, true).x + U(12f));
            var keyRect = new Rect(colorRect.x - U(8f) - kw, cy - U(11f), kw, U(22f));
            if (DsKeycapButton(keyRect, "tempWaypoint", hk, !on || _closing))
            {
                _capturingKeyId = "tempWaypoint";
            }

            DsLine(ix, ix + iw, y + rowH - U(1f), Divider);
            return y + rowH;
        }

        private sealed class ColorPair
        {
            internal Func<Color> GetA;
            internal Func<Color> GetU;
            internal Action OpenA;
            internal Action OpenU;
        }

        private sealed class WaypointExtras
        {
            internal Action OpenHotkey;
            internal string HotkeyLabel;
            internal Action ShowNote;
        }

        /// <summary>标记刷新配置（与敌人/物品同一套语义：策略 / 热键 / 周期 / 渐隐）。</summary>
        private static void DrawPlaceRefreshBlock(float x, float y, bool on, Color titleColor, Color descColor)
        {
            PlacePageConfig config = PlacePageConfig.Current;

            var headerRect = new Rect(x, y, W - ContentX - RightPad, U(30f));
            bool hover = on && !_closing && headerRect.Contains(MouseInContent());

            if (hover)
            {
                GUI.color = C(Color.white);
                GUI.DrawTexture(headerRect, UiTextures.RoundedColor((int)headerRect.width, (int)headerRect.height,
                    UInt(6f), new Color(1f, 1f, 1f, 0.05f)));
            }

            Badge(x, y + U(2f), "refresh.png", U(30f), U(18f), on);
            GUI.Label(new Rect(x + U(48f), y - U(2f), U(300f), U(22f)), "标记刷新配置",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), y + U(16f), U(320f), U(16f)), "配置标记刷新规则",
                Style(UInt(10f), descColor));

            GUI.color = C(on ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(new Rect(_window.x + W - RightPad - U(16f), y + U(7f), U(14f), U(14f)),
                UiTextures.FromResource(_placeRefreshExpanded ? "chevron-up.png" : "chevron-down.png"));
            GUI.color = C(Color.white);

            if (on && !_closing && !_inputBlocked && GUI.Button(headerRect, GUIContent.none, GUIStyle.none))
            {
                _placeRefreshExpanded = !_placeRefreshExpanded;
            }

            if (!_placeRefreshExpanded)
            {
                return;
            }

            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodDisabled = !on || mode == "始终";

            float row = y + U(38f);

            SubRowLabel(x, row, "刷新策略", on ? TextPrimary : Dim(TextPrimary));
            Dropdown(new Rect(_window.x + W - RightPad - U(120f), row - U(2f), U(120f), U(24f)),
                "placeRefreshMode", mode, EnemyPageConfig.RefreshModes,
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
                null, on);

            row += U(28f);
            SubRowLabel(x, row, "强制刷新热键", periodDisabled ? Dim(TextPrimary) : TextPrimary);
            if (KeybindButton(new Rect(_window.x + W - RightPad - U(90f), row - U(2f), U(90f), U(24f)),
                    "placeRefresh", EnemyPageConfig.KeyLabel(config.RefreshHotkey), periodDisabled))
            {
                _capturingKeyId = "placeRefresh";
            }

            row += U(28f);
            SubRowLabel(x, row, "刷新周期（秒）", periodDisabled ? Dim(TextPrimary) : TextPrimary);
            string periodLabel = Mathf.RoundToInt(config.EffectivePeriod).ToString();
            Dropdown(new Rect(_window.x + W - RightPad - U(70f), row - U(2f), U(70f), U(24f)),
                "placePeriod", periodLabel, PlacePeriodOptions,
                v =>
                {
                    float parsed;
                    if (!float.TryParse(v, out parsed))
                    {
                        return;
                    }

                    float oldSeconds = config.RefreshSeconds;
                    RecordUndo(() =>
                    {
                        config.RefreshSeconds = oldSeconds;
                        config.Save();
                    });

                    config.RefreshSeconds = Mathf.Clamp(parsed, 1f, 100f);
                    config.Save();
                },
                null, !periodDisabled);

            row += U(28f);
            SubRowLabel(x, row, "渐隐", periodDisabled ? Dim(TextPrimary) : TextPrimary);
            float currentPeriod = config.EffectivePeriod;
            Dropdown(new Rect(_window.x + W - RightPad - U(120f), row - U(2f), U(120f), U(24f)),
                "placeFade", EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod),
                EnemyPageConfig.FadeOptions,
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
                !periodDisabled);

            row += U(28f);
            SubRowLabel(x, row, "启用刷新跟踪", on ? TextPrimary : Dim(TextPrimary));

            var trackRow = new Rect(_window.x + W - RightPad - U(44f), row - U(2f), U(44f), U(24f));
            if (ToggleSwitch("placeTrackRefresh", trackRow, config.TrackRefresh, !on || _closing))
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

        /// <summary>
        /// 一行"类型 + 颜色（可选 A/U）+ 开关"。右侧从右到左依次是：开关、U 色、A 色。
        /// </summary>
        private static void DrawPlaceTypeRow(float x, float y, string title, string description, bool enabled,
            bool value, Action<bool> setValue, string colorName, ColorPair colors, WaypointExtras extras,
            bool secondaryValue = false, Action<bool> setSecondary = null, bool lockedOff = false)
        {
            Color titleColor = enabled ? TextPrimary : Dim(TextPrimary);
            Color descColor = enabled ? TextSecondary : Dim(TextSecondary);

            GUI.Label(new Rect(x + U(16f), y, U(420f), U(24f)), title, Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(16f), y + U(21f), U(480f), U(18f)), description,
                Style(UInt(10f), descColor));

            float toggleX = _window.x + W - RightPad - U(44f);
            var track = new Rect(toggleX, y + U(4f), U(44f), U(24f));

            float cursor = toggleX;

            if (colors != null)
            {
                if (colors.GetU != null && setSecondary != null)
                {
                    // 双状态行（撤离点 / 转移点）：右侧一组=可用（A），左侧一组=不可用（U）
                    float swA = toggleX - U(10f) - U(24f);
                    ColorSwatch(new Rect(swA, y + U(5f), U(24f), U(24f)), colors.GetA(), enabled, colors.OpenA);
                    GUI.Label(new Rect(swA - U(16f), y + U(5f), U(14f), U(24f)), "A",
                        Style(UInt(10f), descColor, FontStyle.Normal, TextAnchor.MiddleLeft));

                    float toggleUX = swA - U(16f) - U(12f) - U(44f);
                    var trackU = new Rect(toggleUX, y + U(4f), U(44f), U(24f));
                    if (ToggleSwitch("placeTypeU_" + title, trackU, secondaryValue, !enabled || _closing))
                    {
                        setSecondary(!secondaryValue);
                    }

                    float swU = toggleUX - U(10f) - U(24f);
                    ColorSwatch(new Rect(swU, y + U(5f), U(24f), U(24f)), colors.GetU(), enabled, colors.OpenU);
                    GUI.Label(new Rect(swU - U(16f), y + U(5f), U(14f), U(24f)), "U",
                        Style(UInt(10f), descColor, FontStyle.Normal, TextAnchor.MiddleLeft));

                    cursor = swU - U(20f);
                }
                else
                {
                    if (colors.GetU != null)
                    {
                        float swU = cursor - U(10f) - U(24f);
                        ColorSwatch(new Rect(swU, y + U(5f), U(24f), U(24f)), colors.GetU(), enabled, colors.OpenU);
                        GUI.Label(new Rect(swU - U(16f), y + U(5f), U(14f), U(24f)), "U",
                            Style(UInt(10f), descColor, FontStyle.Normal, TextAnchor.MiddleLeft));
                        cursor = swU - U(20f);
                    }

                    float swA = cursor - U(10f) - U(24f);
                    ColorSwatch(new Rect(swA, y + U(5f), U(24f), U(24f)), colors.GetA(), enabled, colors.OpenA);

                    // 只有双色（A/U）行才标注字母，单色行不加 A
                    if (colors.GetU != null)
                    {
                        GUI.Label(new Rect(swA - U(16f), y + U(5f), U(14f), U(24f)), "A",
                            Style(UInt(10f), descColor, FontStyle.Normal, TextAnchor.MiddleLeft));
                        cursor = swA - U(20f);
                    }
                    else
                    {
                        cursor = swA;
                    }
                }
            }

            if (extras != null)
            {
                if (extras.ShowNote != null)
                {
                    var configButton = new Rect(cursor - U(10f) - U(56f), y + U(5f), U(56f), U(24f));
                    GUI.color = C(enabled ? Color.white : new Color(1f, 1f, 1f, 0.4f));
                    GUI.DrawTexture(configButton, UiTextures.RoundedColor((int)configButton.width,
                        (int)configButton.height, UInt(5f), ControBg));
                    GUI.Label(configButton, "配置",
                        Style(UInt(11f), enabled ? TextSecondary : Dim(TextSecondary),
                            FontStyle.Normal, TextAnchor.MiddleCenter));
                    GUI.color = C(Color.white);

                    if (enabled && !_closing && !_inputBlocked
                        && GUI.Button(configButton, GUIContent.none, GUIStyle.none))
                    {
                        extras.ShowNote();
                    }

                    cursor = configButton.x;
                }

                if (extras.OpenHotkey != null)
                {
                    var hotkeyRect = new Rect(cursor - U(10f) - U(56f), y + U(5f), U(56f), U(24f));
                    if (KeybindButton(hotkeyRect, "tempWaypoint", extras.HotkeyLabel, !enabled))
                    {
                        extras.OpenHotkey();
                    }

                    cursor = hotkeyRect.x;
                }
            }

            bool switchValue = lockedOff ? false : value;
            if (ToggleSwitch("placeType_" + title, track, switchValue, !enabled || _closing || lockedOff))
            {
                if (!lockedOff)
                {
                    setValue(!switchValue);
                }
            }
        }

        /// <summary>颜色小方块：点击打开颜色弹窗。</summary>
        private static void ColorSwatch(Rect rect, Color color, bool enabled, Action open)
        {
            GUI.color = C(new Color(1f, 1f, 1f, enabled ? 0.28f : 0.12f));
            GUI.DrawTexture(new Rect(rect.x - 1.5f, rect.y - 1.5f, rect.width + 3f, rect.height + 3f),
                UiTextures.RoundedColor((int)(rect.width + 3f), (int)(rect.height + 3f), UInt(5f), Color.white));

            Color fill = color;
            fill.a = enabled ? 1f : 0.45f;
            GUI.color = C(fill);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(4f), Color.white));
            GUI.color = C(Color.white);

            if (enabled && !_closing && !_inputBlocked && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                open?.Invoke();
            }
        }

        private static void EnsurePlacePreview()
        {
            if (_placePreview != null)
            {
                return;
            }

            _placePreview = new TargetInfo[4];

            _placePreview[0] = new TargetInfo
            {
                Id = "pvQuest",
                Location = LocationKind.Quest,
                IsQuestLocation = true,
                Name = "安全通道",
                Info = "在仓库内消灭 Scav"
            };

            _placePreview[1] = new TargetInfo
            {
                Id = "pvExtract",
                Location = LocationKind.Extract,
                IsQuestLocation = true,
                Name = "十字路口"
            };

            _placePreview[2] = new TargetInfo
            {
                Id = "pvTransit",
                Location = LocationKind.Transit,
                IsQuestLocation = true,
                Name = "通往街道"
            };

            _placePreview[3] = new TargetInfo
            {
                Id = "pvWaypoint",
                Location = LocationKind.Waypoint,
                IsQuestLocation = true,
                Name = "路径点"
            };
        }

        private static void DrawPlacePreview(Rect rect)
        {
            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(8f), PanelBg));

            // 预览复用实战绘制（MarkerPainter），必须先确保三角/文字样式已构建
            Textures.Ensure();

            EnsurePlacePreview();

            PlacePageConfig config = PlacePageConfig.Current;

            _placePreview[0].Color = config.QuestColorValue;
            _placePreview[1].Color = config.ExtractAvailableColorValue;
            _placePreview[2].Color = config.TransitAvailableColorValue;
            _placePreview[3].Color = config.WaypointColorValue;

            float pad = U(12f);
            float colW = (rect.width - pad * 2f) / 4f;
            float tipY = rect.y + rect.height - U(12f);

            bool[] visible =
            {
                config.QuestEnabled || config.StoryQuestEnabled,
                config.ExtractEnabled,
                config.TransitEnabled,
                config.WaypointEnabled
            };

            bool master = Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value;

            for (int i = 0; i < _placePreview.Length; i++)
            {
                float cx = rect.x + pad + colW * (i + 0.5f);
                float opacity = master && visible[i] ? 1f : 0.32f;

                TargetInfo target = _placePreview[i];

                // 名称行用分段样式，颜色每帧跟随配置重建
                target.ClearSegments();
                target.AddSegment(target.Name, target.Color);
                target.SetLabels("<color=" + Textures.ToHex(target.Color) + ">" + target.Name + "</color>",
                    target.Name);

                MarkerPainter.DrawMarker(target, cx, tipY, U(16f), opacity, false, 25f);
            }
        }
    }
}
