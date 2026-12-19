using System;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "辅助HUD"页：提供额外信息显示（当前：健康状态显示 - 止疼药生效中倒计时）。
    /// 结构与"画面标记"页一致：母页列出条目卡片，条目页包含图标+标题、预览、总开关。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private const int PageAssist = 8;
        private const int PageHealth = 9;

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
                "在屏幕左上角显示止疼药生效中倒计时", PageHealth);
        }

        private static void DrawHealthPage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            // 头部：药丸图标 + 标题
            GUI.DrawTexture(new Rect(x, y + U(28f), U(32f), U(32f)), UiTextures.FromResource("pill.png"));
            GUI.Label(new Rect(x + U(42f), y + U(28f), U(420f), U(34f)), "健康状态显示",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));

            bool on = Settings.HealthStatusHudEnabled != null && Settings.HealthStatusHudEnabled.Value;

            // 预览：模拟战局左上角 HUD 文本
            DrawHealthPreview(new Rect(x, y + U(78f), W - ContentX - RightPad, U(112f)), on);

            Color titleColor = on ? TextPrimary : Dim(TextPrimary);
            Color descColor = on ? TextSecondary : Dim(TextSecondary);

            // 总开关（当前仅此一项配置）
            float rowY = y + U(210f);
            Badge(x, rowY + U(4f), "pill.png");
            GUI.Label(new Rect(x + U(48f), rowY, U(420f), U(24f)), "启用健康状态显示",
                Style(UInt(15f), titleColor));
            GUI.Label(new Rect(x + U(48f), rowY + U(22f), U(520f), U(18f)),
                "在屏幕左上角显示止疼药生效中倒计时", Style(UInt(10f), descColor));

            var track = new Rect(_window.x + W - RightPad - U(44f), rowY + U(5f), U(44f), U(24f));
            if (ToggleSwitch("healthHudEnabled", track, on, _closing))
            {
                RecordUndo(() => Settings.HealthStatusHudEnabled.Value = on);
                Settings.HealthStatusHudEnabled.Value = !on;
            }
        }

        private static void DrawHealthPreview(Rect rect, bool enabled)
        {
            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(8f), PanelBg));

            const string prefix = "止疼药生效中 ";
            const string time = "125";

            float opacity = enabled ? 1f : 0.32f;
            float textX = rect.x + U(24f);
            float textY = rect.y + U(16f);
            float textH = U(28f);

            GUIStyle prefixStyle = Style(UInt(18f), TextPrimary, FontStyle.Bold);
            GUIStyle shadowStyle = Style(UInt(18f), new Color(0f, 0f, 0f), FontStyle.Bold);

            float prefixWidth = prefixStyle.CalcSize(new GUIContent(prefix)).x;

            GUI.color = new Color(1f, 1f, 1f, _fade * opacity);
            GUI.Label(new Rect(textX + 1f, textY + 1f, U(300f), textH), prefix, shadowStyle);
            GUI.Label(new Rect(textX + prefixWidth + 1f, textY + 1f, U(120f), textH), time, shadowStyle);
            GUI.Label(new Rect(textX, textY, U(300f), textH), prefix, prefixStyle);
            GUI.Label(new Rect(textX + prefixWidth, textY, U(120f), textH), time, prefixStyle);

            GUI.color = C(Color.white);
        }
    }
}
