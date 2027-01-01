using System;
using System.Collections.Generic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>"新建配置"弹窗：搜索物品库、选中物品、配置颜色并添加自定义物品。</summary>
    internal static partial class VisionHelperUi
    {
        internal static bool AddItemModalOpen;

        private static readonly string[] AddScopes = { "综合", "物品名称", "ID" };

        private static string _addSearch = string.Empty;
        private static int _addScope;
        private static List<ItemCatalog.ItemRecord> _addResults = new List<ItemCatalog.ItemRecord>();
        private static bool _addSearched;
        private static ItemCatalog.ItemRecord _addSelected;
        private static string _addColor = "FFFFFF";
        private static bool _addColorInvalid;
        private static float _addScroll;
        private static bool _addDragging;
        private static readonly List<Action> AddUndoStack = new List<Action>(16);

        private static void OpenAddItemModal()
        {
            AddItemModalOpen = true;
            _addSearch = string.Empty;
            _addScope = 0;
            _addSearched = false;
            _addResults = new List<ItemCatalog.ItemRecord>();
            _addSelected = null;
            _addColor = Swatches[UnityEngine.Random.Range(0, Swatches.Length)];
            _addColorInvalid = false;
            _addScroll = 0f;
            AddUndoStack.Clear();

            ItemCatalog.EnsureLoaded();
        }

        private static void CloseAddItemModal()
        {
            AddItemModalOpen = false;
            AddUndoStack.Clear();
        }

        private static void DrawAddItemModal()
        {
            if (!AddItemModalOpen || Event.current == null)
            {
                return;
            }

            float panelW = U(720f);
            float panelH = U(430f);
            var panel = new Rect(_window.x + (W - panelW) * 0.5f, _window.y + (H - panelH) * 0.5f, panelW, panelH);

            DsSq(_window, 22f, new Color(0f, 0f, 0f, 0.55f), NWindow);

            DsSq(panel.x + U(2f), panel.y + U(8f), panelW, panelH, 20f, new Color(0f, 0f, 0f, 0.45f), NWindow);
            DsCard(panel, 20f, PanelBg, AppLine, NWindow);

            // 标题
            GUI.Label(new Rect(panel.x + U(20f), panel.y + U(14f), U(400f), U(30f)), "新建配置",
                Style(UInt(18f), TextPrimary, FontStyle.Bold));

            // 右上角：✕ 关闭 / ↺ 撤销 / ＋ 添加（从右往左）
            var closeRect = new Rect(panel.xMax - U(44f), panel.y + U(14f), U(26f), U(26f));
            var undoRect = new Rect(closeRect.x - U(34f), panel.y + U(14f), U(26f), U(26f));
            var addRect = new Rect(undoRect.x - U(34f), panel.y + U(14f), U(26f), U(26f));

            GUI.DrawTexture(closeRect, UiTextures.IconClose());
            GUI.DrawTexture(undoRect, UiTextures.IconUndo());
            GUI.DrawTexture(addRect, UiTextures.FromResource("plus.png"));

            if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
            {
                CloseAddItemModal();
                return;
            }

            if (GUI.Button(undoRect, GUIContent.none, GUIStyle.none))
            {
                UndoAddItem();
            }

            if (GUI.Button(addRect, GUIContent.none, GUIStyle.none))
            {
                TryAddCustomItem();
            }

            // 左栏：目标信息
            float leftX = panel.x + U(20f);
            float leftValueX = panel.x + U(128f);

            GUI.Label(new Rect(leftX, panel.y + U(58f), U(110f), U(22f)), "目标物品名称",
                Style(UInt(12f), TextSecondary));
            GUI.Label(new Rect(leftValueX, panel.y + U(58f), U(200f), U(22f)),
                _addSelected != null ? _addSelected.Name : "—", Style(UInt(12f), TextPrimary));

            GUI.Label(new Rect(leftX, panel.y + U(90f), U(110f), U(22f)), "目标物品ID",
                Style(UInt(12f), TextSecondary));
            GUI.Label(new Rect(leftValueX, panel.y + U(90f), U(230f), U(22f)),
                _addSelected != null ? _addSelected.Id : "—", Style(UInt(11f), TextPrimary));

            GUI.Label(new Rect(leftX, panel.y + U(122f), U(110f), U(22f)), "标记颜色",
                Style(UInt(12f), TextSecondary));

            var colorRect = new Rect(leftValueX, panel.y + U(120f), U(110f), U(26f));
            GUI.color = C(Color.white);
            GUI.DrawTexture(colorRect, UiTextures.RoundedColor((int)colorRect.width, (int)colorRect.height, UInt(5f),
                _addColorInvalid ? new Color(1f, 0.35f, 0.35f, 0.12f) : ControBg));
            GUI.color = C(Color.white);

            GUI.SetNextControlName("cas_add_color");
            string typedColor = GUI.TextField(
                new Rect(colorRect.x + U(6f), colorRect.y + U(2f), colorRect.width - U(12f), colorRect.height - U(4f)),
                _addColor ?? string.Empty,
                Style(UInt(12f), _addColorInvalid ? new Color(1f, 0.45f, 0.45f) : TextPrimary));

            if (!string.Equals(typedColor, _addColor, StringComparison.Ordinal))
            {
                _addColor = (typedColor ?? string.Empty).ToUpperInvariant();
                Color parsed;
                _addColorInvalid = !EnemyPageConfig.TryParseHex(_addColor, out parsed);
            }

            DrawColorPreview(new Rect(colorRect.xMax + U(8f), colorRect.y, U(26f), U(26f)), _addColor);

            // 左栏：36 色预设（12 × 3）
            float gridX = panel.x + U(20f);
            float gridY = panel.y + U(160f);
            float cell = U(24f);
            float gap = U(4f);

            for (int i = 0; i < Swatches.Length; i++)
            {
                int col = i % 12;
                int row = i / 12;
                var cellRect = new Rect(gridX + (cell + gap) * col, gridY + (cell + gap) * row, cell, cell);

                Color swatchColor;
                if (!EnemyPageConfig.TryParseHex(Swatches[i], out swatchColor))
                {
                    swatchColor = Color.white;
                }

                DsSq(cellRect, 6f, swatchColor, NSwatch);
                bool selected = string.Equals(_addColor, Swatches[i], StringComparison.OrdinalIgnoreCase);
                if (selected)
                {
                    DsSq(cellRect.x - U(2f), cellRect.y - U(2f), cellRect.width + U(4f), cellRect.height + U(4f), 8f,
                        Accent, NSwatch);
                    DsSq(cellRect.x, cellRect.y, cellRect.width, cellRect.height, 6f, swatchColor, NSwatch);
                }

                if (GUI.Button(cellRect, GUIContent.none, GUIStyle.none))
                {
                    string old = _addColor;
                    AddUndoStack.Add(() => _addColor = old);
                    _addColor = Swatches[i];
                    _addColorInvalid = false;
                }
            }

            DsLabel(gridX, gridY + U(88f), U(330f), U(16f),
                "点击色块选择颜色，或直接在左侧输入 HEX 颜色代码。", 9.5f, TextSecondary);

            // 右栏：搜索结果
            float rightX = panel.x + U(360f);
            float listTop = panel.y + U(54f);
            float listBottom = panel.y + U(352f);
            var listRect = new Rect(rightX, listTop, panel.width - U(380f), listBottom - listTop);

            GUI.color = C(Color.white);
            GUI.DrawTexture(listRect, UiTextures.RoundedColor((int)listRect.width, (int)listRect.height, UInt(6f),
                new Color(1f, 1f, 1f, 0.03f)));

            float rowH = U(44f);
            float contentHeight = _addResults.Count * rowH;
            float maxScroll = Mathf.Max(0f, contentHeight - listRect.height);

            Event e = Event.current;
            if (e != null && maxScroll > 0f && e.type == EventType.ScrollWheel && listRect.Contains(e.mousePosition))
            {
                _addScroll = Mathf.Clamp(_addScroll + e.delta.y * U(20f), 0f, maxScroll);
                e.Use();
            }

            _addScroll = Mathf.Clamp(_addScroll, 0f, maxScroll);

            GUI.BeginGroup(listRect);

            if (!_addSearched || _addResults.Count == 0)
            {
                GUI.Label(new Rect(0f, listRect.height * 0.5f - U(10f), listRect.width, U(20f)),
                    _addSearched ? "没有匹配的物品" : "输入关键字并点击搜索",
                    Style(UInt(11f), TextSecondary, FontStyle.Normal, TextAnchor.MiddleCenter));
            }
            else
            {
                for (int i = 0; i < _addResults.Count; i++)
                {
                    ItemCatalog.ItemRecord record = _addResults[i];
                    float rowY = i * rowH - _addScroll;
                    if (rowY + rowH < 0f || rowY > listRect.height)
                    {
                        continue;
                    }

                    var row = new Rect(0f, rowY, listRect.width, rowH);
                    bool selected = _addSelected != null && _addSelected.Id == record.Id;
                    bool hover = row.Contains(e != null ? e.mousePosition - new Vector2(listRect.x, listRect.y) : Vector2.zero);

                    if (selected || hover)
                    {
                        GUI.color = C(Color.white);
                        GUI.DrawTexture(row, UiTextures.RoundedColor((int)row.width, (int)row.height, UInt(4f),
                            new Color(1f, 1f, 1f, selected ? 0.10f : 0.05f)));
                    }

                    // 图标：优先外部图标目录，没有就用按 ID 生成的色块
                    var iconRect = new Rect(U(8f), rowY + U(8f), U(28f), U(28f));
                    GUI.DrawTexture(iconRect, UiTextures.FromResource("box.png"));

                    GUI.Label(new Rect(U(44f), rowY + U(4f), row.width - U(94f), U(20f)), record.Name,
                        Style(UInt(12f), TextPrimary));
                    GUI.Label(new Rect(U(44f), rowY + U(22f), row.width - U(94f), U(16f)), "ID: " + record.Id,
                        Style(UInt(9f), TextSecondary));

                    // 右侧选择圆圈：选中为实心
                    var circleRect = new Rect(row.width - U(34f), rowY + (rowH - U(22f)) * 0.5f, U(22f), U(22f));
                    GUI.Label(circleRect, selected ? "●" : "○",
                        Style(UInt(15f), selected ? Accent : TextSecondary, FontStyle.Normal, TextAnchor.MiddleCenter));

                    if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                    {
                        SelectItem(record);
                    }
                }
            }

            GUI.EndGroup();

            if (maxScroll > 0f)
            {
                float trackW = U(6f);
                var track = new Rect(listRect.xMax + U(6f), listTop, trackW, listRect.height);
                GUI.color = C(Color.white);
                GUI.DrawTexture(track, UiTextures.RoundedColor((int)trackW, (int)listRect.height, UInt(3f),
                    new Color(1f, 1f, 1f, 0.06f)));

                float thumbH = Mathf.Max(U(36f), listRect.height * (listRect.height / contentHeight));
                float thumbY = listTop + (listRect.height - thumbH) * (_addScroll / maxScroll);
                GUI.DrawTexture(new Rect(track.x, thumbY, trackW, thumbH),
                    UiTextures.RoundedColor((int)trackW, (int)thumbH, UInt(3f), new Color(1f, 1f, 1f, 0.32f)));

                if (e != null)
                {
                    var thumb = new Rect(track.x, thumbY, trackW, thumbH);
                    if (e.type == EventType.MouseDown && thumb.Contains(e.mousePosition))
                    {
                        _addDragging = true;
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp)
                    {
                        _addDragging = false;
                    }
                    else if (_addDragging && e.type == EventType.MouseDrag)
                    {
                        float ratio = (e.mousePosition.y - listTop - thumbH * 0.5f)
                                      / Mathf.Max(1f, listRect.height - thumbH);
                        _addScroll = Mathf.Clamp(ratio * maxScroll, 0f, maxScroll);
                        e.Use();
                    }
                }
            }

            // 底部：搜索范围 + 搜索框 + 放大镜
            float barY = panel.y + U(370f);

            Dropdown(new Rect(rightX, barY, U(96f), U(26f)), "addScope", AddScopes[Mathf.Clamp(_addScope, 0, 2)],
                AddScopes,
                v =>
                {
                    int index = Array.IndexOf(AddScopes, v);
                    _addScope = index < 0 ? 0 : index;
                    DoAddSearch();
                },
                null, true);

            var searchRect = new Rect(rightX + U(104f), barY, U(150f), U(26f));
            GUI.color = C(Color.white);
            GUI.DrawTexture(searchRect, UiTextures.RoundedColor((int)searchRect.width, (int)searchRect.height,
                UInt(5f), ControBg));
            GUI.color = C(Color.white);

            GUI.SetNextControlName("cas_add_search");
            _addSearch = GUI.TextField(
                new Rect(searchRect.x + U(6f), searchRect.y + U(2f), searchRect.width - U(12f), searchRect.height - U(4f)),
                _addSearch ?? string.Empty, Style(UInt(11f), TextSecondary));

            var searchBtn = new Rect(searchRect.xMax + U(8f), barY, U(26f), U(26f));
            GUI.DrawTexture(searchBtn, UiTextures.RoundedColor((int)searchBtn.width, (int)searchBtn.height,
                UInt(5f), ControBg));
            GUI.DrawTexture(new Rect(searchBtn.center.x - U(8f), searchBtn.center.y - U(8f), U(16f), U(16f)),
                UiTextures.FromResource("search.png"));

            if (GUI.Button(searchBtn, GUIContent.none, GUIStyle.none))
            {
                DoAddSearch();
            }

            // 点击面板外关闭
            if (e != null && e.type == EventType.MouseDown && !panel.Contains(e.mousePosition))
            {
                CloseAddItemModal();
            }
        }

        private static void SelectItem(ItemCatalog.ItemRecord record)
        {
            ItemCatalog.ItemRecord old = _addSelected;
            string oldColor = _addColor;

            AddUndoStack.Add(() =>
            {
                _addSelected = old;
                _addColor = oldColor;
            });

            _addSelected = record;

            // 默认随机取一个预设颜色
            _addColor = Swatches[UnityEngine.Random.Range(0, Swatches.Length)];
            _addColorInvalid = false;
        }

        private static void UndoAddItem()
        {
            if (AddUndoStack.Count == 0)
            {
                return;
            }

            Action revert = AddUndoStack[AddUndoStack.Count - 1];
            AddUndoStack.RemoveAt(AddUndoStack.Count - 1);
            revert();
        }

        private static void DoAddSearch()
        {
            _addResults = ItemCatalog.Search(_addSearch, _addScope);
            _addSearched = true;
            _addScroll = 0f;
            VisionHelperPlugin.Logger?.LogInfo("[物品库] 搜索 \"" + _addSearch + "\" -> " + _addResults.Count + " 条");
        }

        private static void TryAddCustomItem()
        {
            if (_addSelected == null)
            {
                return;
            }

            Color parsed;
            if (!EnemyPageConfig.TryParseHex(_addColor, out parsed))
            {
                _addColorInvalid = true;
                return;
            }

            CustomItemStore store = CustomItemStore.Current;
            if (store.Items == null)
            {
                store.Items = new List<CustomItemStore.CustomItem>();
            }

            store.Items.Add(new CustomItemStore.CustomItem
            {
                Id = _addSelected.Id,
                Name = _addSelected.Name,
                Color = _addColor,
                Visible = true
            });
            store.Save();

            VisionHelperPlugin.Logger?.LogInfo("[界面] 已添加自定义物品：" + _addSelected.Name + " (" + _addSelected.Id + ")");
            CloseAddItemModal();
        }
    }
}
