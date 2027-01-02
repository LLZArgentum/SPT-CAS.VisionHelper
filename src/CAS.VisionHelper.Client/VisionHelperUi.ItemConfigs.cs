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

        private static string _customDeleteId;
        private static float _customDeleteUntil;

        private static void DrawItemCustomPage()
        {
            ItemPageConfig config = ItemPageConfig.Current;
            int count = CustomItemStore.Current.Items != null ? CustomItemStore.Current.Items.Count : 0;

            DrawTopBar("画面标记", "自定义物品配置", count + " 个物品", count > 0);
            float x = DsContentX;
            float y = DrawPageTitle("自定义物品配置", "增删自定义标记物品，配置颜色与显示开关", "box.png", false);
            float windowBottom = _window.y + H - U(18f);
            float barH = U(32f);
            float barY = windowBottom - barH;
            float listBottom = barY - U(10f);
            float listH = Mathf.Max(U(120f), listBottom - y);
            var listRect = new Rect(x, y, DsContentW, listH);
            DsCard(listRect, 14f, PanelBg, Divider, NCard);

            DrawCustomItemList(listRect, config);

            // 底部工具条：排序 + 搜索 + 新建
            DsLabel(x, barY, U(56f), barH, "排序方式", 10f, TextSecondary);
            Dropdown(new Rect(x + U(62f), barY, U(150f), barH), "itemSort", NormalizeSortMode(config.SortMode),
                ItemPageConfig.SortModes,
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

            float searchX = x + U(226f);
            float searchW = DsContentW - U(226f) - U(30f) - U(8f) - U(8f) - U(76f);
            var searchRect = new Rect(searchX, barY, searchW, barH);
            string typed = DsSearchField(searchRect, "cas_item_search", _itemSearch, "搜索名称或 ID");
            if (!string.Equals(typed, _itemSearch, StringComparison.Ordinal))
            {
                _itemSearch = typed;
            }

            bool searchEnter = Event.current != null && Event.current.type == EventType.KeyDown
                               && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                               && GUI.GetNameOfFocusedControl() == "cas_item_search";
            var searchButton = new Rect(searchRect.xMax + U(8f), barY, U(30f), barH);
            if (DsIconButton(searchButton, "search.png", 9f, false, false, 0.50f, "搜索（Enter）") || searchEnter)
            {
                _customFilter = (_itemSearch ?? string.Empty).Trim();
                _customScroll = 0f;
                if (searchEnter && Event.current != null)
                {
                    Event.current.Use();
                }
            }

            var addButton = new Rect(searchButton.xMax + U(8f), barY, U(76f), barH);
            if (DsButton(addButton, "新建", true, _closing || _inputBlocked, "plus.png", 9f))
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
                float cx = listRect.x + listRect.width * 0.5f;
                float cy = listRect.center.y;
                var icon = new Rect(cx - U(22f), cy - U(52f), U(44f), U(44f));
                DsIconBadge(icon, "box.png", AccentSoft, Accent, 13f, NControl, 0.50f);
                DsLabel(listRect.x, cy - U(2f), listRect.width, U(20f),
                    query.Length > 0 ? "没有匹配的自定义物品" : "暂无自定义物品", 12f, TextPrimary, true,
                    TextAnchor.MiddleCenter);
                DsLabel(listRect.x, cy + U(22f), listRect.width, U(18f),
                    query.Length > 0 ? "尝试修改搜索关键字。" : "点击「新建」添加需要单独标记的物品。", 10f,
                    TextSecondary, false, TextAnchor.MiddleCenter);
                if (query.Length == 0)
                {
                    var btn = new Rect(cx - U(80f), cy + U(52f), U(160f), U(32f));
                    if (DsButton(btn, "新建自定义物品", true, _closing || _inputBlocked, "plus.png", 10f))
                    {
                        OpenAddItemModal();
                    }
                }

                return;
            }

            float rowH = U(56f);
            float contentHeight = items.Count * rowH;
            float maxScroll = Mathf.Max(0f, contentHeight - listRect.height);

            Event e = Event.current;
            if (e != null && maxScroll > 0f && e.type == EventType.ScrollWheel && listRect.Contains(e.mousePosition))
            {
                _customScroll = Mathf.Clamp(_customScroll + e.delta.y * U(20f), 0f, maxScroll);
                e.Use();
            }

            _customScroll = Mathf.Clamp(_customScroll, 0f, maxScroll);

            float viewPadX = U(1f);
            float viewW = listRect.width - viewPadX * 2f;
            float viewH = listRect.height - U(2f);
            var viewport = new Rect(listRect.x + viewPadX, listRect.y + U(1f), viewW, viewH);
            Vector2 mouseGroup = e != null ? e.mousePosition - new Vector2(viewport.x, viewport.y) : new Vector2(-1f, -1f);

            GUI.BeginGroup(viewport);
            try
            {
                for (int i = 0; i < items.Count; i++)
                {
                    CustomItemStore.CustomItem item = items[i];
                    float rowY = i * rowH - _customScroll;
                    if (rowY + rowH < 0f || rowY > viewH)
                    {
                        continue;
                    }

                    var row = new Rect(0f, rowY, viewW, rowH);
                    bool hover = row.Contains(mouseGroup);
                    if (hover)
                    {
                        DsFill(row, new Color(1f, 1f, 1f, 0.025f));
                    }

                    var iconRect = new Rect(U(12f), rowY + U(12f), U(32f), U(32f));
                    DsIconBadge(iconRect, "box.png", Surface3, TextSecondary, 8f, NControl, 0.50f);

                    DsLabel(U(54f), rowY + U(9f), viewW - U(250f), U(20f),
                        string.IsNullOrEmpty(item.Name) ? item.Id : item.Name, 12f, TextPrimary, true, TextAnchor.MiddleLeft,
                        false, true);
                    DsLabel(U(54f), rowY + U(30f), viewW - U(250f), U(16f), "ID: " + item.Id, 9f, TextSecondary,
                        false, TextAnchor.MiddleLeft, true, true);

                    // 右侧：删除 × / 颜色格 / 容器标记开关（箱子图标） / 显示开关
                    float toggleW = U(40f);
                    var track = new Rect(viewW - U(14f) - toggleW, rowY + (rowH - U(22f)) * 0.5f, toggleW, U(22f));
                    var containerRect = new Rect(track.x - U(8f) - U(26f), rowY + (rowH - U(26f)) * 0.5f, U(26f),
                        U(26f));
                    var swatch = new Rect(containerRect.x - U(8f) - U(24f), rowY + (rowH - U(24f)) * 0.5f, U(24f), U(24f));
                    var deleteRect = new Rect(swatch.x - U(8f) - U(22f), rowY + (rowH - U(22f)) * 0.5f, U(22f), U(22f));

                    bool confirm = string.Equals(_customDeleteId, item.Id, StringComparison.Ordinal)
                                   && Time.unscaledTime < _customDeleteUntil;
                    bool delHover = deleteRect.Contains(mouseGroup);
                    if (confirm)
                    {
                        DsSq(deleteRect, 6f, new Color(Danger.r, Danger.g, Danger.b, 0.16f), NControl);
                    }
                    else if (delHover)
                    {
                        DsSq(deleteRect, 6f, HoverBg, NControl);
                    }

                    DsIcon(deleteRect.center.x - U(7f), deleteRect.center.y - U(7f), U(14f), "close.png",
                        confirm ? Danger : (delHover ? TextPrimary : TextSecondary));

                    if (!_closing && !_inputBlocked && GUI.Button(deleteRect, GUIContent.none, GUIStyle.none))
                    {
                        if (confirm)
                        {
                            List<CustomItemStore.CustomItem> store = CustomItemStore.Current.Items;
                            int index = store.IndexOf(item);
                            store.Remove(item);
                            CustomItemStore.Current.Save();
                            _customDeleteId = null;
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
                        else
                        {
                            _customDeleteId = item.Id;
                            _customDeleteUntil = Time.unscaledTime + 2.5f;
                        }
                    }

                    Color itemColor;
                    if (!EnemyPageConfig.TryParseHex(item.Color, out itemColor))
                    {
                        itemColor = Color.white;
                    }

                    DsSq(swatch, 7f, itemColor, NSwatch);
                    if (!_closing && !_inputBlocked && GUI.Button(swatch, GUIContent.none, GUIStyle.none))
                    {
                        OpenCustomItemColorModal(item, CustomItemStore.Current);
                    }

                    if (DsSwitch("customItem_" + item.Id, track, item.Visible, _closing))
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

                    // 箱子图标：标记含该自定义物品的容器（默认关闭，需先打开显示开关）
                    if (DsRowIconButton(containerRect, "box.png", item.ContainerVisible, !item.Visible,
                        item.Visible ? "标记含目标物品的容器（箱子）" : "请先打开该物品的显示开关",
                        new Vector2(viewport.x, viewport.y)))
                    {
                        bool oldContainer = item.ContainerVisible;
                        RecordUndo(() =>
                        {
                            item.ContainerVisible = oldContainer;
                            CustomItemStore.Current.Save();
                        });
                        item.ContainerVisible = !oldContainer;
                        CustomItemStore.Current.Save();
                        VisionHelperPlugin.Logger?.LogInfo(
                            $"[自定义物品] {(item.ContainerVisible ? "开启" : "关闭")}容器标记：{item.Name}（{item.Id}）");
                    }

                    DsLine(U(12f), viewW - U(12f), rowY + rowH - U(1f), Divider);
                }
            }
            finally
            {
                GUI.EndGroup();
            }

            if (maxScroll > 0f)
            {
                float trackW = U(3f);
                float trackX = listRect.xMax - U(9f);
                float trackY = listRect.y + U(4f);
                float trackH = listRect.height - U(8f);
                DsSq(trackX, trackY, trackW, trackH, 1.5f, new Color(1f, 1f, 1f, 0.06f), 2f);
                float thumbH = Mathf.Max(U(30f), trackH * (listRect.height / contentHeight));
                float thumbY = trackY + (trackH - thumbH) * (_customScroll / maxScroll);
                DsSq(trackX, thumbY, trackW, thumbH, 1.5f, new Color(1f, 1f, 1f, 0.32f), 2f);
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
