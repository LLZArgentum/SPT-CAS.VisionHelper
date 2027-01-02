using System;
using System.Collections.Generic;
using EFT.Interactive;
using EFT.InventoryLogic;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 「标记含目标物品的容器」的场景容器索引与内容扫描：
    ///   · 每个战局只扫描一次场景中的 <see cref="LootableContainer"/>，缓存 Transform 与位置；
    ///   · 每 0.2 秒的刷新节拍只重新读取少量（预算 24 个）玩家附近容器的内容，
    ///     结果缓存在每个容器的模板集合里，避免"全部打开开关"时一次性遍历整个地图的箱子；
    ///   · 容器被搜空 / 物品被拿走时，下一次轮到它重新扫描后标记自然消失。
    /// </summary>
    internal sealed class ContainerLootScanner
    {
        internal sealed class Entry
        {
            internal LootableContainer Container;
            internal Transform Transform;
            internal Vector3 Position;
            internal string Key;
            internal readonly HashSet<string> Templates = new HashSet<string>(StringComparer.Ordinal);
            internal float NextScanAt;
            internal bool Scanned;
        }

        private const int ScanBudgetPerTick = 24;
        private const float NearInterval = 0.9f;
        private const float FarInterval = 2.2f;
        private const float NearDistance = 35f;

        private readonly List<Entry> _entries = new List<Entry>(256);
        private int _cursor;
        private bool _indexed;
        private int _worldId;

        internal List<Entry> Entries => _entries;

        internal bool Indexed => _indexed;

        internal void Reset()
        {
            _entries.Clear();
            _cursor = 0;
            _indexed = false;
            _worldId = 0;
        }

        internal void ResetForWorld(int worldId)
        {
            if (_indexed && _worldId == worldId)
            {
                return;
            }

            Reset();
            _worldId = worldId;
        }

        private void Index()
        {
            _indexed = true;
            _entries.Clear();
            _cursor = 0;

            float start = Time.realtimeSinceStartup;
            LootableContainer[] all;
            try
            {
                all = UnityEngine.Object.FindObjectsOfType<LootableContainer>(true);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogWarning("[容器标记] 扫描场景容器失败：" + ex.Message);
                return;
            }

            if (all == null)
            {
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < all.Length; i++)
            {
                LootableContainer container = all[i];
                if (container == null)
                {
                    continue;
                }

                Transform tr = null;
                Vector3 pos = Vector3.zero;
                string key = null;
                try
                {
                    tr = container.transform;
                    if (tr == null)
                    {
                        continue;
                    }

                    pos = tr.position;
                    string id = container.Id;
                    if (!string.IsNullOrEmpty(id))
                    {
                        key = id;
                    }
                }
                catch
                {
                    continue;
                }

                if (string.IsNullOrEmpty(key))
                {
                    try
                    {
                        key = "inst:" + container.GetInstanceID();
                    }
                    catch
                    {
                        continue;
                    }
                }

                if (!seen.Add(key))
                {
                    continue;
                }

                _entries.Add(new Entry
                {
                    Container = container,
                    Transform = tr,
                    Position = pos,
                    Key = key,
                    NextScanAt = 0f,
                    Scanned = false
                });
            }

            double ms = (Time.realtimeSinceStartup - start) * 1000.0;
            VisionHelperPlugin.Logger?.LogInfo($"[容器标记] 已索引场景容器 {_entries.Count} 个（耗时 {ms:0.0}ms）");
        }

        /// <summary>
        /// 推进一轮扫描：在预算内重新读取附近容器的内容，并更新每个容器的模板集合。
        /// </summary>
        internal void Tick(Vector3 mePos, float now, float maxDistance)
        {
            if (!_indexed)
            {
                Index();
                if (!_indexed || _entries.Count == 0)
                {
                    return;
                }
            }

            int count = _entries.Count;
            if (count == 0)
            {
                return;
            }

            float reach = maxDistance + 1.5f;
            float reachSq = reach * reach;
            int processed = 0;
            int examined = 0;

            while (examined < count && processed < ScanBudgetPerTick)
            {
                int idx = (_cursor + examined) % count;
                examined++;
                Entry entry = _entries[idx];
                if (entry == null)
                {
                    continue;
                }

                Transform tr = entry.Transform;
                if (tr == null)
                {
                    // 容器已被销毁：清空内容，标记也随之消失
                    if (entry.Templates.Count > 0)
                    {
                        entry.Templates.Clear();
                    }

                    entry.Scanned = false;
                    continue;
                }

                float dx = entry.Position.x - mePos.x;
                float dy = entry.Position.y - mePos.y;
                float dz = entry.Position.z - mePos.z;
                float distSq = dx * dx + dy * dy + dz * dz;
                if (distSq > reachSq)
                {
                    if (entry.Templates.Count > 0)
                    {
                        entry.Templates.Clear();
                    }

                    entry.Scanned = false;
                    continue;
                }

                if (now < entry.NextScanAt)
                {
                    continue;
                }

                ScanEntry(entry);
                float dist = distSq > 0f ? Mathf.Sqrt(distSq) : 0f;
                entry.NextScanAt = now + (dist <= NearDistance ? NearInterval : FarInterval);
                processed++;
            }

            if (examined > 0)
            {
                _cursor = (_cursor + examined) % count;
            }
        }

        private static void ScanEntry(Entry entry)
        {
            entry.Scanned = true;
            entry.Templates.Clear();

            try
            {
                LootableContainer container = entry.Container;
                if (container == null)
                {
                    return;
                }

                ItemController owner = container.ItemOwner;
                if (owner == null)
                {
                    return;
                }

                Item rootItem = owner.RootItem;
                if (rootItem == null)
                {
                    return;
                }

                CompoundItem root = rootItem.TryCast<CompoundItem>();
                if (root == null)
                {
                    return;
                }

                CollectTemplates(root, entry.Templates, 0);
            }
            catch
            {
                // 单个容器读取失败不影响其它容器
                entry.Templates.Clear();
            }
        }

        private static void CollectTemplates(CompoundItem compound, HashSet<string> into, int depth)
        {
            if (compound == null || depth > 2)
            {
                return;
            }

            IEnumerable<IContainer> containers;
            try
            {
                containers = compound.Containers;
            }
            catch
            {
                return;
            }

            if (containers == null)
            {
                return;
            }

            foreach (IContainer container in containers)
            {
                if (container == null)
                {
                    continue;
                }

                IEnumerable<Item> items;
                try
                {
                    items = container.Items;
                }
                catch
                {
                    continue;
                }

                if (items == null)
                {
                    continue;
                }

                foreach (Item item in items)
                {
                    if (item == null)
                    {
                        continue;
                    }

                    string templateId = null;
                    try
                    {
                        templateId = item.StringTemplateId;
                    }
                    catch
                    {
                        templateId = null;
                    }

                    if (string.IsNullOrEmpty(templateId))
                    {
                        try
                        {
                            templateId = item.TemplateId.ToString();
                        }
                        catch
                        {
                            templateId = null;
                        }
                    }

                    if (!string.IsNullOrEmpty(templateId))
                    {
                        into.Add(templateId);
                    }

                    CompoundItem nested = item.TryCast<CompoundItem>();
                    if (nested != null)
                    {
                        CollectTemplates(nested, into, depth + 1);
                    }
                }
            }
        }
    }
}
