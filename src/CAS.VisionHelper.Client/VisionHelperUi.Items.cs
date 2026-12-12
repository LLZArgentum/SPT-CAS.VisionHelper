using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>"物品标记"页（与敌人/队友标记页同一套视觉与交互）。</summary>
    internal static partial class VisionHelperUi
    {
        private static bool _itemRefreshExpanded = true;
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

        private static void DrawItemPage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            // 头部
            GUI.DrawTexture(new Rect(x, y + U(26f), U(32f), U(32f)), UiTextures.FromResource("box.png"));
            GUI.Label(new Rect(x + U(42f), y + U(26f), U(420f), U(34f)), "物品标记",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));

            // 单个模拟标记窗口（静态，不移动）
            DrawItemPreview(new Rect(x, y + U(74f), U(470f), U(96f)));

            ItemPageConfig config = ItemPageConfig.Current;
            bool on = Settings.QuestItemMarkers.Value;

            Color titleColor = on ? TextPrimary : Dim(TextPrimary);
            Color descColor = on ? TextSecondary : Dim(TextSecondary);

            // 底部内容区：超出窗口时滚动（组原点 X=0，只平移 Y）
            float absTop = y + U(178f);
            float refreshRows = _itemRefreshExpanded ? U(28f) * 5f : 0f;
            float presetRows = _itemPresetExpanded ? U(40f) * ItemPageConfig.CategoryKeys.Length : 0f;
            float contentHeight = U(32f) + refreshRows + U(8f) + U(36f) + U(36f) + U(36f)
                                  + U(42f) + U(34f) + presetRows + U(8f) + U(40f) + U(48f);

            var viewport = new Rect(0f, absTop, Screen.width, H - (absTop - y) - U(8f));
            BeginScrollArea(viewport, contentHeight, ref _itemScroll);

            y = y - absTop - _itemScroll;

            float enableY = y + U(178f);
            float headerY = y + U(216f);
            float afterRefresh = headerY + U(32f) + (_itemRefreshExpanded ? U(28f) * 5f : 0f);
            float occY = afterRefresh + U(8f);
            float distY = occY + U(36f);
            float preciseY = distY + U(36f);
            float presetY = preciseY + U(42f);
            float customY = presetY + U(34f) + (_itemPresetExpanded
                ? U(40f) * ItemPageConfig.CategoryKeys.Length
                : 0f) + U(8f);
            float styleY = customY + U(40f);

            // 启用物品标记（热键 + 开关）
            Badge(x, enableY + U(4f), "io.png");
            GUI.Label(new Rect(x + U(48f), enableY, U(460f), U(24f)), "启用物品标记",
                Style(UInt(15f), TextPrimary));
            GUI.Label(new Rect(x + U(48f), enableY + U(22f), U(520f), U(18f)), "启用此功能",
                Style(UInt(10f), TextSecondary));

            var hotkeyRect = new Rect(_window.x + W - RightPad - U(44f) - U(12f) - U(64f), enableY + U(4f),
                U(64f), U(24f));
            if (KeybindButton(hotkeyRect, "itemHotkey", EnemyPageConfig.KeyLabel(config.ItemHotkey), false))
            {
                _capturingKeyId = "itemHotkey";
            }

            var track = new Rect(_window.x + W - RightPad - U(44f), enableY + U(4f), U(44f), U(24f));
            if (ToggleSwitch("itemEnabled", track, on, _closing))
            {
                bool old = on;
                RecordUndo(() => Settings.QuestItemMarkers.Value = old);
                Settings.QuestItemMarkers.Value = !old;
            }

            // 标记刷新配置
            var headerRect = new Rect(x, headerY, W - ContentX - RightPad, U(30f));
            bool headerHover = on && !_closing && headerRect.Contains(MouseInContent());

            if (headerHover)
            {
                GUI.color = C(Color.white);
                GUI.DrawTexture(headerRect, UiTextures.RoundedColor((int)headerRect.width, (int)headerRect.height,
                    UInt(6f), new Color(1f, 1f, 1f, 0.05f)));
            }

            Badge(x, headerY + U(2f), "refresh.png", U(30f), U(18f), on);
            GUI.Label(new Rect(x + U(48f), headerY - U(2f), U(300f), U(22f)), "标记刷新配置",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), headerY + U(16f), U(320f), U(16f)), "配置标记刷新规则",
                Style(UInt(10f), descColor));

            GUI.color = C(on ? Color.white : new Color(1f, 1f, 1f, 0.35f));
            GUI.DrawTexture(new Rect(_window.x + W - RightPad - U(16f), headerY + U(7f), U(14f), U(14f)),
                UiTextures.FromResource(_itemRefreshExpanded ? "chevron-up.png" : "chevron-down.png"));
            GUI.color = C(Color.white);

            if (on && !_closing && !_inputBlocked && GUI.Button(headerRect, GUIContent.none, GUIStyle.none))
            {
                _itemRefreshExpanded = !_itemRefreshExpanded;
            }

            string mode = EnemyPageConfig.NormalizeMode(config.RefreshMode);
            bool periodDisabled = !on || mode == "始终";

            if (_itemRefreshExpanded)
            {
                float row = headerY + U(32f);

                SubRowLabel(x, row, "刷新策略", on ? TextPrimary : Dim(TextPrimary));
                Dropdown(new Rect(_window.x + W - RightPad - U(120f), row - U(2f), U(120f), U(24f)),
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
                    null, on);

                row += U(28f);
                SubRowLabel(x, row, "强制刷新热键", periodDisabled ? Dim(TextPrimary) : TextPrimary);
                if (KeybindButton(new Rect(_window.x + W - RightPad - U(90f), row - U(2f), U(90f), U(24f)),
                        "itemRefresh", EnemyPageConfig.KeyLabel(config.RefreshHotkey), periodDisabled))
                {
                    _capturingKeyId = "itemRefresh";
                }

                row += U(28f);
                SubRowLabel(x, row, "刷新周期（秒）", periodDisabled ? Dim(TextPrimary) : TextPrimary);
                ItemNumberInput(new Rect(_window.x + W - RightPad - U(70f), row - U(2f), U(70f), U(24f)),
                    config, !periodDisabled);

                row += U(28f);
                SubRowLabel(x, row, "渐隐", periodDisabled ? Dim(TextPrimary) : TextPrimary);

                float currentPeriod = Mathf.Clamp(config.RefreshSeconds, 1f, 100f);
                Dropdown(new Rect(_window.x + W - RightPad - U(120f), row - U(2f), U(120f), U(24f)),
                    "itemFade", EnemyPageConfig.NormalizeFade(config.Fade, currentPeriod),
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
                if (ToggleSwitch("itemTrackRefresh", trackRow, config.TrackRefresh, !on || _closing))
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

            // 遮挡剔除（只留这一项和开关）
            Badge(x, occY + U(4f), "occlusion.png");
            GUI.Label(new Rect(x + U(48f), occY, U(460f), U(24f)), "遮挡剔除",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), occY + U(22f), U(560f), U(18f)), "剔除被有明显障碍物遮挡的目标",
                Style(UInt(10f), descColor));

            var occTrack = new Rect(_window.x + W - RightPad - U(44f), occY + U(4f), U(44f), U(24f));
            if (ToggleSwitch("itemOcclusion", occTrack, !Settings.QuestIgnoreOcclusion.Value, !on || _closing))
            {
                bool oldIgnore = Settings.QuestIgnoreOcclusion.Value;
                RecordUndo(() => Settings.QuestIgnoreOcclusion.Value = oldIgnore);
                Settings.QuestIgnoreOcclusion.Value = !oldIgnore;
            }

            // 标记距离配置
            DrawDistanceRow(x, distY, on, titleColor, descColor);

            // 精确标记
            Badge(x, preciseY + U(4f), "circle.png");
            GUI.Label(new Rect(x + U(48f), preciseY, U(460f), U(24f)), "精确标记",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), preciseY + U(22f), U(560f), U(18f)), "使用圆点标记物品位置",
                Style(UInt(10f), descColor));

            var preciseTrack = new Rect(_window.x + W - RightPad - U(44f), preciseY + U(4f), U(44f), U(24f));
            if (ToggleSwitch("itemPrecise", preciseTrack, Settings.ShowMarkerPoint.Value, !on || _closing))
            {
                bool oldPoint = Settings.ShowMarkerPoint.Value;
                RecordUndo(() => Settings.ShowMarkerPoint.Value = oldPoint);
                Settings.ShowMarkerPoint.Value = !oldPoint;
            }

            // 预设配置（内联：名称 / 颜色 / 开关，不再单独页面）+ 自定义物品页入口
            DrawItemPresetInline(x, presetY, on, titleColor, descColor);
            ItemConfigRow(x, customY, "box.png", "自定义物品配置", "配置自定义物品标记",
                PageItemCustom);

            // 标记样式（简单 = 倒三角 / 标准 = 立方体图标）
            DrawMarkerStyleRow(x, styleY, "itemMarkerStyle",
                EnemyPageConfig.NormalizeMarkerStyle(config.MarkerStyle),
                v =>
                {
                    string oldStyle = config.MarkerStyle;
                    RecordUndo(() =>
                    {
                        config.MarkerStyle = oldStyle;
                        config.Save();
                    });

                    config.MarkerStyle = v;
                    config.Save();
                },
                on);

            EndScrollArea(viewport, contentHeight, ref _itemScroll);

            if (_styleTipOpen)
            {
                DrawMarkerStyleTip(styleY + viewport.y);
            }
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
