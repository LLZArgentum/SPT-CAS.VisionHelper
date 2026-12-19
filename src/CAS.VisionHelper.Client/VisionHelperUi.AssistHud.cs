using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "辅助HUD"页：提供额外信息显示（当前：健康状态显示）。
    /// 结构与"画面标记"页一致：母页列出条目卡片，条目页包含图标+标题、预览、总开关与预设项。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private const int PageAssist = 8;
        private const int PageHealth = 9;

        private static bool _healthPresetExpanded = true;
        private static float _healthScroll;

        // 显示位置配置模式
        private const string PositionSampleSeconds = "125s";
        private static bool _positionEditActive;
        private static bool _positionDragging;
        private static Vector2 _positionCurrent;
        private static Vector2 _positionDragStart;
        private static Vector2 _positionGrabOffset;
        private static readonly List<Vector2> _positionUndoStack = new List<Vector2>(8);

        private static void DrawAssistHomePage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            GUI.DrawTexture(new Rect(x, y + U(40f), U(40f), U(40f)), UiTextures.IconAssist());
            GUI.Label(new Rect(x + U(54f), y + U(40f), U(420f), U(34f)), "辅助HUD",
                Style(UInt(24f), TextPrimary, FontStyle.Bold));
            GUI.Label(new Rect(x + U(56f), y + U(76f), U(560f), U(22f)), "提供一些额外信息的显示。",
                Style(UInt(12f), TextSecondary));

            float cardW = W - ContentX - RightPad;
            float cardH = U(84f);
            float cardY = y + U(126f);

            Card(cardY, cardW, cardH, "pill.png", "健康状态显示",
                "在屏幕左上角显示角色的健康状态信息", PageHealth);
        }

        private static void DrawHealthPage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            // 头部：药丸图标 + 标题
            GUI.DrawTexture(new Rect(x, y + U(28f), U(32f), U(32f)), UiTextures.FromResource("pill.png"));
            GUI.Label(new Rect(x + U(42f), y + U(28f), U(420f), U(34f)), "健康状态显示",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));

            AssistHudConfig config = AssistHudConfig.Current;
            bool on = Settings.HealthStatusHudEnabled != null && Settings.HealthStatusHudEnabled.Value;
            bool painkillerOn = config.PainkillerEnabled;

            // 预览：模拟战局左上角 HUD（跟随总开关 / 止疼药开关 / 显示样式）
            DrawHealthPreview(new Rect(x, y + U(78f), W - ContentX - RightPad, U(112f)),
                on && painkillerOn, config.IsIconStyle);

            Color titleColor = on ? TextPrimary : Dim(TextPrimary);
            Color descColor = on ? TextSecondary : Dim(TextSecondary);

            // 内容区：超出窗口时滚动
            float absTop = y + U(196f);
            float presetRows = _healthPresetExpanded ? U(42f) * 3f : 0f;
            float contentHeight = U(40f) + U(44f) + U(34f) + presetRows + U(20f);

            var viewport = new Rect(0f, absTop, Screen.width, H - (absTop - y) - U(8f));
            BeginScrollArea(viewport, contentHeight, ref _healthScroll);

            y = y - absTop - _healthScroll;

            float rowY = y + U(196f);
            float presetY = rowY + U(44f);

            // 总开关：启用健康状态显示
            Badge(x, rowY + U(4f), "pill.png");
            GUI.Label(new Rect(x + U(48f), rowY, U(420f), U(24f)), "启用健康状态显示",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), rowY + U(22f), U(520f), U(18f)),
                "在屏幕左上角显示角色的健康状态信息", Style(UInt(10f), descColor));

            var track = new Rect(_window.x + W - RightPad - U(44f), rowY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("healthHudEnabled", track, on, _closing))
            {
                RecordUndo(() => Settings.HealthStatusHudEnabled.Value = on);
                Settings.HealthStatusHudEnabled.Value = !on;
            }

            // 健康状态预设（可折叠）
            DrawPresetHeader(x, presetY, on, titleColor, descColor,
                "健康状态预设", "配置健康状态显示的各项内容",
                ref _healthPresetExpanded, "healthPresetInline");

            if (_healthPresetExpanded)
            {
                float r1 = presetY + U(34f);
                float r2 = r1 + U(42f);
                float r3 = r2 + U(42f);

                // 止疼药生效中（镇静）
                GUI.Label(new Rect(x + U(16f), r1, U(460f), U(40f)), "止疼药生效中（镇静）",
                    Style(UInt(14f), titleColor));

                var painTrack = new Rect(_window.x + W - RightPad - U(44f), r1 + U(8f), U(44f), U(24f));
                if (ToggleSwitch("healthPainkiller", painTrack, painkillerOn, !on || _closing))
                {
                    bool oldValue = painkillerOn;
                    RecordUndo(() =>
                    {
                        config.PainkillerEnabled = oldValue;
                        config.Save();
                    });
                    config.PainkillerEnabled = !oldValue;
                    config.Save();
                }

                // 显示样式：文字 / 图标
                GUI.Label(new Rect(x + U(16f), r2, U(300f), U(40f)), "显示样式",
                    Style(UInt(14f), titleColor));

                Dropdown(new Rect(_window.x + W - RightPad - U(110f), r2 + U(8f), U(110f), U(24f)),
                    "healthStyle", config.EffectiveStyle, AssistHudConfig.Styles,
                    v =>
                    {
                        string oldStyle = config.DisplayStyle;
                        RecordUndo(() =>
                        {
                            config.DisplayStyle = oldStyle;
                            config.Save();
                        });
                        config.DisplayStyle = AssistHudConfig.NormalizeStyle(v);
                        config.Save();
                    },
                    null, on && !_closing);

                // 配置显示位置
                GUI.Label(new Rect(x + U(16f), r3, U(300f), U(40f)), "配置显示位置",
                    Style(UInt(14f), titleColor));

                var configButtonRect = new Rect(_window.x + W - RightPad - U(72f), r3 + U(8f), U(72f), U(24f));
                if (SmallButton(configButtonRect, "配置", !on || _closing))
                {
                    StartPositionEdit();
                }
            }

            EndScrollArea(viewport, contentHeight, ref _healthScroll);
        }

        private static void DrawHealthPreview(Rect rect, bool active, bool iconStyle)
        {
            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(8f), PanelBg));

            const string prefix = HealthHudRenderer.Prefix;
            const string time = "125s";

            float opacity = active ? 1f : 0.32f;
            float alpha = _fade * opacity;
            float baseX = rect.x + U(24f);
            float baseY = rect.y + U(16f);
            float textH = U(28f);

            GUIStyle mainStyle = Style(UInt(18f), TextPrimary, FontStyle.Bold);
            GUIStyle shadowStyle = Style(UInt(18f), new Color(0f, 0f, 0f), FontStyle.Bold);

            Texture2D pill = UiTextures.FromResource("pill.png");
            if (iconStyle && pill != null)
            {
                float iconSize = U(24f);
                float iconY = baseY + (textH - iconSize) * 0.5f;

                GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
                GUI.DrawTexture(new Rect(baseX + 1f, iconY + 1f, iconSize, iconSize), pill);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(baseX, iconY, iconSize, iconSize), pill);

                float timeX = baseX + iconSize + U(HealthHudRenderer.IconGap);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(timeX + 1f, baseY + 1f, U(120f), textH), time, shadowStyle);
                GUI.Label(new Rect(timeX, baseY, U(120f), textH), time, mainStyle);
            }
            else
            {
                float prefixWidth = mainStyle.CalcSize(new GUIContent(prefix)).x;

                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(baseX + 1f, baseY + 1f, U(300f), textH), prefix, shadowStyle);
                GUI.Label(new Rect(baseX + prefixWidth + 1f, baseY + 1f, U(120f), textH), time, shadowStyle);
                GUI.Label(new Rect(baseX, baseY, U(300f), textH), prefix, mainStyle);
                GUI.Label(new Rect(baseX + prefixWidth, baseY, U(120f), textH), time, mainStyle);
            }

            GUI.color = C(Color.white);
        }

        // ------------------------------------------------------------------ 小型按钮

        private static bool SmallButton(Rect rect, string label, bool disabled)
        {
            bool hover = !disabled && !_closing && !_inputBlocked
                         && Event.current != null && rect.Contains(Event.current.mousePosition);

            GUI.color = C(disabled ? new Color(1f, 1f, 1f, 0.35f) : Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor(Mathf.Max(1, (int)rect.width),
                Mathf.Max(1, (int)rect.height), UInt(5f),
                hover ? new Color(1f, 1f, 1f, 0.12f) : ControBg));
            GUI.color = C(Color.white);

            GUI.Label(rect, label, Style(UInt(11f), disabled ? Dim(TextSecondary) : TextPrimary,
                FontStyle.Normal, TextAnchor.MiddleCenter));

            return !disabled && !_closing && !_inputBlocked && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        // ------------------------------------------------------------------ 显示位置配置模式

        private static void StartPositionEdit()
        {
            AssistHudConfig config = AssistHudConfig.Current;
            _positionEditActive = true;
            _positionDragging = false;
            _positionCurrent = config.NormalizedPosition;
            _positionDragStart = _positionCurrent;
            _positionGrabOffset = Vector2.zero;
            _positionUndoStack.Clear();
            _dropdownId = null;
            _previewKey = null;
            _styleTipOpen = false;
        }

        private static void CancelPositionEdit()
        {
            _positionEditActive = false;
            _positionDragging = false;
            _positionUndoStack.Clear();
        }

        private static void CommitPositionEdit()
        {
            AssistHudConfig config = AssistHudConfig.Current;
            config.PositionX = Mathf.Clamp01(_positionCurrent.x);
            config.PositionY = Mathf.Clamp01(_positionCurrent.y);
            config.Save();

            _positionEditActive = false;
            _positionDragging = false;
            _positionUndoStack.Clear();
        }

        private static void DrawPositionEditorOverlay()
        {
            Event e = Event.current;
            if (e == null)
            {
                return;
            }

            AssistHudConfig config = AssistHudConfig.Current;
            bool iconStyle = config.IsIconStyle;
            Vector2 size = HealthHudRenderer.Measure(PositionSampleSeconds, iconStyle);

            Vector2 pos = new Vector2(_positionCurrent.x * Screen.width, _positionCurrent.y * Screen.height);
            pos = AssistHudConfig.ClampPosition(pos, size);
            if (Screen.width > 0 && Screen.height > 0)
            {
                _positionCurrent = new Vector2(pos.x / Screen.width, pos.y / Screen.height);
            }

            const float padX = 10f;
            const float padY = 6f;
            var dragRect = new Rect(pos.x - padX, pos.y - padY, size.x + padX * 2f, size.y + padY * 2f);

            // 顶部居中黑色浮动条
            GUIStyle barTextStyle = Style(UInt(15f), Color.white, FontStyle.Bold);
            const string barTitle = "配置显示位置";
            float titleWidth = barTextStyle.CalcSize(new GUIContent(barTitle)).x;
            float barH = U(42f);
            float pad = U(16f);
            float btn = U(28f);
            float btnGap = U(6f);
            float titleGap = U(16f);
            float barWidth = pad * 2f + titleWidth + titleGap + btn * 3f + btnGap * 2f;
            float barX = (Screen.width - barWidth) * 0.5f;
            float barY = U(14f);
            var barRect = new Rect(barX, barY, barWidth, barH);

            bool overBar = barRect.Contains(e.mousePosition);

            GUI.color = Color.white;
            GUI.DrawTexture(barRect, UiTextures.RoundedColor(Mathf.Max(1, Mathf.RoundToInt(barWidth)),
                Mathf.Max(1, Mathf.RoundToInt(barH)), UInt(8f), new Color(0f, 0f, 0f, 0.88f)));
            GUI.Label(new Rect(barX + pad, barY, titleWidth, barH), barTitle, barTextStyle);

            float buttonsX = barX + pad + titleWidth + titleGap;
            float btnY = barY + (barH - btn) * 0.5f;
            var cancelRect = new Rect(buttonsX, btnY, btn, btn);
            var confirmRect = new Rect(buttonsX + btn + btnGap, btnY, btn, btn);
            var undoRect = new Rect(buttonsX + (btn + btnGap) * 2f, btnY, btn, btn);
            bool canUndo = _positionUndoStack.Count > 0;

            // 按钮顺序：叉（取消）→ 勾（完成）→ 箭头（撤销）
            // 注意：拖动过程中也要绘制按钮，所以先取点击结果再按是否正在拖动决定是否响应
            bool cancelClicked = BarIconButton(cancelRect, UiTextures.IconClose(), true);
            bool confirmClicked = BarIconButton(confirmRect, UiTextures.IconCheck(), true);
            bool undoClicked = BarIconButton(undoRect, UiTextures.IconUndo(), canUndo);

            if (!_positionDragging)
            {
                if (cancelClicked)
                {
                    CancelPositionEdit();
                    return;
                }

                if (confirmClicked)
                {
                    CommitPositionEdit();
                    return;
                }

                if (undoClicked)
                {
                    int last = _positionUndoStack.Count - 1;
                    _positionCurrent = _positionUndoStack[last];
                    _positionUndoStack.RemoveAt(last);
                    return;
                }
            }

            // 示例 HUD 底下的淡白色阴影（比内容略大）
            bool hoverHud = dragRect.Contains(e.mousePosition);
            float shadowAlpha = hoverHud || _positionDragging ? 0.28f : 0.18f;

            GUI.color = Color.white;
            GUI.DrawTexture(dragRect, UiTextures.RoundedColor(Mathf.Max(1, Mathf.RoundToInt(dragRect.width)),
                Mathf.Max(1, Mathf.RoundToInt(dragRect.height)), 8, new Color(1f, 1f, 1f, shadowAlpha)));

            HealthHudRenderer.Draw(pos.x, pos.y, PositionSampleSeconds, false, iconStyle, 1f);

            // 鼠标拖动示例 HUD
            if (e.type == EventType.MouseDown && e.button == 0 && !overBar && dragRect.Contains(e.mousePosition))
            {
                _positionDragging = true;
                _positionGrabOffset = e.mousePosition - pos;
                _positionDragStart = _positionCurrent;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _positionDragging)
            {
                Vector2 next = e.mousePosition - _positionGrabOffset;
                next = AssistHudConfig.ClampPosition(next, size);
                if (Screen.width > 0 && Screen.height > 0)
                {
                    _positionCurrent = new Vector2(next.x / Screen.width, next.y / Screen.height);
                }

                e.Use();
            }
            else if (e.type == EventType.MouseUp && _positionDragging)
            {
                _positionDragging = false;
                if ((_positionCurrent - _positionDragStart).sqrMagnitude > 1e-10f)
                {
                    _positionUndoStack.Add(_positionDragStart);
                }

                e.Use();
            }
        }

        private static bool BarIconButton(Rect rect, Texture2D icon, bool enabled)
        {
            Event e = Event.current;
            bool hover = enabled && e != null && rect.Contains(e.mousePosition);

            if (hover)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(rect, UiTextures.RoundedColor(Mathf.Max(1, Mathf.RoundToInt(rect.width)),
                    Mathf.Max(1, Mathf.RoundToInt(rect.height)), 6, new Color(1f, 1f, 1f, 0.14f)));
            }

            GUI.color = enabled ? Color.white : new Color(1f, 1f, 1f, 0.32f);
            float iconSize = U(18f);
            if (icon != null)
            {
                GUI.DrawTexture(new Rect(rect.center.x - iconSize * 0.5f, rect.center.y - iconSize * 0.5f,
                    iconSize, iconSize), icon);
            }

            GUI.color = Color.white;
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }
    }
}
