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
        private static float _placeScroll;
        private static TargetInfo[] _placePreview;
        private static string _placeNote;
        private static float _placeNoteUntil;

        private static readonly string[] PlaceDistanceOptions =
        {
            "100", "200", "300", "400", "600", "800", "1000"
        };

        private static readonly string[] PlacePeriodOptions =
        {
            "1", "2", "3", "4", "5", "6", "8", "10", "15", "20", "30", "60"
        };

        private static void DrawPlacePage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            // 头部
            GUI.DrawTexture(new Rect(x, y + U(28f), U(32f), U(32f)), UiTextures.FromResource("flag.png"));
            GUI.Label(new Rect(x + U(42f), y + U(28f), U(420f), U(34f)), "地点标记",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));

            // 预览：四个标记从左到右 = 任务地点 / 撤离点 / 转移点 / 路径点
            float previewY = y + U(78f);
            float previewH = U(112f);
            DrawPlacePreview(new Rect(x, previewY, W - ContentX - RightPad, previewH));

            PlacePageConfig config = PlacePageConfig.Current;
            bool on = Settings.LocationMarkersEnabled != null && Settings.LocationMarkersEnabled.Value;

            Color titleColor = on ? TextPrimary : Dim(TextPrimary);
            Color descColor = on ? TextSecondary : Dim(TextSecondary);

            // 底部内容区：超出窗口时滚动
            float absTop = y + U(206f);
            const float rowH = 40f;
            float refreshRows = _placeRefreshExpanded ? U(28f) * 5f : 0f;
            float presetRows = _placePresetExpanded ? U(42f) * 6f : 0f;
            float contentHeight = U(rowH) + U(38f) + refreshRows + U(8f) + U(40f) + U(40f)
                                  + U(44f) + U(40f) + presetRows + U(36f);

            var viewport = new Rect(0f, absTop, Screen.width, H - (absTop - y) - U(8f));
            BeginScrollArea(viewport, contentHeight, ref _placeScroll);

            y = y - absTop - _placeScroll;

            float rowY = y + U(206f);
            float refreshY = rowY + U(40f);
            float afterRefresh = refreshY + U(38f) + (_placeRefreshExpanded ? U(28f) * 5f : 0f);
            float distY = afterRefresh + U(8f);
            float occY = distY + U(40f);
            float preciseY = occY + U(40f);
            float sectionY = preciseY + U(44f);
            float storyQuestY = sectionY + U(40f);
            float sideQuestY = storyQuestY + U(42f);
            float extractY = sideQuestY + U(42f);
            float transitY = extractY + U(42f);
            float waypointY = transitY + U(42f);
            float tempY = waypointY + U(42f);

            // 应用地点标记（热键 + 开关）
            Badge(x, rowY + U(4f), "io.png");
            GUI.Label(new Rect(x + U(48f), rowY, U(420f), U(24f)), "应用地点标记",
                Style(UInt(15f), TextPrimary));
            GUI.Label(new Rect(x + U(48f), rowY + U(22f), U(460f), U(18f)), "启用此功能",
                Style(UInt(10f), TextSecondary));

            var hotkeyRect = new Rect(_window.x + W - RightPad - U(44f) - U(12f) - U(64f), rowY + U(5f),
                U(64f), U(24f));
            if (KeybindButton(hotkeyRect, "place", EnemyPageConfig.KeyLabel(config.Hotkey), false))
            {
                _capturingKeyId = "place";
            }

            var track = new Rect(_window.x + W - RightPad - U(44f), rowY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("placeEnabled", track, on, _closing))
            {
                RecordUndo(() => Settings.LocationMarkersEnabled.Value = on);
                Settings.LocationMarkersEnabled.Value = !on;
            }

            // 标记刷新配置（可折叠：策略 / 热键 / 周期 / 渐隐）
            DrawPlaceRefreshBlock(x, refreshY, on, titleColor, descColor);

            // 标记距离配置
            DrawDistanceRow(x, distY, on, titleColor, descColor);

            // 遮挡剔除
            Badge(x, occY + U(4f), "occlusion.png");
            GUI.Label(new Rect(x + U(48f), occY, U(420f), U(24f)), "遮挡剔除",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), occY + U(22f), U(520f), U(18f)), "剔除被有明显障碍物遮挡的目标",
                Style(UInt(10f), descColor));

            bool cull = Settings.QuestLocationIgnoreOcclusion == null
                        || !Settings.QuestLocationIgnoreOcclusion.Value;
            var occTrack = new Rect(_window.x + W - RightPad - U(44f), occY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("placeOcclusion", occTrack, cull, !on || _closing))
            {
                bool oldValue = Settings.QuestLocationIgnoreOcclusion.Value;
                RecordUndo(() => Settings.QuestLocationIgnoreOcclusion.Value = oldValue);
                Settings.QuestLocationIgnoreOcclusion.Value = !oldValue;
            }

            // 精确标记（地点中心圆点，与敌人/物品共用同一开关）
            Badge(x, preciseY + U(4f), "circle.png");
            GUI.Label(new Rect(x + U(48f), preciseY, U(420f), U(24f)), "精确标记",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), preciseY + U(22f), U(520f), U(18f)), "使用小圆点标记地点中心位置",
                Style(UInt(10f), descColor));

            var preciseTrack = new Rect(_window.x + W - RightPad - U(44f), preciseY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("placePrecise", preciseTrack, Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool oldValue = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = oldValue);
                Settings.ShowMarkerPoint.Value = !oldValue;
            }


            // 预设配置（可折叠）
            DrawPresetHeader(x, sectionY, on, titleColor, descColor,
                "地点标记预设配置", "配置各类地点的显示与配色",
                ref _placePresetExpanded, "placePresetInline");

            if (!_placePresetExpanded)
            {
                EndScrollArea(viewport, contentHeight, ref _placeScroll);
                return;
            }

            // 主线剧情任务地点
            DrawPlaceTypeRow(x, storyQuestY, "主线剧情任务地点", "标记主线剧情要求到达或行动的地点", on,
                config.StoryQuestEnabled,
                v =>
                {
                    bool oldValue = config.StoryQuestEnabled;
                    RecordUndo(() =>
                    {
                        config.StoryQuestEnabled = oldValue;
                        config.Save();
                    });
                    config.StoryQuestEnabled = v;
                    config.Save();
                },
                "主线剧情任务地点颜色",
                new ColorPair
                {
                    GetA = () => config.StoryQuestColorValue,
                    GetU = null,
                    OpenA = () => OpenColorModalFor("主线剧情任务地点颜色", config.StoryQuestColor,
                        () => config.StoryQuestColor,
                        hex => { config.StoryQuestColor = hex; config.Save(); }),
                    OpenU = null
                },
                null);

            // 支线任务地点
            DrawPlaceTypeRow(x, sideQuestY, "支线任务地点", "标记支线任务要求到达或行动的地点", on,
                config.QuestEnabled,
                v =>
                {
                    bool oldValue = config.QuestEnabled;
                    RecordUndo(() =>
                    {
                        config.QuestEnabled = oldValue;
                        config.Save();
                    });
                    config.QuestEnabled = v;
                    config.Save();
                },
                "支线任务地点颜色",
                new ColorPair
                {
                    GetA = () => config.QuestColorValue,
                    GetU = null,
                    OpenA = () => OpenColorModalFor("支线任务地点颜色", config.QuestColor,
                        () => config.QuestColor,
                        hex => { config.QuestColor = hex; config.Save(); }),
                    OpenU = null
                },
                null);

            // 撤离点（A 可用 / U 不可用，各自独立的显示开关与配色）
            DrawPlaceTypeRow(x, extractY, "撤离点", "分别控制可用 / 不可用撤离点的显示与配色", on,
                config.ExtractEnabled,
                v =>
                {
                    bool oldValue = config.ExtractEnabled;
                    RecordUndo(() =>
                    {
                        config.ExtractEnabled = oldValue;
                        config.Save();
                    });
                    config.ExtractEnabled = v;
                    config.Save();
                },
                "撤离点可用色",
                new ColorPair
                {
                    GetA = () => config.ExtractAvailableColorValue,
                    GetU = () => config.ExtractUnavailableColorValue,
                    OpenA = () => OpenColorModalFor("撤离点可用色", config.ExtractAvailableColor,
                        () => config.ExtractAvailableColor,
                        hex => { config.ExtractAvailableColor = hex; config.Save(); }),
                    OpenU = () => OpenColorModalFor("撤离点不可用色", config.ExtractUnavailableColor,
                        () => config.ExtractUnavailableColor,
                        hex => { config.ExtractUnavailableColor = hex; config.Save(); })
                },
                null,
                config.ExtractUnavailableEnabled,
                v =>
                {
                    bool oldValue = config.ExtractUnavailableEnabled;
                    RecordUndo(() =>
                    {
                        config.ExtractUnavailableEnabled = oldValue;
                        config.Save();
                    });
                    config.ExtractUnavailableEnabled = v;
                    config.Save();
                });

            // 转移点（A 可用 / U 不可用，各自独立的显示开关与配色）
            DrawPlaceTypeRow(x, transitY, "转移点", "分别控制可用 / 不可用转移点的显示与配色", on,
                config.TransitEnabled,
                v =>
                {
                    bool oldValue = config.TransitEnabled;
                    RecordUndo(() =>
                    {
                        config.TransitEnabled = oldValue;
                        config.Save();
                    });
                    config.TransitEnabled = v;
                    config.Save();
                },
                "转移点可用色",
                new ColorPair
                {
                    GetA = () => config.TransitAvailableColorValue,
                    GetU = () => config.TransitUnavailableColorValue,
                    OpenA = () => OpenColorModalFor("转移点可用色", config.TransitAvailableColor,
                        () => config.TransitAvailableColor,
                        hex => { config.TransitAvailableColor = hex; config.Save(); }),
                    OpenU = () => OpenColorModalFor("转移点不可用色", config.TransitUnavailableColor,
                        () => config.TransitUnavailableColor,
                        hex => { config.TransitUnavailableColor = hex; config.Save(); })
                },
                null,
                config.TransitUnavailableEnabled,
                v =>
                {
                    bool oldValue = config.TransitUnavailableEnabled;
                    RecordUndo(() =>
                    {
                        config.TransitUnavailableEnabled = oldValue;
                        config.Save();
                    });
                    config.TransitUnavailableEnabled = v;
                    config.Save();
                });

            // 路径点（暂未实现功能：保留颜色与开关样式）
            DrawPlaceTypeRow(x, waypointY, "路径点", "路径点功能暂未开放", on,
                config.WaypointEnabled,
                v =>
                {
                    bool oldValue = config.WaypointEnabled;
                    RecordUndo(() =>
                    {
                        config.WaypointEnabled = oldValue;
                        config.Save();
                    });
                    config.WaypointEnabled = v;
                    config.Save();
                },
                "路径点颜色",
                new ColorPair
                {
                    GetA = () => config.WaypointColorValue,
                    GetU = null,
                    OpenA = () => OpenColorModalFor("路径点颜色", config.WaypointColor,
                        () => config.WaypointColor,
                        hex => { config.WaypointColor = hex; config.Save(); }),
                    OpenU = null
                },
                null, false, null, true);

            // 临时路径点（热键记录，只保留最新一个）
            DrawPlaceTypeRow(x, tempY, "临时路径点", "按热键在脚下记录 / 更新临时路径点", on,
                config.TempWaypointEnabled,
                v =>
                {
                    bool oldValue = config.TempWaypointEnabled;
                    RecordUndo(() =>
                    {
                        config.TempWaypointEnabled = oldValue;
                        config.Save();
                    });
                    config.TempWaypointEnabled = v;
                    config.Save();
                },
                "临时路径点颜色",
                new ColorPair
                {
                    GetA = () => config.TempWaypointColorValue,
                    GetU = null,
                    OpenA = () => OpenColorModalFor("临时路径点颜色", config.TempWaypointColor,
                        () => config.TempWaypointColor,
                        hex => { config.TempWaypointColor = hex; config.Save(); }),
                    OpenU = null
                },
                new WaypointExtras
                {
                    OpenHotkey = () => { _capturingKeyId = "tempWaypoint"; },
                    HotkeyLabel = EnemyPageConfig.KeyLabel(config.TempWaypointHotkey)
                });

            EndScrollArea(viewport, contentHeight, ref _placeScroll);

            if (!string.IsNullOrEmpty(_placeNote) && Time.unscaledTime < _placeNoteUntil)
            {
                GUI.Label(new Rect(x, _window.y + H - U(34f), U(520f), U(20f)), _placeNote,
                    Style(UInt(11f), TextSecondary));
            }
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
