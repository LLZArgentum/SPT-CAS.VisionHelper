using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>物品标记预设配置页 / 自定义物品配置页。</summary>
    internal static partial class VisionHelperUi
    {
        private const int PageItemPreset = 6;
        private const int PageItemCustom = 7;

        private static readonly List<Action> ItemPresetUndoStack = new List<Action>(16);

        private static string _itemSearch = string.Empty;
        private static float _customScroll;
        private static string _customFilter = string.Empty;

        private static void RecordItemPresetUndo(Action revert)
        {
            if (revert != null)
            {
                ItemPresetUndoStack.Add(revert);
            }
        }

        private static void UndoItemPreset()
        {
            if (ItemPresetUndoStack.Count == 0)
            {
                return;
            }

            Action revert = ItemPresetUndoStack[ItemPresetUndoStack.Count - 1];
            ItemPresetUndoStack.RemoveAt(ItemPresetUndoStack.Count - 1);
            revert();
        }

        // ------------------------------------------------------------------ 物品预设配置

        private static void DrawItemPresetPage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            GUI.DrawTexture(new Rect(x, y + U(26f), U(32f), U(32f)), UiTextures.FromResource("preset.png"));
            GUI.Label(new Rect(x + U(42f), y + U(24f), U(620f), U(34f)), "物品标记预设配置",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));
            GUI.Label(new Rect(x + U(44f), y + U(58f), U(560f), U(20f)), "配置物品标记预设",
                Style(UInt(11f), TextSecondary));

            ItemPageConfig config = ItemPageConfig.Current;
            float rowY = y + U(104f);
            float cardW = W - ContentX - RightPad;
            float rowH = U(60f);
            float step = rowH + U(10f);

            for (int i = 0; i < ItemPageConfig.CategoryKeys.Length; i++)
            {
                string key = ItemPageConfig.CategoryKeys[i];
                ItemPageConfig.CategoryPreset preset = config.GetCategory(key);
                bool available = ItemPageConfig.IsCategoryAvailable(key);

                var row = new Rect(x, rowY + step * i, cardW, rowH);

                GUI.color = C(Color.white);
                GUI.DrawTexture(row, UiTextures.RoundedColor((int)cardW, (int)rowH, UInt(8f),
                    new Color(1f, 1f, 1f, 0.04f)));

                string displayName = ItemPageConfig.CategoryName(key) + (available ? string.Empty : "（暂不可用）");
                GUI.Label(new Rect(row.x + U(16f), row.y, U(520f), rowH),
                    displayName, Style(UInt(15f), available ? TextPrimary : Dim(TextPrimary)));

                float toggleW = U(44f);
                var track = new Rect(row.xMax - U(16f) - toggleW, row.y + (rowH - U(24f)) * 0.5f, toggleW, U(24f));
                var swatch = new Rect(track.x - U(14f) - U(26f), row.y + (rowH - U(26f)) * 0.5f, U(26f), U(26f));

                Color color = ItemPageConfig.CategoryColor(key, Color.white);

                GUI.color = C(available ? Color.white : new Color(1f, 1f, 1f, 0.35f));
                GUI.DrawTexture(swatch, UiTextures.RoundedColor((int)swatch.width, (int)swatch.height, UInt(4f), color));
                GUI.color = C(Divider);
                GUI.DrawTexture(new Rect(swatch.x, swatch.yMax - Mathf.Max(1f, U(1f)), swatch.width,
                    Mathf.Max(1f, U(1f))), UiTextures.White);
                GUI.color = C(Color.white);

                if (available && !_inputBlocked && !_closing && GUI.Button(swatch, GUIContent.none, GUIStyle.none))
                {
                    OpenItemColorModal(key);
                }

                if (ToggleSwitch("itemCategory_" + key, track, preset.Visible, ColorModalOpen || _closing || !available))
                {
                    bool oldVisible = preset.Visible;
                    RecordItemPresetUndo(() =>
                    {
                        preset.Visible = oldVisible;
                        config.Save();
                    });

                    preset.Visible = !oldVisible;
                    config.Save();
                }
            }
        }

        // ------------------------------------------------------------------ 自定义物品配置

        private static void DrawItemCustomPage()
        {
            float x = _window.x + ContentX;
            float y = _window.y;

            GUI.DrawTexture(new Rect(x, y + U(26f), U(32f), U(32f)), UiTextures.FromResource("box.png"));
            GUI.Label(new Rect(x + U(42f), y + U(24f), U(620f), U(34f)), "自定义物品配置",
                Style(UInt(22f), TextPrimary, FontStyle.Bold));
            GUI.Label(new Rect(x + U(44f), y + U(58f), U(560f), U(20f)), "配置自定义物品标记",
                Style(UInt(11f), TextSecondary));

            ItemPageConfig config = ItemPageConfig.Current;

            // 列表区域：底部工具条贴窗口底，列表自动撑满剩余空间
            float barY = _window.y + H - U(52f);
            float listTop = y + U(96f);
            float listBottom = barY - U(18f);
            var listRect = new Rect(x, listTop, W - ContentX - RightPad, listBottom - listTop);

            GUI.color = C(Color.white);
            GUI.DrawTexture(listRect, UiTextures.RoundedColor((int)listRect.width, (int)listRect.height,
                UInt(8f), new Color(1f, 1f, 1f, 0.03f)));

            DrawCustomItemList(listRect, config);

            // 排序 + 搜索（贴底）
            GUI.Label(new Rect(x, barY, U(84f), U(26f)), "排序方式", Style(UInt(11f), TextSecondary));

            Dropdown(new Rect(x + U(96f), barY, U(170f), U(26f)), "itemSort",
                NormalizeSortMode(config.SortMode), ItemPageConfig.SortModes,
                v =>
                {
                    string oldMode = config.SortMode;
                    RecordUndo(() =>
                    {
                        config.SortMode = oldMode;
                        config.Save();
                    });

                    config.SortMode = NormalizeSortMode(v);
                    config.Save();
                },
                null, true);

            var searchRect = new Rect(x + U(290f), barY, U(300f), U(26f));
            GUI.color = C(Color.white);
            GUI.DrawTexture(searchRect, UiTextures.RoundedColor((int)searchRect.width, (int)searchRect.height,
                UInt(5f), ControBg));
            GUI.color = C(Color.white);

            GUI.SetNextControlName("cas_item_search");
            _itemSearch = GUI.TextField(
                new Rect(searchRect.x + U(8f), searchRect.y + U(2f), searchRect.width - U(16f), searchRect.height - U(4f)),
                _itemSearch ?? string.Empty, Style(UInt(11f), TextSecondary));

            var searchButton = new Rect(searchRect.xMax + U(10f), barY, U(26f), U(26f));
            var addButton = new Rect(searchButton.xMax + U(10f), barY, U(26f), U(26f));

            GUI.DrawTexture(searchButton, UiTextures.RoundedColor((int)searchButton.width, (int)searchButton.height,
                UInt(5f), ControBg));
            GUI.DrawTexture(new Rect(searchButton.center.x - U(8f), searchButton.center.y - U(8f), U(16f), U(16f)),
                UiTextures.FromResource("search.png"));

            GUI.DrawTexture(addButton, UiTextures.RoundedColor((int)addButton.width, (int)addButton.height,
                UInt(5f), ControBg));
            GUI.DrawTexture(new Rect(addButton.center.x - U(8f), addButton.center.y - U(8f), U(16f), U(16f)),
                UiTextures.FromResource("plus.png"));

            if (!_inputBlocked && !_closing && GUI.Button(searchButton, GUIContent.none, GUIStyle.none))
            {
                _customFilter = (_itemSearch ?? string.Empty).Trim();
                _customScroll = 0f;
                VisionHelperPlugin.LogSource?.LogInfo("[界面] 搜索自定义物品：" + _customFilter);
            }

            if (!_inputBlocked && !_closing && GUI.Button(addButton, GUIContent.none, GUIStyle.none))
            {
                OpenAddItemModal();
            }
        }

        private static void DrawCustomItemList(Rect listRect, ItemPageConfig config)
        {
            var items = new List<CustomItemStore.CustomItem>(
                CustomItemStore.Current.Items ?? new List<CustomItemStore.CustomItem>());

            string query = (_customFilter ?? string.Empty).Trim();
            if (query.Length > 0)
            {
                items = items.FindAll(item =>
                    (item.Name != null && item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (item.Id != null && item.Id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            string mode = NormalizeSortMode(config.SortMode);
            bool byId = mode.StartsWith("ID", StringComparison.Ordinal);
            bool desc = mode.EndsWith("Z-A）", StringComparison.Ordinal) || mode.EndsWith("Z-A)", StringComparison.Ordinal);

            items.Sort((a, b) =>
            {
                string left = byId ? a.Id : a.Name;
                string right = byId ? b.Id : b.Name;
                int result = string.Compare(left ?? string.Empty, right ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
                return desc ? -result : result;
            });

            if (items.Count == 0)
            {
                GUI.Label(new Rect(listRect.x + U(16f), listRect.center.y - U(10f), listRect.width - U(32f), U(20f)),
                    query.Length > 0 ? "没有匹配的自定义物品" : "暂无自定义物品",
                    Style(UInt(12f), TextSecondary, FontStyle.Normal, TextAnchor.MiddleCenter));
                return;
            }

            float rowH = U(52f);
            float contentHeight = items.Count * rowH;
            float maxScroll = Mathf.Max(0f, contentHeight - listRect.height);

            Event e = Event.current;
            if (e != null && maxScroll > 0f && e.type == EventType.ScrollWheel && listRect.Contains(e.mousePosition))
            {
                _customScroll = Mathf.Clamp(_customScroll + e.delta.y * U(20f), 0f, maxScroll);
                e.Use();
            }

            _customScroll = Mathf.Clamp(_customScroll, 0f, maxScroll);

            GUI.BeginGroup(listRect);

            for (int i = 0; i < items.Count; i++)
            {
                CustomItemStore.CustomItem item = items[i];
                float rowY = i * rowH - _customScroll;
                if (rowY + rowH < 0f || rowY > listRect.height)
                {
                    continue;
                }

                var row = new Rect(0f, rowY, listRect.width, rowH);

                GUI.color = C(Color.white);
                GUI.DrawTexture(new Rect(U(10f), rowY + U(8f), U(32f), U(32f)),
                    UiTextures.RoundedColor(UInt(32f), UInt(32f), UInt(4f), BadgeBg));

                GUI.DrawTexture(new Rect(U(16f), rowY + U(14f), U(20f), U(20f)), UiTextures.FromResource("box.png"));


                GUI.Label(new Rect(U(52f), rowY + U(6f), row.width - U(140f), U(20f)),
                    string.IsNullOrEmpty(item.Name) ? item.Id : item.Name, Style(UInt(13f), TextPrimary));
                GUI.Label(new Rect(U(52f), rowY + U(26f), row.width - U(140f), U(16f)),
                    "ID: " + item.Id, Style(UInt(9f), TextSecondary));

                // 右侧：删除 × / 颜色格 / 显示开关
                float toggleW = U(40f);
                var track = new Rect(row.width - U(14f) - toggleW, rowY + (rowH - U(22f)) * 0.5f, toggleW, U(22f));
                var swatch = new Rect(track.x - U(10f) - U(24f), rowY + (rowH - U(24f)) * 0.5f, U(24f), U(24f));
                var deleteRect = new Rect(swatch.x - U(10f) - U(18f), rowY + (rowH - U(18f)) * 0.5f, U(18f), U(18f));

                GUI.DrawTexture(new Rect(deleteRect.center.x - U(7f), deleteRect.center.y - U(7f), U(14f), U(14f)),
                    UiTextures.IconClose());
                if (GUI.Button(deleteRect, GUIContent.none, GUIStyle.none))
                {
                    List<CustomItemStore.CustomItem> store = CustomItemStore.Current.Items;
                    int index = store.IndexOf(item);
                    store.Remove(item);
                    CustomItemStore.Current.Save();

                    RecordUndo(() =>
                    {
                        if (index >= 0 && index <= store.Count)
                        {
                            store.Insert(index, item);
                        }
                        else
                        {
                            store.Add(item);
                        }

                        CustomItemStore.Current.Save();
                    });
                }

                Color itemColor;
                if (!EnemyPageConfig.TryParseHex(item.Color, out itemColor))
                {
                    itemColor = Color.white;
                }

                GUI.color = C(Color.white);
                GUI.DrawTexture(swatch, UiTextures.RoundedColor((int)swatch.width, (int)swatch.height, UInt(4f), itemColor));
                GUI.color = C(Divider);
                GUI.DrawTexture(new Rect(swatch.x, swatch.yMax - Mathf.Max(1f, U(1f)), swatch.width,
                    Mathf.Max(1f, U(1f))), UiTextures.White);
                GUI.color = C(Color.white);

                if (!_inputBlocked && !_closing && GUI.Button(swatch, GUIContent.none, GUIStyle.none))
                {
                    OpenCustomItemColorModal(item, CustomItemStore.Current);
                }

                if (ToggleSwitch("customItem_" + item.Id, track, item.Visible, _closing))
                {
                    bool oldVisible = item.Visible;
                    RecordUndo(() =>
                    {
                        item.Visible = oldVisible;
                        CustomItemStore.Current.Save();
                    });

                    item.Visible = !oldVisible;
                    CustomItemStore.Current.Save();
                }

                GUI.color = C(Divider);
                GUI.DrawTexture(new Rect(U(10f), rowY + rowH - Mathf.Max(1f, U(1f)),
                    row.width - U(20f), Mathf.Max(1f, U(1f))), UiTextures.White);
                GUI.color = C(Color.white);
            }

            GUI.EndGroup();

            if (maxScroll > 0f)
            {
                float trackW = U(6f);
                var track = new Rect(listRect.xMax + U(4f), listRect.y, trackW, listRect.height);
                GUI.color = C(Color.white);
                GUI.DrawTexture(track, UiTextures.RoundedColor((int)trackW, (int)listRect.height, UInt(3f),
                    new Color(1f, 1f, 1f, 0.06f)));

                float thumbH = Mathf.Max(U(36f), listRect.height * (listRect.height / contentHeight));
                float thumbY = listRect.y + (listRect.height - thumbH) * (_customScroll / maxScroll);
                GUI.DrawTexture(new Rect(track.x, thumbY, trackW, thumbH),
                    UiTextures.RoundedColor((int)trackW, (int)thumbH, UInt(3f), new Color(1f, 1f, 1f, 0.32f)));
            }
            else
            {
                _customScroll = 0f;
            }
        }

        private static string NormalizeSortMode(string value)
        {
            foreach (string mode in ItemPageConfig.SortModes)
            {
                if (string.Equals(value, mode, StringComparison.Ordinal))
                {
                    return mode;
                }
            }

            return ItemPageConfig.SortModes[0];
        }
    }
}
