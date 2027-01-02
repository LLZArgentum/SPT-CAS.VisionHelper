using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 配置页设计系统（A · 精密控制台）：连续曲率圆角、颜色/字号令牌与通用控件。
    /// 令牌定义见 docs/ui-redesign/rewrite-kit/04_DESIGN_TOKENS.json。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        // ------------------------------------------------------------------ 尺寸
        private static float DsRailW => U(60f);
        private static float DsHeaderH => U(64f);
        private static float DsPad => U(24f);
        private static float DsContentX => _window.x + DsRailW + DsPad;
        private static float DsContentW => W - DsRailW - DsPad * 2f;

        /// <summary>正在绘制浮层（弹窗/查询窗口）：此时 _inputBlocked 为 true 但浮层自身控件应可用。</summary>
        private static bool _drawingOverlay;

        /// <summary>刷新周期输入框当前的文本是否非法（失焦后自动回退）。</summary>
        private static bool _periodInputInvalid;

        private const float NWindow = 4.2f;
        private const float NCard = 4.0f;
        private const float NControl = 3.6f;
        private const float NIconButton = 3.2f;
        private const float NSwatch = 3.0f;

        private static readonly Dictionary<string, GUIStyle> DsStyles =
            new Dictionary<string, GUIStyle>(StringComparer.Ordinal);

        // ------------------------------------------------------------------ 圆角绘制

        /// <summary>连续曲率圆角矩形（贴图按当前 DP 尺寸生成并缓存）。</summary>
        private static void DsSq(float x, float y, float width, float height, float radius, Color color,
            float n = NControl, int corners = 15, float opacity = 1f)
        {
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            int w = Mathf.Max(1, Mathf.RoundToInt(width));
            int h = Mathf.Max(1, Mathf.RoundToInt(height));
            Texture2D tex = UiTextures.SquircleColor(w, h, UInt(radius), color, n, corners);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity) * _fade);
            GUI.DrawTexture(new Rect(x, y, width, height), tex);
            GUI.color = C(Color.white);
        }

        private static void DsSq(Rect rect, float radius, Color color, float n = NControl, int corners = 15,
            float opacity = 1f)
        {
            DsSq(rect.x, rect.y, rect.width, rect.height, radius, color, n, corners, opacity);
        }

        /// <summary>带 1px 边框的连续曲率卡片。</summary>
        private static void DsCard(Rect rect, float radius = 16f, Color? fill = null, Color? border = null,
            float n = NCard, float opacity = 1f)
        {
            Color b = border ?? Divider;
            Color f = fill ?? PanelBg;
            DsSq(rect, radius, b, n, 15, opacity);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), f, n, 15, opacity);
        }

        private static void DsFill(Rect rect, Color color, float opacity = 1f)
        {
            GUI.color = new Color(color.r, color.g, color.b, color.a * opacity * _fade);
            GUI.DrawTexture(rect, UiTextures.White);
            GUI.color = C(Color.white);
        }

        private static void DsLine(float x1, float x2, float y, Color? color = null, float thickness = 1f)
        {
            Color c = color ?? Divider;
            DsFill(new Rect(x1, y, Mathf.Max(0f, x2 - x1), Mathf.Max(1f, U(thickness))), c);
        }

        private static void DsCircle(float centerX, float centerY, float diameter, Color color, float opacity = 1f)
        {
            int px = Mathf.Max(2, Mathf.RoundToInt(diameter));
            Texture2D tex = UiTextures.Circle(px, color);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity) * _fade);
            GUI.DrawTexture(new Rect(centerX - diameter * 0.5f, centerY - diameter * 0.5f, diameter, diameter), tex);
            GUI.color = C(Color.white);
        }

        private static Color DsDim(Color c, float opacity)
        {
            c.a *= opacity;
            return c;
        }

        // ------------------------------------------------------------------ 文本

        private static GUIStyle DsStyle(float designSize, Color color, bool bold = false,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool mono = false, bool clip = false)
        {
            int size = Mathf.Max(8, UInt(designSize));
            string key = $"ds:{size}:{color.r:0.000}{color.g:0.000}{color.b:0.000}{color.a:0.000}:{(bold ? 1 : 0)}:{(int)anchor}:{(mono ? 1 : 0)}:{(clip ? 1 : 0)}";
            GUIStyle style;
            if (DsStyles.TryGetValue(key, out style) && style != null)
            {
                return style;
            }

            style = new GUIStyle
            {
                fontSize = size,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = anchor,
                richText = false,
                wordWrap = false,
                clipping = clip ? TextClipping.Clip : TextClipping.Overflow
            };
            style.normal.textColor = color;

            // 注：曾用 Font.CreateDynamicFontFromOSFont 的系统等宽字体（Consolas 等）区分 mono 样式，
            // 但实机验证该动态字体在当前 Unity/IL2CPP 下会让 IMGUI 显示"上次绘制过的文本"
            // （版本号、键帽、物品 ID、HEX 输入框全部错乱），因此 mono 仅保留在样式缓存键里，
            // 实际字体统一使用已验证正常的正文动态字体。
            Font font = UiFonts.Get(size);
            if (font == null && GUI.skin != null)
            {
                font = GUI.skin.font;
            }

            if (font != null)
            {
                style.font = font;
            }

            DsStyles[key] = style;
            return style;
        }

        private static void DsLabel(float x, float y, float width, float height, string text, float size,
            Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft, bool mono = false,
            bool clip = false, float opacity = 1f)
        {
            GUIStyle style = DsStyle(size, DsDim(color, opacity), bold, anchor, mono, clip);
            GUI.color = C(Color.white);
            GUI.Label(new Rect(x, y, width, height), text ?? string.Empty, style);
        }

        private static void DsLabel(Rect rect, string text, float size, Color color, bool bold = false,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool mono = false, bool clip = false, float opacity = 1f)
        {
            DsLabel(rect.x, rect.y, rect.width, rect.height, text, size, color, bold, anchor, mono, clip, opacity);
        }

        private static Vector2 DsMeasure(string text, float size, bool bold = false, bool mono = false)
        {
            GUIStyle style = DsStyle(size, TextPrimary, bold, TextAnchor.MiddleLeft, mono, false);
            return style.CalcSize(new GUIContent(text ?? string.Empty));
        }

        // ------------------------------------------------------------------ 图标

        private static void DsIcon(float x, float y, float size, string iconFile, Color color, float opacity = 1f)
        {
            Texture2D tex = UiTextures.FromResource(iconFile);
            if (tex == null)
            {
                return;
            }

            GUI.color = new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(opacity) * _fade);
            GUI.DrawTexture(new Rect(x, y, size, size), tex);
            GUI.color = C(Color.white);
        }

        private static void DsIcon(Rect rect, string iconFile, Color color, float opacity = 1f)
        {
            DsIcon(rect.x, rect.y, Mathf.Min(rect.width, rect.height), iconFile, color, opacity);
        }

        private static void DsIconBadge(Rect rect, string iconFile, Color background, Color foreground,
            float radius = 10f, float n = NControl, float iconRatio = 0.52f, bool border = false,
            Color? borderColor = null, float opacity = 1f)
        {
            if (border)
            {
                DsSq(rect, radius, borderColor ?? Divider, n, 15, opacity);
                float inset = U(1f);
                DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                    Mathf.Max(0f, radius - 1f), background, n, 15, opacity);
            }
            else
            {
                DsSq(rect, radius, background, n, 15, opacity);
            }

            float size = Mathf.Min(rect.width, rect.height) * iconRatio;
            DsIcon(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, iconFile, foreground, opacity);
        }

        // ------------------------------------------------------------------ 按钮 / 键帽 / 开关

        private static bool DsButton(Rect rect, string label, bool primary = false, bool disabled = false,
            string icon = null, float radius = 10f, float heightPadding = 0f)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            bool hover = !disabled && !_closing && Event.current != null && rect.Contains(Event.current.mousePosition);
            Color border = primary ? Accent : Divider;
            Color fill = primary ? Accent : (hover ? Surface3 : Surface2);
            Color text = primary ? AccentInk : TextPrimary;
            if (primary && hover)
            {
                fill = Color.Lerp(Accent, Color.white, 0.10f);
            }

            if (disabled)
            {
                border = Divider;
                fill = Surface2;
                text = TextFaint;
            }

            float op = disabled ? 0.45f : 1f;
            DsSq(rect, radius, border, NControl, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), fill, NControl, 15, op);

            float iconSize = U(14f);
            float gap = icon != null ? U(7f) : 0f;
            GUIStyle ts = DsStyle(11f, text, true, TextAnchor.MiddleLeft);
            float textW = ts.CalcSize(new GUIContent(label ?? string.Empty)).x;
            float totalW = textW + (icon != null ? iconSize + gap : 0f);
            float startX = rect.center.x - totalW * 0.5f;
            if (icon != null)
            {
                DsIcon(startX, rect.center.y - iconSize * 0.5f, iconSize, icon, text, op);
            }

            GUI.color = C(Color.white);
            GUI.Label(new Rect(startX + (icon != null ? iconSize + gap : 0f), rect.y, textW + U(2f), rect.height),
                label ?? string.Empty, ts);

            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static bool DsIconButton(Rect rect, string iconFile, float radius = 9f, bool disabled = false,
            bool active = false, float iconRatio = 0.50f, string tooltip = null)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            bool hover = !disabled && !_closing && Event.current != null && rect.Contains(Event.current.mousePosition);
            if (hover && !string.IsNullOrEmpty(tooltip))
            {
                _hoverAny = true;
                int tipIndex = 1000 + (tooltip.GetHashCode() & 0x3FFFFFFF);
                if (_hoverCandidate != tipIndex)
                {
                    _hoverCandidate = tipIndex;
                    _hoverStart = Time.unscaledTime;
                    _tooltip = tooltip;
                    float tw = Style(UInt(11f), TextPrimary).CalcSize(new GUIContent(tooltip)).x + U(18f);
                    _tooltipPos = new Vector2(rect.center.x - tw * 0.5f, rect.yMax + U(16f));
                }
            }
            Color border = active ? Accent : (hover ? AppLine : Divider);
            Color fill = active ? AccentSoft : (hover ? Surface3 : Surface2);
            Color icon = active ? Accent : (hover ? TextPrimary : TextSecondary);
            if (disabled)
            {
                border = Divider;
                fill = Surface2;
                icon = TextFaint;
            }

            float op = disabled ? 0.45f : 1f;
            DsSq(rect, radius, border, NIconButton, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), fill, NIconButton, 15, op);
            float size = Mathf.Min(rect.width, rect.height) * iconRatio;
            DsIcon(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, iconFile, icon, op);
            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /// <summary>
        /// 行内（GUI.BeginGroup 坐标系）图标按钮 / 开关：外观与 DsIconButton 相同，
        /// tooltip 位置通过 <paramref name="windowOrigin"/> 从分组坐标换算回窗口坐标。
        /// </summary>
        private static bool DsRowIconButton(Rect rect, string iconFile, bool active, bool disabled, string tooltip,
            Vector2 windowOrigin, float radius = 8f, float iconRatio = 0.55f)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            bool hover = !disabled && !_closing && Event.current != null && rect.Contains(Event.current.mousePosition);
            if (hover && !string.IsNullOrEmpty(tooltip))
            {
                _hoverAny = true;
                int tipIndex = 2000 + (tooltip.GetHashCode() & 0x3FFFFFFF);
                if (_hoverCandidate != tipIndex)
                {
                    _hoverCandidate = tipIndex;
                    _hoverStart = Time.unscaledTime;
                    _tooltip = tooltip;
                    GUIStyle ts = Style(UInt(11f), TextPrimary);
                    float tw = ts.CalcSize(new GUIContent(tooltip)).x + U(18f);
                    _tooltipPos = new Vector2(windowOrigin.x + rect.center.x - tw * 0.5f,
                        windowOrigin.y + rect.yMax + U(16f));
                }
            }

            Color border = active ? Accent : (hover ? AppLine : Divider);
            Color fill = active ? AccentSoft : (hover ? Surface3 : Surface2);
            Color icon = active ? Accent : (hover ? TextPrimary : TextSecondary);
            if (disabled)
            {
                border = Divider;
                fill = Surface2;
                icon = TextFaint;
            }

            float op = disabled ? 0.45f : 1f;
            DsSq(rect, radius, border, NIconButton, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), fill, NIconButton, 15, op);
            float size = Mathf.Min(rect.width, rect.height) * iconRatio;
            DsIcon(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, iconFile, icon, op);
            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void DsKeycap(Rect rect, string text, bool disabled = false, float opacity = 1f)
        {
            float op = (disabled ? 0.45f : 1f) * opacity;
            DsSq(rect, 7f, Divider, NControl, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, 6f), Surface3, NControl, 15, op);
            DsLabel(rect, text ?? string.Empty, 10f, TextPrimary, true, TextAnchor.MiddleCenter, true,
                false, disabled ? 0.6f : opacity);
        }

        private static bool DsKeycapButton(Rect rect, string id, string label, bool disabled = false)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            bool capturing = _capturingKeyId == id;
            DsKeycap(rect, capturing ? "按键…" : label, disabled, capturing ? 0.95f : 1f);
            if (capturing)
            {
                DsLabel(rect, "按键…", 10f, Accent, true, TextAnchor.MiddleCenter, true);
            }

            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /// <summary>标准开关：40×22 轨道（stadium 端点）+ 16px 滑块。</summary>
        private static bool DsSwitch(string key, Rect rect, bool value, bool disabled)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            float anim = disabled ? (value ? 1f : 0f) : AnimateToggle(key, value);
            float op = disabled ? 0.45f : 1f;
            float radius = rect.height * 0.5f / Mathf.Max(0.001f, _scale);
            Color track = value ? Accent : Surface3;
            Color border = value ? Accent : Divider;
            Color knob = value ? AccentInk : TextSecondary;

            DsSq(rect, radius, border, 2f, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), track, 2f, 15, op);

            float knobSize = rect.height - U(6f);
            float knobX = Mathf.Lerp(rect.x + U(3f), rect.x + rect.width - U(3f) - knobSize, anim);
            DsCircle(knobX + knobSize * 0.5f, rect.center.y, knobSize, knob, op);

            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        // ------------------------------------------------------------------ 公共布局片段

        /// <summary>顶部页头（面包屑 + 状态胶囊 + 可选热键键帽）。</summary>
        private static void DrawTopBar(string parentCrumb, string currentCrumb, string pillText, bool pillOn,
            string hotkeyId = null, string hotkeyLabel = null)
        {
            float x = _window.x + DsRailW;
            float y = _window.y;
            float w = W - DsRailW;
            float h = DsHeaderH;

            int tw = Mathf.Max(1, Mathf.RoundToInt(w));
            int th = Mathf.Max(1, Mathf.RoundToInt(h));
            Texture2D headerTex = UiTextures.SquircleColor(tw, th, UInt(22f), HeaderBg, NWindow, 2);
            GUI.color = new Color(1f, 1f, 1f, _fade);
            GUI.DrawTexture(new Rect(x, y, w, h), headerTex);
            GUI.color = C(Color.white);
            DsLine(x, x + w, y + h - U(1f), Divider);

            // 面包屑
            float cy = y + h * 0.5f;
            float tx = x + U(24f);
            float parentW = 0f;
            if (!string.IsNullOrEmpty(parentCrumb))
            {
                GUIStyle ps = DsStyle(11f, TextSecondary);
                parentW = ps.CalcSize(new GUIContent(parentCrumb)).x;
                DsLabel(tx, cy - U(10f), parentW + U(4f), U(20f), parentCrumb, 11f, TextSecondary);
                DsLabel(tx + parentW + U(8f), cy - U(10f), U(14f), U(20f), "›", 12f, TextFaint, true);
                tx += parentW + U(22f);
            }

            DsLabel(tx, cy - U(11f), U(320f), U(22f), currentCrumb, 14f, TextPrimary, true);

            // 右侧：状态胶囊 + 可选热键
            float right = _window.x + W - U(24f);
            if (!string.IsNullOrEmpty(hotkeyId))
            {
                float kw = Mathf.Max(U(34f), DsMeasure(hotkeyLabel ?? "None", 10f, true, true).x + U(14f));
                var keyRect = new Rect(right - kw, cy - U(13f), kw, U(26f));
                if (DsKeycapButton(keyRect, hotkeyId, hotkeyLabel ?? "None", _closing))
                {
                    _capturingKeyId = hotkeyId;
                }

                right -= kw + U(8f);
            }

            if (pillText != null)
            {
                GUIStyle ts = DsStyle(10f, pillOn ? Accent : TextSecondary, true);
                float textW = ts.CalcSize(new GUIContent(pillText)).x;
                float pw = textW + U(34f);
                var pillRect = new Rect(right - pw, cy - U(13f), pw, U(26f));
                Color border = pillOn ? new Color(Accent.r, Accent.g, Accent.b, 0.30f) : Divider;
                Color fill = pillOn ? AccentSoft : Surface2;
                DsSq(pillRect, 13f, border, 2f);
                float inset = U(1f);
                DsSq(pillRect.x + inset, pillRect.y + inset, pillRect.width - inset * 2f, pillRect.height - inset * 2f,
                    12f, fill, 2f);
                DsCircle(pillRect.x + U(12f), cy, U(5f), pillOn ? Accent : TextFaint);
                DsLabel(pillRect.x + U(21f), pillRect.y, textW + U(6f), pillRect.height, pillText, 10f,
                    pillOn ? Accent : TextSecondary, true);
            }
        }

        /// <summary>页面大标题区：返回内容区起始 Y（标题块下方）。</summary>
        private static float DrawPageTitle(string title, string subtitle, string iconFile, bool showIcon = true)
        {
            float x = DsContentX;
            float y = _window.y + DsHeaderH + U(20f);

            DsLabel(x, y, DsContentW - U(56f), U(30f), title, 24f, TextPrimary, true);
            if (!string.IsNullOrEmpty(subtitle))
            {
                DsLabel(x, y + U(29f), DsContentW - U(56f), U(16f), subtitle, 11f, TextSecondary);
            }

            if (showIcon)
            {
                var iconRect = new Rect(x + DsContentW - U(38f), y + U(2f), U(38f), U(38f));
                DsIconBadge(iconRect, string.IsNullOrEmpty(iconFile) ? "info.png" : iconFile, AccentSoft, Accent,
                    12f, NControl, 0.52f, false);
            }

            return y + U(48f) + U(18f);
        }

        /// <summary>简单文本输入框外观（返回值由调用方传入 TextField 处理）。</summary>
        private static void DsFieldBackground(Rect rect, bool focused, float radius = 10f)
        {
            // 焦点外发光先画，避免叠在输入框填充之上
            if (focused)
            {
                DsSq(rect.x - U(3f), rect.y - U(3f), rect.width + U(6f), rect.height + U(6f), radius + 3f,
                    new Color(Accent.r, Accent.g, Accent.b, 0.16f), NControl);
            }

            DsSq(rect, radius, focused ? Accent : Divider, NControl);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), WindowBg, NControl);
        }

        /// <summary>迷你开关（预设网格内：标记开关 / 尸体开关）。</summary>
        private static bool DsMiniSwitch(Rect rect, bool value, bool disabled = false)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            float radius = rect.height * 0.5f / Mathf.Max(0.001f, _scale);
            float op = disabled ? 0.45f : 1f;
            DsSq(rect, radius, value ? Accent : Divider, 2f, 15, op);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f,
                Mathf.Max(0f, radius - 1f), value ? Accent : Surface3, 2f, 15, op);
            float knob = rect.height - U(4f);
            float kx = value ? rect.x + rect.width - U(2f) - knob : rect.x + U(2f);
            DsCircle(kx + knob * 0.5f, rect.center.y, knob, value ? AccentInk : TextSecondary, op);
            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /// <summary>紧凑文字按钮（预设头部的 全选 / 清空 等）。</summary>
        private static bool DsMiniButton(Rect rect, string label, bool active = false, bool disabled = false)
        {
            if (_inputBlocked && !_drawingOverlay)
            {
                disabled = true;
            }

            bool hover = !disabled && !_closing && Event.current != null && rect.Contains(Event.current.mousePosition);
            Color fill = active ? AccentSoft : (hover ? Surface3 : Surface2);
            Color color = active ? Accent : (hover ? TextPrimary : TextSecondary);
            if (disabled)
            {
                fill = Surface2;
                color = TextFaint;
            }

            DsSq(rect, 7f, active ? new Color(Accent.r, Accent.g, Accent.b, 0.30f) : Divider, NControl, 15,
                disabled ? 0.45f : 1f);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f, 6f, fill,
                NControl, 15, disabled ? 0.45f : 1f);
            DsLabel(rect, label, 9.5f, color, true, TextAnchor.MiddleCenter, false, false,
                disabled ? 0.6f : 1f);
            return !disabled && !_closing && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        /// <summary>紧凑搜索输入框（带放大镜与占位文字）。</summary>
        private static string DsSearchField(Rect rect, string controlName, string value, string placeholder)
        {
            // 弹窗/下拉打开或被阻塞时不让底层搜索框接受输入
            if (_closing || (_inputBlocked && !_drawingOverlay))
            {
                DsSq(rect, 8f, Divider, NControl);
                float bi = U(1f);
                DsSq(rect.x + bi, rect.y + bi, rect.width - bi * 2f, rect.height - bi * 2f, 7f, WindowBg, NControl);
                DsIcon(rect.x + U(8f), rect.center.y - U(6f), U(12f), "search.png", TextFaint);
                var blockedField = new Rect(rect.x + U(24f), rect.y + U(2f), rect.width - U(30f), rect.height - U(4f));
                DsLabel(blockedField, string.IsNullOrEmpty(value) ? placeholder : value, 9.5f, TextFaint, false,
                    TextAnchor.MiddleLeft, false, true);
                return value ?? string.Empty;
            }

            GUI.SetNextControlName(controlName);
            bool focused = GUI.GetNameOfFocusedControl() == controlName;
            DsSq(rect, 8f, focused ? Accent : Divider, NControl);
            float inset = U(1f);
            DsSq(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f, 7f, WindowBg,
                NControl);
            DsIcon(rect.x + U(8f), rect.center.y - U(6f), U(12f), "search.png",
                focused ? Accent : TextSecondary);
            var field = new Rect(rect.x + U(24f), rect.y + U(2f), rect.width - U(30f), rect.height - U(4f));
            if (string.IsNullOrEmpty(value) && !focused)
            {
                DsLabel(field, placeholder, 9.5f, TextFaint, false, TextAnchor.MiddleLeft, false, true);
            }

            GUIStyle style = DsStyle(10f, TextPrimary);
            string typed = GUI.TextField(field, value ?? string.Empty, style);
            return typed ?? string.Empty;
        }

        /// <summary>分组标题（卡片头）：title + 右侧说明/数量。</summary>
        private static void DsCardHead(Rect rect, string title, string trailing = null)
        {
            DsLabel(rect.x + U(16f), rect.y, rect.width - U(32f), rect.height, title, 12f, TextPrimary, true);
            if (!string.IsNullOrEmpty(trailing))
            {
                DsLabel(rect.x, rect.y, rect.width - U(16f), rect.height, trailing, 10f, TextSecondary,
                    false, TextAnchor.MiddleRight);
            }
            DsLine(rect.x, rect.xMax, rect.yMax - U(1f), Divider);
        }

        // ------------------------------------------------------------------ 三标签页（常规 / 刷新 / 高级）

        /// <summary>
        /// 标记页面右侧卡片的标签栏：三个标签 + 右侧"折叠摘要"（显示非当前页的关键状态）。
        /// </summary>
        private static void DrawMarkerTabs(Rect cardRect, float tabsH, string[] tabs, int active, Action<int> onSelect,
            string summary)
        {
            float tx = cardRect.x + U(12f);
            float cy = cardRect.y + tabsH * 0.5f;
            float tw = U(58f);
            for (int i = 0; i < tabs.Length; i++)
            {
                var tabRect = new Rect(tx + i * (tw + U(4f)), cy - U(14f), tw, U(28f));
                bool isActive = active == i;
                bool hover = tabRect.Contains(Event.current.mousePosition);
                if (isActive)
                {
                    DsSq(tabRect, 8f, AccentSoft, NControl);
                }
                else if (hover)
                {
                    DsSq(tabRect, 8f, HoverBg, NControl);
                }

                DsLabel(tabRect, tabs[i], 10f, isActive ? Accent : (hover ? TextPrimary : TextSecondary), true,
                    TextAnchor.MiddleCenter);
                if (!_closing && GUI.Button(tabRect, GUIContent.none, GUIStyle.none))
                {
                    onSelect?.Invoke(i);
                }
            }

            if (!string.IsNullOrEmpty(summary))
            {
                DsLabel(cardRect.x + U(12f), cy - U(10f), cardRect.width - U(24f), U(20f), summary, 9f,
                    active == 2 ? TextSecondary : TextFaint, false, TextAnchor.MiddleRight, false, true);
            }

            DsLine(cardRect.x, cardRect.xMax, cardRect.y + tabsH, Divider);
        }

        // ------------------------------------------------------------------ 刷新周期输入框

        /// <summary>
        /// 刷新周期（秒）输入框：只接受 1~100 的整数或一位小数；非法值红框并在失焦后回退。
        /// </summary>
        private static void DsPeriodInput(Rect rect, string controlName, string buffer, float current, bool enabled,
            Action<string> setBuffer, Action<float> apply)
        {
            if (!enabled || _closing || (_inputBlocked && !_drawingOverlay))
            {
                DsSq(rect, 8f, Divider, NControl, 15, 0.45f);
                float di = U(1f);
                DsSq(rect.x + di, rect.y + di, rect.width - di * 2f, rect.height - di * 2f, 7f, Surface2, NControl,
                    15, 0.45f);
                DsLabel(rect, current.ToString("0.#"), 10f, TextFaint, false, TextAnchor.MiddleCenter, false, false,
                    0.7f);
                return;
            }

            if (buffer == null)
            {
                buffer = current.ToString("0.#");
                setBuffer?.Invoke(buffer);
            }

            DsSq(rect, 8f, _periodInputInvalid ? Danger : Divider, NControl);
            float ins = U(1f);
            DsSq(rect.x + ins, rect.y + ins, rect.width - ins * 2f, rect.height - ins * 2f, 7f, WindowBg, NControl);

            GUI.SetNextControlName(controlName);
            GUIStyle style = DsStyle(10.5f, _periodInputInvalid ? Danger : TextPrimary, false, TextAnchor.MiddleCenter);
            string typed = GUI.TextField(
                new Rect(rect.x + U(6f), rect.y + U(2f), rect.width - U(12f), rect.height - U(4f)),
                buffer ?? string.Empty, style);

            if (!string.Equals(typed, buffer, StringComparison.Ordinal))
            {
                setBuffer?.Invoke(typed);
                if (TryParsePeriod(typed, out float value))
                {
                    _periodInputInvalid = false;
                    if (!Mathf.Approximately(value, current))
                    {
                        float old = current;
                        RecordUndo(() =>
                        {
                            apply?.Invoke(old);
                            setBuffer?.Invoke(old.ToString("0.#"));
                        });
                        apply?.Invoke(value);
                    }
                }
                else
                {
                    _periodInputInvalid = true;
                }
            }

            if (GUI.GetNameOfFocusedControl() != controlName && _periodInputInvalid)
            {
                _periodInputInvalid = false;
                setBuffer?.Invoke(current.ToString("0.#"));
            }
        }
    }
}
