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
            bool hudOn = Settings.HealthStatusHudEnabled != null && Settings.HealthStatusHudEnabled.Value;
            DrawTopBar("CAS", "辅助HUD", hudOn ? "已启用" : "已停用", hudOn);
            float x = DsContentX;
            float y = DrawPageTitle("辅助HUD", "提供一些额外信息的显示。", "hud.png", true);

            var rect = new Rect(x, y, DsContentW, U(86f));
            bool hover = !_closing && rect.Contains(Event.current.mousePosition);
            DsCard(rect, 16f, hover ? Surface2 : PanelBg, hover ? AppLine : Divider, NCard);
            var iconRect = new Rect(rect.x + U(16f), rect.y + (rect.height - U(40f)) * 0.5f, U(40f), U(40f));
            DsIconBadge(iconRect, "pill.png", hudOn ? AccentSoft : Surface3, hudOn ? Accent : TextSecondary,
                12f, NControl, 0.50f, hudOn, new Color(Accent.r, Accent.g, Accent.b, 0.28f));
            DsLabel(rect.x + U(72f), rect.center.y - U(19f), rect.width - U(220f), U(22f), "健康状态显示",
                15f, TextPrimary, true);
            DsLabel(rect.x + U(72f), rect.center.y + U(3f), rect.width - U(170f), U(18f),
                "在屏幕左上角显示角色的健康状态信息", 11f, TextSecondary);
            DsCircle(rect.xMax - U(104f), rect.center.y, U(6f), hudOn ? Success : TextFaint);
            DsLabel(rect.xMax - U(94f), rect.y, U(58f), rect.height, hudOn ? "已启用" : "已停用", 10f,
                hudOn ? TextSecondary : TextFaint);
            DsLabel(rect.xMax - U(36f), rect.y, U(20f), rect.height, "›", 18f,
                hover ? TextPrimary : TextFaint, true, TextAnchor.MiddleCenter);

            if (hover && !_inputBlocked && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                Navigate(PageHealth);
            }
        }

        private static void DrawHealthPage()
        {
            AssistHudConfig config = AssistHudConfig.Current;
            bool on = Settings.HealthStatusHudEnabled != null && Settings.HealthStatusHudEnabled.Value;
            bool painkillerOn = config.PainkillerEnabled;

            DrawTopBar("辅助HUD", "健康状态显示", on ? "已启用" : "已停用", on);

            float x = DsContentX;
            float y = DrawPageTitle("健康状态显示", "屏幕左上角的止疼药生效倒计时与样式", "pill.png", false);
            float bottom = _window.y + H - U(22f);
            float gridH = Mathf.Max(U(320f), bottom - y);
            float leftW = U(330f);
            float gap = U(16f);

            // 左：实时预览
            var leftRect = new Rect(x, y, leftW, gridH);
            DsCard(leftRect, 16f, PanelBg, Divider, NCard);
            float pad = U(14f);
            float ix = leftRect.x + pad;
            float iw = leftRect.width - pad * 2f;
            float stageH = U(168f);
            var stage = new Rect(ix, leftRect.y + pad, iw, stageH);
            DsSq(stage.x - U(1f), stage.y - U(1f), stage.width + U(2f), stage.height + U(2f), 13f, Divider, NCard);
            DrawHealthPreview(stage, on && painkillerOn, config.IsIconStyle);

            float cy = stage.yMax + U(6f);
            DsLabel(ix, cy, iw * 0.5f, U(18f), "实时预览", 9f, TextSecondary);
            DsLabel(ix, cy, iw, U(18f), "显示样式：" + config.EffectiveStyle, 9f, TextFaint, false,
                TextAnchor.MiddleRight);

            float infoY = cy + U(28f);
            DsLine(ix, ix + iw, infoY - U(8f), Divider);
            DsLabel(ix, infoY, iw, U(16f), "预览会跟随总开关、止疼药开关与显示样式变化。", 9.5f, TextSecondary,
                false, TextAnchor.UpperLeft);
            DsLabel(ix, infoY + U(22f), iw, U(16f), "位置：" + config.PositionX.ToString("0.00") + " , " +
                config.PositionY.ToString("0.00") + "（归一化坐标）", 9.5f, TextFaint, false,
                TextAnchor.UpperLeft);

            // 右：控制卡
            var rightRect = new Rect(x + leftW + gap, y, DsContentW - leftW - gap, gridH);
            DsCard(rightRect, 16f, PanelBg, Divider, NCard);
            float rx = rightRect.x + U(16f);
            float rw = rightRect.width - U(32f);
            float ry = rightRect.y + U(12f);
            float rowH = U(34f);

            DsLabel(rx, ry, rw - U(56f), rowH, "启用健康状态显示", 10.5f, TextPrimary);
            if (DsSwitch("healthHudEnabled", new Rect(rx + rw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f),
                    U(22f)), on, _closing))
            {
                bool old = on;
                RecordUndo(() => Settings.HealthStatusHudEnabled.Value = old);
                Settings.HealthStatusHudEnabled.Value = !old;
            }

            ry += rowH;
            DsLine(rx, rx + rw, ry - U(1f), Divider);

            DsLabel(rx, ry + U(6f), rw, U(18f), "健康状态预设", 11f, TextPrimary, true);
            DsLabel(rx, ry + U(24f), rw, U(16f), "配置健康状态显示的各项内容", 9f, TextSecondary);
            ry += U(46f);
            DsLine(rx, rx + rw, ry - U(1f), Divider);

            // 止疼药生效中（镇静）
            DsLabel(rx, ry, rw - U(56f), rowH, "止疼药生效中（镇静）", 10.5f, on ? TextPrimary : TextFaint);
            if (DsSwitch("healthPainkiller", new Rect(rx + rw - U(40f), ry + (rowH - U(22f)) * 0.5f, U(40f),
                    U(22f)), painkillerOn, !on || _closing))
            {
                bool old = painkillerOn;
                RecordUndo(() =>
                {
                    config.PainkillerEnabled = old;
                    config.Save();
                });
                config.PainkillerEnabled = !old;
                config.Save();
            }

            ry += rowH;
            DsLine(rx, rx + rw, ry - U(1f), Divider);

            // 显示样式
            DsLabel(rx, ry, rw - U(130f), rowH, "显示样式", 10.5f, on ? TextPrimary : TextFaint);
            Dropdown(new Rect(rx + rw - U(110f), ry + U(4f), U(110f), U(26f)), "healthStyle",
                config.EffectiveStyle, AssistHudConfig.Styles,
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
                null, on && !_closing && !_inputBlocked);

            ry += rowH;
            DsLine(rx, rx + rw, ry - U(1f), Divider);

            // 配置显示位置
            DsLabel(rx, ry, rw - U(100f), rowH, "配置显示位置", 10.5f, on ? TextPrimary : TextFaint);
            if (DsButton(new Rect(rx + rw - U(72f), ry + U(4f), U(72f), U(28f)), "配置", false,
                    !on || _closing || _inputBlocked, null, 9f))
            {
                StartPositionEdit();
            }

            ry += rowH + U(6f);
            DsLabel(rx, ry, rw, U(32f), "「配置」会隐藏主窗口并进入全屏拖拽模式，拖动示例 HUD 后点击 ✓ 保存。",
                9.5f, TextSecondary, false, TextAnchor.UpperLeft);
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

            // 安全区参考线（5% 边距）
            Color guide = new Color(1f, 1f, 1f, 0.07f);
            float gx0 = Screen.width * 0.05f;
            float gx1 = Screen.width * 0.95f;
            float gy0 = Screen.height * 0.05f;
            float gy1 = Screen.height * 0.95f;
            GUI.color = guide;
            GUI.DrawTexture(new Rect(gx0, gy0, gx1 - gx0, 1f), UiTextures.White);
            GUI.DrawTexture(new Rect(gx0, gy1, gx1 - gx0, 1f), UiTextures.White);
            GUI.DrawTexture(new Rect(gx0, gy0, 1f, gy1 - gy0), UiTextures.White);
            GUI.DrawTexture(new Rect(gx1, gy0, 1f, gy1 - gy0), UiTextures.White);
            GUI.color = Color.white;

            // 方向键微调（每次 4px，可撤销）
            float step = e.shift ? 12f : 4f;
            Vector2 nudge = Vector2.zero;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.LeftArrow)
                {
                    nudge = new Vector2(-step, 0f);
                }
                else if (e.keyCode == KeyCode.RightArrow)
                {
                    nudge = new Vector2(step, 0f);
                }
                else if (e.keyCode == KeyCode.UpArrow)
                {
                    nudge = new Vector2(0f, -step);
                }
                else if (e.keyCode == KeyCode.DownArrow)
                {
                    nudge = new Vector2(0f, step);
                }
            }

            if (nudge != Vector2.zero)
            {
                Vector2 before = _positionCurrent;
                Vector2 moved = AssistHudConfig.ClampPosition(pos + nudge, size);
                if (Screen.width > 0 && Screen.height > 0)
                {
                    _positionUndoStack.Add(before);
                    _positionCurrent = new Vector2(moved.x / Screen.width, moved.y / Screen.height);
                }

                e.Use();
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
