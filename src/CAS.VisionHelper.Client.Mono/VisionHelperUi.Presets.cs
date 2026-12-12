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

            GUI.color = C(new Color(0f, 0f, 0f, 0.45f));
            GUI.DrawTexture(_window, UiTextures.White);
            GUI.color = C(Color.white);

            GUI.DrawTexture(panel, UiTextures.RoundedColor((int)panelW, (int)panelH, UInt(10f),
                new Color(0.102f, 0.110f, 0.125f, 1f)));

            GUI.DrawTexture(new Rect(panel.x + U(16f), panel.y + U(14f), U(22f), U(22f)),
                UiTextures.FromResource("palette.png"));
            GUI.Label(new Rect(panel.x + U(46f), panel.y + U(8f), U(200f), U(34f)), "颜色配置",
                Style(UInt(16f), TextPrimary, FontStyle.Bold));

            var undoRect = new Rect(panel.xMax - U(82f), panel.y + U(12f), U(26f), U(26f));
            var closeRect = new Rect(panel.xMax - U(46f), panel.y + U(12f), U(26f), U(26f));

            GUI.DrawTexture(undoRect, UiTextures.IconUndo());
            GUI.DrawTexture(closeRect, UiTextures.IconClose());

            if (GUI.Button(undoRect, GUIContent.none, GUIStyle.none))
            {
                UndoColor();
            }

            if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
            {
                CloseColorModal();
                return;
            }

            GUI.Label(new Rect(panel.x + U(18f), panel.y + U(58f), U(90f), U(24f)), "目标标记",
                Style(UInt(12f), TextSecondary));
            GUI.Label(new Rect(panel.x + U(112f), panel.y + U(58f), U(240f), U(24f)),
                _colorDisplayName, Style(UInt(14f), TextPrimary));

            GUI.Label(new Rect(panel.x + U(18f), panel.y + U(90f), U(90f), U(24f)), "目标颜色",
                Style(UInt(12f), TextSecondary));

            var inputRect = new Rect(panel.x + U(112f), panel.y + U(88f), U(120f), U(28f));
            GUI.color = C(Color.white);
            GUI.DrawTexture(inputRect, UiTextures.RoundedColor((int)inputRect.width, (int)inputRect.height, UInt(5f),
                _colorInvalid ? new Color(1f, 0.35f, 0.35f, 0.12f) : ControBg));

            GUIStyle inputStyle = Style(UInt(12f), _colorInvalid ? new Color(1f, 0.45f, 0.45f) : TextPrimary);
            GUI.SetNextControlName("cas_color_hex");
            string typed = GUI.TextField(
                new Rect(inputRect.x + U(8f), inputRect.y + U(2f), inputRect.width - U(16f), inputRect.height - U(4f)),
                _colorBuffer ?? string.Empty, inputStyle);

            if (!string.Equals(typed, _colorBuffer, StringComparison.Ordinal))
            {
                _colorBuffer = (typed ?? string.Empty).ToUpperInvariant();
                ApplyColorBuffer();
            }

            DrawColorPreview(new Rect(inputRect.xMax + U(8f), inputRect.y, U(28f), U(28f)), _colorBuffer);

            float gridX = panel.x + U(18f);
            float gridY = panel.y + U(134f);
            float cell = U(48f);
            float gap = U(8f);

            for (int i = 0; i < Swatches.Length; i++)
            {
                int col = i % 6;
                int rowIndex = i / 6;
                var cellRect = new Rect(gridX + (cell + gap) * col, gridY + (cell + gap) * rowIndex, cell, cell);

                Color swatchColor;
                if (!EnemyPageConfig.TryParseHex(Swatches[i], out swatchColor))
                {
                    swatchColor = Color.white;
                }

                GUI.color = C(Color.white);
                GUI.DrawTexture(cellRect, UiTextures.RoundedColor((int)cell, (int)cell, UInt(5f), swatchColor));

                if (GUI.Button(cellRect, GUIContent.none, GUIStyle.none))
                {
                    ApplySwatch(Swatches[i]);
                }
            }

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
