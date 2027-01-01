using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// "敌人/队友标记预设配置"页 + 颜色配置弹窗（与主界面同一套绘制）。
    /// 两个页面的撤销栈独立：PresetUndoStack 属于预设页，ColorUndoStack 属于颜色弹窗。
    /// </summary>
    internal static partial class VisionHelperUi
    {
        private static readonly List<Action> PresetUndoStack = new List<Action>(16);
        private static readonly List<Action> ColorUndoStack = new List<Action>(16);

        internal static bool ColorModalOpen;

        private static string _colorBuffer = string.Empty;
        private static string _colorApplied = string.Empty;
        private static bool _colorInvalid;

        private static Func<string> _colorGet;
        private static Action<string> _colorSet;
        private static string _colorDisplayName = string.Empty;

        private static float _presetScroll;
        private static bool _presetDragging;

        /// <summary>36 色预设（6 x 6）。</summary>
        private static readonly string[] Swatches =
        {
            "FF0000", "FF7F00", "FFFF00", "7FFF00", "00FF00", "00FF7F",
            "00FFFF", "007FFF", "0000FF", "7F00FF", "FF00FF", "FF007F",
            "FFFFFF", "D9D9D9", "B3B3B3", "8C8C8C", "666666", "404040",
            "1A1A1A", "000000", "7F0000", "007F00", "00007F", "7F7F00",
            "7F007F", "007F7F", "FFCCCC", "CCFFCC", "CCCCFF", "FFFFCC",
            "FFCC99", "CC99FF", "99FFCC", "99CCFF", "FF99CC", "76B900"
        };

        private static void RecordPresetUndo(Action revert)
        {
            if (revert != null)
            {
                PresetUndoStack.Add(revert);
            }
        }

        private static void RecordColorUndo(Action revert)
        {
            if (revert != null)
            {
                ColorUndoStack.Add(revert);
            }
        }

        private static void UndoPreset()
        {
            if (PresetUndoStack.Count == 0)
            {
                return;
            }

            Action revert = PresetUndoStack[PresetUndoStack.Count - 1];
            PresetUndoStack.RemoveAt(PresetUndoStack.Count - 1);
            revert();
        }

        private static void UndoColor()
        {
            if (ColorUndoStack.Count == 0)
            {
                return;
            }

            Action revert = ColorUndoStack[ColorUndoStack.Count - 1];
            ColorUndoStack.RemoveAt(ColorUndoStack.Count - 1);
            revert();

            string current = _colorGet != null ? _colorGet() : null;
            _colorBuffer = string.IsNullOrEmpty(current) ? _colorApplied : current;
            _colorApplied = _colorBuffer;
            _colorInvalid = false;
        }

        private static void OpenColorModal(string key)
        {
            EnemyPageConfig config = EnemyPageConfig.Current;
            EnemyPageConfig.FactionPreset preset = config.GetFaction(key);

            string current = !string.IsNullOrEmpty(preset.Color)
                ? preset.Color
                : EnemyPageConfig.ToHex(Settings.ColorOf(EnemyPageConfig.KindOfKey(key)));

            OpenColorModalFor(
                EnemyPageConfig.PresetFactionName(key),
                current,
                () => preset.Color,
                hex =>
                {
                    preset.Color = hex;
                    config.Save();
                });
        }

        private static void OpenItemColorModal(string key)
        {
            ItemPageConfig config = ItemPageConfig.Current;
            ItemPageConfig.CategoryPreset preset = config.GetCategory(key);

            string current = !string.IsNullOrEmpty(preset.Color)
                ? preset.Color
                : ItemPageConfig.DefaultCategoryColor(key);

            OpenColorModalFor(
                ItemPageConfig.CategoryName(key),
                current,
                () => preset.Color,
                hex =>
                {
                    preset.Color = hex;
                    config.Save();
                });
        }

        private static void OpenCustomItemColorModal(CustomItemStore.CustomItem item, CustomItemStore store)
        {
            string current = string.IsNullOrEmpty(item.Color) ? "FFFFFF" : item.Color;

            OpenColorModalFor(
                string.IsNullOrEmpty(item.Name) ? item.Id : item.Name,
                current,
                () => item.Color,
                hex =>
                {
                    item.Color = hex;
                    store.Save();
                });
        }

        private static void OpenColorModalFor(string displayName, string currentHex, Func<string> get,
            Action<string> set)
        {
            _colorDisplayName = displayName;
            _colorGet = get;
            _colorSet = set;
            _colorInvalid = false;
            _colorBuffer = string.IsNullOrEmpty(currentHex) ? string.Empty : currentHex;
            _colorApplied = _colorBuffer;
            ColorModalOpen = true;
            ColorUndoStack.Clear();
        }

        private static void CloseColorModal()
        {
            ColorModalOpen = false;
            ColorUndoStack.Clear();
            _colorGet = null;
            _colorSet = null;
        }

        // ------------------------------------------------------------------ 预设页

        private static void DrawEnemyPresetPage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            GUI.DrawTexture(new Rect(x, y + U(28f), U(32f), U(32f)), UiTextures.FromResource("preset.png"));
            GUI.Label(new Rect(x + U(42f), y + U(26f), U(620f), U(34f)), "敌人/队友标记预设配置",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));
            GUI.Label(new Rect(x + U(44f), y + U(60f), U(560f), U(20f)), "配置敌人/队友标记预设",
                Style(UInt(11f), TextSecondary));

            EnemyPageConfig config = EnemyPageConfig.Current;

            string[] keys = EnemyPageConfig.PresetFactionKeys;
            float rowH = U(56f);
            float step = rowH + U(8f);
            float listTop = y + U(98f);
            float listBottom = _window.yMax - U(26f);
            float viewHeight = Mathf.Max(U(80f), listBottom - listTop);
            float cardW = W - ContentX - RightPad - U(16f);
            float contentHeight = step * keys.Length;
            float maxScroll = Mathf.Max(0f, contentHeight - viewHeight);

            var viewport = new Rect(x, listTop, cardW, viewHeight);

            Event e = Event.current;
            if (e != null && maxScroll > 0f && e.type == EventType.ScrollWheel && viewport.Contains(e.mousePosition))
            {
                _presetScroll = Mathf.Clamp(_presetScroll + e.delta.y * U(24f), 0f, maxScroll);
                e.Use();
            }

            _presetScroll = Mathf.Clamp(_presetScroll, 0f, maxScroll);

            GUI.BeginGroup(viewport);

            for (int i = 0; i < keys.Length; i++)
            {
                float rowY = i * step - _presetScroll;
                if (rowY + rowH < 0f || rowY > viewHeight)
                {
                    continue;
                }

                string key = keys[i];
                EnemyPageConfig.FactionPreset preset = config.GetFaction(key);

                var row = new Rect(0f, rowY, cardW, rowH);

                GUI.color = C(Color.white);
                GUI.DrawTexture(row, UiTextures.RoundedColor((int)cardW, (int)rowH, UInt(8f),
                    new Color(1f, 1f, 1f, 0.04f)));

                GUI.Label(new Rect(row.x + U(16f), row.y, U(360f), rowH),
                    EnemyPageConfig.PresetFactionName(key), Style(UInt(16f), TextPrimary));

                float toggleW = U(44f);
                var track = new Rect(row.xMax - U(16f) - toggleW, row.y + (rowH - U(24f)) * 0.5f, toggleW, U(24f));
                var swatch = new Rect(track.x - U(14f) - U(26f), row.y + (rowH - U(26f)) * 0.5f, U(26f), U(26f));

                Color color = EnemyPageConfig.ColorForKey(key, Settings.ColorOf(EnemyPageConfig.KindOfKey(key)));

                GUI.color = C(Color.white);
                GUI.DrawTexture(swatch, UiTextures.RoundedColor((int)swatch.width, (int)swatch.height, UInt(4f), color));
                GUI.color = C(Divider);
                GUI.DrawTexture(new Rect(swatch.x, swatch.yMax - Mathf.Max(1f, U(1f)), swatch.width,
                    Mathf.Max(1f, U(1f))), UiTextures.White);
                GUI.color = C(Color.white);

                if (!_inputBlocked && !_closing && GUI.Button(swatch, GUIContent.none, GUIStyle.none))
                {
                    OpenColorModal(key);
                }

                if (ToggleSwitch("faction_" + key, track, preset.Visible, ColorModalOpen || _closing))
                {
                    bool oldVisible = preset.Visible;
                    RecordPresetUndo(() =>
                    {
                        preset.Visible = oldVisible;
                        config.Save();
                    });

                    preset.Visible = !oldVisible;
                    config.Save();
                }
            }

            GUI.EndGroup();

            // 滚动条
            if (maxScroll > 0f)
            {
                float trackW = U(6f);
                var track = new Rect(x + cardW + U(8f), listTop, trackW, viewHeight);

                GUI.color = C(Color.white);
                GUI.DrawTexture(track, UiTextures.RoundedColor((int)trackW, (int)viewHeight, UInt(3f),
                    new Color(1f, 1f, 1f, 0.06f)));

                float thumbH = Mathf.Max(U(40f), viewHeight * (viewHeight / contentHeight));
                float thumbY = listTop + (viewHeight - thumbH) * (_presetScroll / maxScroll);
                var thumb = new Rect(track.x, thumbY, trackW, thumbH);

                GUI.DrawTexture(thumb, UiTextures.RoundedColor((int)trackW, (int)thumbH, UInt(3f),
                    new Color(1f, 1f, 1f, 0.32f)));

                Event se = Event.current;
                if (se != null)
                {
                    if (se.type == EventType.MouseDown && thumb.Contains(se.mousePosition))
                    {
                        _presetDragging = true;
                        se.Use();
                    }
                    else if (se.type == EventType.MouseUp)
                    {
                        _presetDragging = false;
                    }
                    else if (_presetDragging && se.type == EventType.MouseDrag)
                    {
                        float ratio = (se.mousePosition.y - listTop - thumbH * 0.5f) / Mathf.Max(1f, viewHeight - thumbH);
                        _presetScroll = Mathf.Clamp(ratio * maxScroll, 0f, maxScroll);
                        se.Use();
                    }
                }
            }
            else
            {
                _presetDragging = false;
            }
        }

        // ------------------------------------------------------------------ 颜色弹窗

        private static void DrawColorModal()
        {
            if (!ColorModalOpen || Event.current == null)
            {
                return;
            }

            float panelW = U(392f);
            float panelH = U(436f);
            var panel = new Rect(
                _window.x + (W - panelW) * 0.5f,
                _window.y + (H - panelH) * 0.5f,
                panelW,
                panelH);

            DsSq(_window, 22f, new Color(0f, 0f, 0f, 0.55f), NWindow);

            DsSq(panel.x + U(2f), panel.y + U(8f), panelW, panelH, 20f, new Color(0f, 0f, 0f, 0.45f), NWindow);
            DsCard(panel, 20f, PanelBg, AppLine, NWindow);

            // 标题
            DsIconBadge(new Rect(panel.x + U(16f), panel.y + U(13f), U(32f), U(32f)), "palette.png", AccentSoft,
                Accent, 10f, NControl, 0.52f);
            DsLabel(panel.x + U(58f), panel.y + U(10f), U(200f), U(36f), "颜色配置", 16f, TextPrimary, true);

            var closeRect = new Rect(panel.xMax - U(16f) - U(28f), panel.y + U(14f), U(28f), U(28f));
            var undoRect = new Rect(closeRect.x - U(8f) - U(28f), panel.y + U(14f), U(28f), U(28f));
            if (DsIconButton(closeRect, "close.png", 8f, false, false, 0.50f, "关闭颜色配置"))
            {
                CloseColorModal();
                return;
            }

            if (DsIconButton(undoRect, "undo.png", 8f, false, false, 0.50f, "撤销上一步改色"))
            {
                UndoColor();
            }

            DsLabel(panel.x + U(18f), panel.y + U(58f), U(76f), U(22f), "目标标记", 11f, TextSecondary);
            DsLabel(panel.x + U(96f), panel.y + U(58f), panelW - U(114f), U(22f), _colorDisplayName, 12.5f,
                TextPrimary, true, TextAnchor.MiddleLeft, false, true);

            DsLabel(panel.x + U(18f), panel.y + U(92f), U(76f), U(22f), "目标颜色", 11f, TextSecondary);
            var inputRect = new Rect(panel.x + U(96f), panel.y + U(88f), U(120f), U(30f));
            bool focused = GUI.GetNameOfFocusedControl() == "cas_color_hex";
            DsSq(inputRect, 9f, _colorInvalid ? Danger : (focused ? Accent : Divider), NControl);
            float ii = U(1f);
            DsSq(inputRect.x + ii, inputRect.y + ii, inputRect.width - ii * 2f, inputRect.height - ii * 2f, 8f,
                WindowBg, NControl);

            GUIStyle inputStyle = DsStyle(12f, _colorInvalid ? Danger : TextPrimary, false, TextAnchor.MiddleLeft,
                true);
            GUI.SetNextControlName("cas_color_hex");
            string typed = GUI.TextField(
                new Rect(inputRect.x + U(10f), inputRect.y + U(2f), inputRect.width - U(20f), inputRect.height - U(4f)),
                _colorBuffer ?? string.Empty, inputStyle);

            if (!string.Equals(typed, _colorBuffer, StringComparison.Ordinal))
            {
                _colorBuffer = (typed ?? string.Empty).ToUpperInvariant();
                ApplyColorBuffer();
            }

            Color previewColor;
            bool validPreview = EnemyPageConfig.TryParseHex(_colorBuffer, out previewColor);
            var previewRect = new Rect(inputRect.xMax + U(8f), inputRect.y, U(30f), U(30f));
            DsSq(previewRect, 8f, validPreview ? previewColor : Surface3, NSwatch,
                15, validPreview ? 1f : 0.7f);
            if (!validPreview)
            {
                DsSq(previewRect, 8f, Danger, NSwatch, 15, 0.9f);
                DsSq(previewRect.x + U(5f), previewRect.y + U(13f), previewRect.width - U(10f), U(3f), 1.5f,
                    PanelBg, 2f);
            }

            // 大预览
            var bigRect = new Rect(panel.x + U(18f), panel.y + U(130f), panelW - U(36f), U(84f));
            DsSq(bigRect, 14f, Divider, NCard);
            float bi = U(1f);
            DsSq(bigRect.x + bi, bigRect.y + bi, bigRect.width - bi * 2f, bigRect.height - bi * 2f, 13f,
                validPreview ? previewColor : Surface2, NCard);
            DsLabel(bigRect.x + U(12f), bigRect.y + U(8f), bigRect.width - U(24f), U(16f),
                validPreview ? "#" + _colorBuffer : "HEX 格式无效", 10f,
                validPreview ? new Color(0f, 0f, 0f, 0.65f) : Danger, true);

            // 色板（10 列 × 4 行）
            float gridX = panel.x + U(18f);
            float gridY = panel.y + U(226f);
            float cell = U(30f);
            float gap = U(6f);
            for (int i = 0; i < Swatches.Length; i++)
            {
                int col = i % 10;
                int rowIndex = i / 10;
                var cellRect = new Rect(gridX + (cell + gap) * col, gridY + (cell + gap) * rowIndex, cell, cell);

                Color swatchColor;
                if (!EnemyPageConfig.TryParseHex(Swatches[i], out swatchColor))
                {
                    swatchColor = Color.white;
                }

                bool selected = string.Equals(_colorBuffer, Swatches[i], StringComparison.OrdinalIgnoreCase);
                DsSq(cellRect, 8f, swatchColor, NSwatch);
                if (selected)
                {
                    DsSq(cellRect.x - U(2f), cellRect.y - U(2f), cellRect.width + U(4f), cellRect.height + U(4f),
                        10f, Accent, NSwatch);
                    DsSq(cellRect.x, cellRect.y, cellRect.width, cellRect.height, 8f, swatchColor, NSwatch);
                }

                if (GUI.Button(cellRect, GUIContent.none, GUIStyle.none))
                {
                    ApplySwatch(Swatches[i]);
                }
            }

            DsLabel(panel.x + U(18f), panel.y + U(388f), panelW - U(36f), U(18f),
                "点击色块或输入 HEX 立即生效；点击面板外关闭。", 9.5f, TextSecondary);
            DsLabel(panel.x + U(18f), panel.y + U(406f), panelW - U(36f), U(16f), "非法 HEX 会以红色提示且不写入配置。",
                9f, TextFaint);

            Event e = Event.current;
            if (e != null && e.type == EventType.MouseDown && !panel.Contains(e.mousePosition))
            {
                CloseColorModal();
            }
        }

        /// <summary>颜色代码旁边的预览色块（非法代码显示红边深色块）。</summary>
        private static void DrawColorPreview(Rect rect, string hex)
        {
            Color color;
            bool valid = EnemyPageConfig.TryParseHex(hex, out color);

            GUI.color = C(Color.white);
            GUI.DrawTexture(rect, UiTextures.RoundedColor((int)rect.width, (int)rect.height, UInt(4f),
                valid ? color : new Color(0.18f, 0.19f, 0.21f)));

            if (!valid)
            {
                GUI.color = C(new Color(1f, 0.45f, 0.45f, 0.95f));
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - Mathf.Max(1f, U(2f)), rect.width, Mathf.Max(1f, U(2f))),
                    UiTextures.White);
            }

            GUI.color = C(Color.white);
        }

        private static void ApplySwatch(string hex)
        {
            if (_colorSet == null)
            {
                return;
            }

            string old = _colorGet != null ? _colorGet() : string.Empty;
            RecordColorUndo(() => _colorSet(old));

            _colorSet(hex);

            _colorBuffer = hex;
            _colorApplied = hex;
            _colorInvalid = false;
        }

        private static void ApplyColorBuffer()
        {
            Color parsed;
            if (!EnemyPageConfig.TryParseHex(_colorBuffer, out parsed) || _colorSet == null)
            {
                _colorInvalid = true;
                return;
            }

            _colorInvalid = false;

            if (string.Equals(_colorBuffer, _colorApplied, StringComparison.Ordinal))
            {
                return;
            }

            string old = _colorApplied;
            RecordColorUndo(() => _colorSet(old));

            _colorSet(_colorBuffer);
            _colorApplied = _colorBuffer;
        }
    }
}
