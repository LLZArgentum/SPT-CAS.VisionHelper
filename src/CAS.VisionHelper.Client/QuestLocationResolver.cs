using System;
using System.Collections.Generic;
using EFT;
using UnityEngine;

namespace CAS.VisionHelper.Client
{
    /// <summary>一个可直接绘制的位置：进行中任务的条件 + 场景里匹配到的区域触发器。</summary>
    internal sealed class QuestLocationPlacement
    {
        internal string QuestId;
        internal string QuestName;
        internal string Info;
        internal bool Story;
        internal string ZoneId;
        internal string ConditionId;
        internal Transform Anchor;
        internal string Key;
    }

    /// <summary>任务物品的归属：主线剧情显示章节名，支线显示任务名。</summary>
    internal sealed class QuestItemOwnerInfo
    {
        internal string Name;
        internal bool Story;

        /// <summary>
        /// 要求该物品的全部任务（仅"任务需求物品"映射会填充）。
        /// 用于「任务管理」按支线任务开关标记：禁用某个任务后，仍显示其它启用任务 / 主线剧情的归属）。
        /// </summary>
        internal List<QuestItemOwnerRef> Refs;
    }

    /// <summary>要求某件"任务需求物品"的单个任务。</summary>
    internal sealed class QuestItemOwnerRef
    {
        internal string QuestId;
        internal string Name;
        internal bool Story;
    }

    /// <summary>
    /// 进行中任务解析（地点 + 任务物品归属）：
    ///   · 读取玩家 QuestBook 中状态为 Started 的任务；
    ///   · 主线剧情（QuestChapter / MainQuest）：章节任务名作为"章节名"，条件文本作为"剧情目标"，
    ///     条件文本读取自任务模板的本地化字典（缺失则留空）；
    ///   · 支线任务：任务名 + 条件文本；
    ///   · 条件读取自任务模板 <c>Quest.Template.Conditions</c>（按状态段存放：Started / AvailableForFinish），
    ///     遍历条件（含 CounterCreator 内嵌子条件），收集需要到达 / 交互的区域：
    ///       VisitPlace / LocationTrigger（到达、操作指定地点）
    ///       LeaveItemAtLocation / PlaceBeacon（在指定地点埋放物品 / 放置信标）
    ///       InZone（在指定区域内击杀等，通常与 Kills 等条件同属一个 CounterCreator）
    ///     以及物品类条件（FindItem / HandoverItem / CompletableItem 等），建立
    ///     "物品模板 ID → 归属任务/章节" 映射供任务物品标记使用；
    ///   · 用条件里的 zoneId / target 匹配场景中的 TriggerWithId（QuestTrigger / PlaceItemTrigger）
    ///     与 QuestLocationObject，取其 Transform 作为标记锚点。
    ///
    /// 结果每 0.75 秒重建一次；场景触发器索引每个战局只扫描一次。
    /// </summary>
    internal static class QuestLocationResolver
    {
        private sealed class RawTask
        {
            internal string QuestId;
            internal string QuestName;
            internal string Info;
            internal bool Story;
            internal string ZoneId;
            internal string ConditionId;
        }

        private const string StoryTraderId = "67f7af56c117b6140af2a607";

        private static int _worldId;
        private static bool _hasWorld;
        private static Dictionary<string, string> _chapterMap;
        private static int _chapterCount;
        private static int _templateCount;
        private static Dictionary<string, string> _zoneChapterMap;
        private static Dictionary<string, string> _conditionChapterMap;
        private static Dictionary<string, QuestItemOwnerInfo> _globalItemMap;
        private static Dictionary<string, List<Transform>> _zoneIndex;
        private static int _triggerCount;
        private static int _questObjectCount;

        private static List<QuestLocationPlacement> _placements;
        private static Dictionary<string, QuestItemOwnerInfo> _itemQuestMap;
        private static Dictionary<string, QuestItemOwnerInfo> _requiredItemMap;
        private static float _nextRefreshAt;
        private static string _lastDiagSignature;

        /// <summary>已记录过"剔除失败区域"日志的任务+区域（避免每次重建都刷日志）。</summary>
        private static HashSet<string> _failZoneLogged;

        internal static void ResetForWorld(int worldId)
        {
            if (_hasWorld && worldId == _worldId)
            {
                return;
            }

            _hasWorld = true;
            _worldId = worldId;
            _chapterMap = null;
            _chapterCount = 0;
            _templateCount = 0;
            _zoneChapterMap = null;
            _conditionChapterMap = null;
            _globalItemMap = null;
            _zoneIndex = null;
            _triggerCount = 0;
            _questObjectCount = 0;
            _placements = null;
            _itemQuestMap = null;
            _requiredItemMap = null;
            _nextRefreshAt = 0f;
            _lastDiagSignature = null;
            _failZoneLogged = null;
        }

        internal static List<QuestLocationPlacement> GetPlacements(EFT.Player me, float now)
        {
            if (me == null)
            {
                return null;
            }

            EnsureFresh(me, now);
            return _placements;
        }

        /// <summary>物品模板 ID → 归属任务/章节（主线为章节名，支线为任务名）。</summary>
        internal static Dictionary<string, QuestItemOwnerInfo> GetItemQuestMap(EFT.Player me, float now)
        {
            if (me == null)
            {
                return null;
            }

            EnsureFresh(me, now);
            return _itemQuestMap;
        }

        /// <summary>
        /// 任务需求物品：进行中（Started）任务里尚未完成的上交 / 寻找条件（HandoverItem / FindItem）
        /// 所要求的普通物品模板 → 归属任务/章节。仅用于"任务需求物品"标记；不包含货币与已完成的条目。
        /// </summary>
        internal static Dictionary<string, QuestItemOwnerInfo> GetRequiredItemMap(EFT.Player me, float now)
        {
            if (me == null)
            {
                return null;
            }

            EnsureFresh(me, now);
            return _requiredItemMap;
        }

        /// <summary>
        /// 供「任务管理」使用：返回进行中的支线任务里、存在未完成"上交 / 寻找"物品条件的任务列表
        /// （按任务去重，ItemCount 为该任务当前要求的物品模板数量）。
        /// 只读任务簿，不依赖场景对象，可在主菜单 / 藏身处 / 战局中调用。
        /// </summary>
        internal static List<RequiredQuestEntry> CollectSideRequiredQuests(EFT.Quests.QuestController controller)
        {
            var result = new List<RequiredQuestEntry>();
            if (controller == null)
            {
                return result;
            }

            try
            {
                var raw = new List<RawTask>(8);
                var itemMap = new Dictionary<string, QuestItemOwnerInfo>(StringComparer.OrdinalIgnoreCase);
                var requiredMap = new Dictionary<string, QuestItemOwnerInfo>(StringComparer.OrdinalIgnoreCase);
                int activeQuests = 0;
                int zoneConditionCount = 0;
                int conditionTotal = 0;
                int chapterCount = 0;
                int storyQuests = 0;
                string keysSample = null;
                CollectQuestTasks(controller, raw, itemMap, requiredMap, ref activeQuests, ref zoneConditionCount,
                    ref conditionTotal, ref chapterCount, ref storyQuests, ref keysSample);

                var byId = new Dictionary<string, RequiredQuestEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, QuestItemOwnerInfo> kv in requiredMap)
                {
                    QuestItemOwnerInfo owner = kv.Value;
                    if (owner == null || owner.Refs == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < owner.Refs.Count; i++)
                    {
                        QuestItemOwnerRef r = owner.Refs[i];
                        if (r == null || r.Story || string.IsNullOrEmpty(r.QuestId))
                        {
                            continue;
                        }

                        RequiredQuestEntry entry;
                        if (!byId.TryGetValue(r.QuestId, out entry) || entry == null)
                        {
                            entry = new RequiredQuestEntry
                            {
                                QuestId = r.QuestId,
                                Name = string.IsNullOrEmpty(r.Name) ? "支线任务" : r.Name,
                                ItemCount = 0
                            };
                            byId[r.QuestId] = entry;
                        }

                        entry.ItemCount++;
                    }
                }

                foreach (KeyValuePair<string, RequiredQuestEntry> kv in byId)
                {
                    result.Add(kv.Value);
                }

                result.Sort((a, b) =>
                {
                    int c = string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
                    return c != 0 ? c : string.CompareOrdinal(a.QuestId, b.QuestId);
                });
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogDebug("[任务管理] 读取进行中支线任务失败：" + ex.Message);
            }

            return result;
        }

        private static void EnsureFresh(EFT.Player me, float now)
        {
            if (_placements == null || now >= _nextRefreshAt)
            {
                // 任务状态不会以 0.75 秒为单位变化；重建会分配若干字典/字符串，放宽到 1.5 秒降低 GC 压力
                _nextRefreshAt = now + 1.5f;
                Rebuild(me);
            }
        }

        private static void Rebuild(EFT.Player me)
        {
            var raw = new List<RawTask>(32);
            var itemMap = new Dictionary<string, QuestItemOwnerInfo>(StringComparer.OrdinalIgnoreCase);
            var requiredMap = new Dictionary<string, QuestItemOwnerInfo>(StringComparer.OrdinalIgnoreCase);
            int activeQuests = 0;
            int zoneConditionCount = 0;
            int conditionTotal = 0;
            int chapterCount = 0;
            int storyQuests = 0;
            string keysSample = null;

            EFT.Quests.QuestController controller = null;
            try
            {
                controller = me != null ? me.QuestController : null;
            }
            catch
            {
                controller = null;
            }

            try
            {
                CollectQuestTasks(controller, raw, itemMap, requiredMap, ref activeQuests, ref zoneConditionCount,
                    ref conditionTotal, ref chapterCount, ref storyQuests, ref keysSample);
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取任务条件失败：" + ex.Message);
            }

            EnsureZoneIndex();

            var placements = new List<QuestLocationPlacement>(raw.Count);
            var unresolved = new List<string>();
            var unresolvedSeen = new HashSet<string>(StringComparer.Ordinal);
            var placementSeen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < raw.Count; i++)
            {
                RawTask task = raw[i];
                List<Transform> anchors = null;

                if (_zoneIndex != null && !string.IsNullOrEmpty(task.ZoneId))
                {
                    _zoneIndex.TryGetValue(task.ZoneId, out anchors);
                }

                // 兜底：按条件 ID 匹配场景里的任务地点对象
                if ((anchors == null || anchors.Count == 0)
                    && _zoneIndex != null && !string.IsNullOrEmpty(task.ConditionId))
                {
                    _zoneIndex.TryGetValue("cond:" + task.ConditionId, out anchors);
                }

                if (anchors == null || anchors.Count == 0)
                {
                    string label = task.ZoneId + "(" + task.QuestName + ")";
                    if (unresolvedSeen.Add(label))
                    {
                        unresolved.Add(label);
                    }

                    continue;
                }

                for (int j = 0; j < anchors.Count; j++)
                {
                    Transform anchor = anchors[j];
                    if (anchor == null)
                    {
                        continue;
                    }

                    string key = task.ConditionId + "|" + task.ZoneId + "|" + SafeObjectId(anchor);
                    if (!placementSeen.Add(key))
                    {
                        continue;
                    }

                    placements.Add(new QuestLocationPlacement
                    {
                        QuestId = task.QuestId,
                        QuestName = task.QuestName,
                        Info = task.Info,
                        Story = task.Story,
                        ZoneId = task.ZoneId,
                        ConditionId = task.ConditionId,
                        Anchor = anchor,
                        Key = key
                    });
                }
            }

            _placements = placements;
            Dictionary<string, QuestItemOwnerInfo> finalItemMap =
                _globalItemMap != null && _globalItemMap.Count > 0 ? _globalItemMap : itemMap;
            _itemQuestMap = finalItemMap;
            _requiredItemMap = requiredMap;

            string signature = activeQuests + "|" + conditionTotal + "|" + raw.Count + "|" + placements.Count
                               + "|" + _triggerCount + "|" + _questObjectCount + "|" + (keysSample ?? string.Empty)
                               + "|" + chapterCount + "|" + storyQuests + "|" + finalItemMap.Count
                               + "|" + requiredMap.Count + "|" + _templateCount + "|" + string.Join(",", unresolved);
            if (signature != _lastDiagSignature && (activeQuests > 0 || raw.Count > 0))
            {
                _lastDiagSignature = signature;
                string unresolvedText = unresolved.Count == 0
                    ? "无"
                    : string.Join("；", unresolved.GetRange(0, Mathf.Min(unresolved.Count, 8)))
                      + (unresolved.Count > 8 ? " 等" : string.Empty);
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[任务地点] 进行中任务={activeQuests} 剧情任务={storyQuests} 章节={chapterCount} " +
                    $"模板={_templateCount} 条件总数={conditionTotal} 地点条件={zoneConditionCount} " +
                    $"区域={raw.Count} 触发器={_triggerCount} 任务对象={_questObjectCount} 标记={placements.Count} " +
                    $"物品映射={finalItemMap.Count} 需求映射={requiredMap.Count} 条件键={keysSample ?? "无"} 未匹配={unresolvedText}");
            }
        }

        /// <summary>
        /// 读取任务模板 Fail 段里所有"埋放物品"条件涉及的 zoneId：
        /// 这些区域是放错即失败的位置（如「风火轮」的 Wrong_wheels），不应当作任务目标地点标记。
        /// </summary>
        private static HashSet<string> CollectFailLeaveZones(EFT.Quests.QuestTemplate template)
        {
            var zones = new HashSet<string>(StringComparer.Ordinal);
            if (template == null)
            {
                return zones;
            }

            try
            {
                EFT.Quests.ConditionsDict dict = template.Conditions;
                if (dict == null)
                {
                    return zones;
                }

                EFT.Quests.ConditionCollection fail = null;
                if (!dict.TryGetValue(EFT.Quests.EQuestStatus.Fail, out fail) || fail == null)
                {
                    return zones;
                }

                int count = SafeCount(fail);
                for (int i = 0; i < count; i++)
                {
                    EFT.Quests.Condition condition = null;
                    try
                    {
                        condition = fail[i];
                    }
                    catch
                    {
                        continue;
                    }

                    if (condition == null)
                    {
                        continue;
                    }

                    EFT.Quests.ConditionLeaveItemAtLocation leave =
                        condition.TryCast<EFT.Quests.ConditionLeaveItemAtLocation>();
                    if (leave != null)
                    {
                        AddZoneIdsToSet(zones, leave.zoneIds);
                    }

                    EFT.Quests.ConditionPlaceBeacon beacon = condition.TryCast<EFT.Quests.ConditionPlaceBeacon>();
                    if (beacon != null)
                    {
                        AddZoneIdsToSet(zones, beacon.zoneIds);
                    }
                }
            }
            catch
            {
                // 模板读取失败按无失败区域处理
            }

            return zones;
        }

        private static void AddZoneIdsToSet(HashSet<string> set,
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray zoneIds)
        {
            if (set == null || zoneIds == null)
            {
                return;
            }

            int length;
            try
            {
                length = zoneIds.Length;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < length; i++)
            {
                try
                {
                    string zoneId = zoneIds[i];
                    if (!string.IsNullOrEmpty(zoneId))
                    {
                        set.Add(zoneId);
                    }
                }
                catch
                {
                    // 忽略单个元素读取失败
                }
            }
        }

        private static void CollectQuestTasks(EFT.Quests.QuestController controller, List<RawTask> raw,
            Dictionary<string, QuestItemOwnerInfo> itemMap, Dictionary<string, QuestItemOwnerInfo> requiredMap,
            ref int activeQuests, ref int zoneConditionCount,
            ref int conditionTotal, ref int chapterCount, ref int storyQuests, ref string keysSample)
        {
            if (controller == null)
            {
                return;
            }

            EFT.Quests.QuestBook book;
            try
            {
                book = controller.Quests;
            }
            catch
            {
                return;
            }

            if (book == null)
            {
                return;
            }

            Il2CppSystem.Collections.Generic.List<EFT.Quests.Quest> list = null;
            try
            {
                list = book.List;
            }
            catch
            {
                list = null;
            }

            int count = 0;
            if (list != null)
            {
                try
                {
                    count = list.Count;
                }
                catch
                {
                    count = 0;
                }
            }

            if (list == null)
            {
                try
                {
                    count = book.Count;
                }
                catch
                {
                    count = 0;
                }
            }

            var all = new List<EFT.Quests.Quest>(count);
            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Quest q = null;
                try
                {
                    q = list != null ? list[i] : book[i];
                }
                catch
                {
                    q = null;
                }

                if (q != null)
                {
                    all.Add(q);
                }
            }

            // 章节名映射：剧情子任务 → 所属章节（章节任务的本地化名）
            Dictionary<string, string> chapterMap = EnsureChapterMap(book, all, out chapterCount);

            for (int i = 0; i < all.Count; i++)
            {
                EFT.Quests.Quest quest = all[i];

                EFT.Quests.EQuestStatus status;
                try
                {
                    status = quest.QuestStatus;
                }
                catch
                {
                    continue;
                }

                if (status != EFT.Quests.EQuestStatus.Started)
                {
                    continue;
                }

                activeQuests++;
                string questId = SafeQuestId(quest);
                string ownName = ResolveOwnQuestName(quest);
                EFT.Quests.QuestTemplate template = null;
                try
                {
                    template = quest.Template;
                }
                catch
                {
                    template = null;
                }

                bool isStory = IsStoryQuest(quest, chapterMap, questId) || IsStoryTrader(quest);

                string chapterName = null;
                if (!string.IsNullOrEmpty(questId))
                {
                    chapterMap.TryGetValue(questId, out chapterName);
                }

                // 章节触发类任务（用于开启章节 / 触发入口）：通过共享区域或条件 ID 反查所属章节
                if (string.IsNullOrEmpty(chapterName) && isStory)
                {
                    chapterName = LookupChapterHint(template, quest);
                }

                if (!string.IsNullOrEmpty(chapterName))
                {
                    isStory = true;
                }

                string displayName;
                if (isStory)
                {
                    storyQuests++;
                    if (!string.IsNullOrEmpty(chapterName))
                    {
                        displayName = chapterName;
                    }
                    else if (!string.IsNullOrEmpty(ownName))
                    {
                        displayName = ownName;
                    }
                    else
                    {
                        displayName = "主线剧情";
                    }
                }
                else
                {
                    displayName = !string.IsNullOrEmpty(ownName) ? ownName : "支线任务";
                }

                var seenConditions = new HashSet<string>(StringComparer.Ordinal);
                var sections = new List<EFT.Quests.ConditionCollection>(2);

                // 会导致任务失败的区域（例如「风火轮」的 Wrong_wheels 在 Fail 段里）：
                // 同一任务如果在进行中条件里也列出了这些区域，标记时只保留有效地点。
                HashSet<string> failZones = CollectFailLeaveZones(template);

                // 1) 首选：任务模板的条件表（按状态段存放：AvailableForStart / AvailableForFinish ...）
                string templateKeys = null;
                try
                {
                    template = quest.Template;
                    if (template != null)
                    {
                        GatherSections(template.Conditions, sections, ref templateKeys);
                    }
                }
                catch (Exception ex)
                {
                    VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取任务模板条件失败（" + displayName + "）：" + ex.Message);
                }

                if (sections.Count > 0)
                {
                    if (keysSample == null)
                    {
                        keysSample = "tpl:" + (templateKeys ?? "?");
                    }
                }
                else
                {
                    // 2) 兜底：运行时任务对象的条件表
                    string runtimeKeys = null;
                    try
                    {
                        GatherSections(quest.Conditions, sections, ref runtimeKeys);
                    }
                    catch (Exception ex)
                    {
                        VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取运行时条件失败（" + displayName + "）：" + ex.Message);
                    }

                    if (keysSample == null)
                    {
                        keysSample = "rt:" + (runtimeKeys ?? "?");
                    }
                }

                int rawStart = raw.Count;
                for (int s = 0; s < sections.Count; s++)
                {
                    EFT.Quests.ConditionCollection collection = sections[s];
                    int conditionCount = SafeCount(collection);
                    for (int k = 0; k < conditionCount; k++)
                    {
                        EFT.Quests.Condition condition = null;
                        try
                        {
                            condition = collection[k];
                        }
                        catch
                        {
                            continue;
                        }

                        if (condition == null)
                        {
                            continue;
                        }

                        conditionTotal++;
                        CollectCondition(quest, questId, displayName, isStory, condition, null, 0, false,
                            raw, itemMap, ref zoneConditionCount, seenConditions);
                    }
                }

                // 剔除与 Fail 段重复的地点（Wrong_wheels 之类会直接导致任务失败的区域）
                if (failZones.Count > 0 && raw.Count > rawStart)
                {
                    for (int r = raw.Count - 1; r >= rawStart; r--)
                    {
                        string zone = raw[r].ZoneId;
                        if (string.IsNullOrEmpty(zone) || !failZones.Contains(zone))
                        {
                            continue;
                        }

                        raw.RemoveAt(r);
                        zoneConditionCount = Mathf.Max(0, zoneConditionCount - 1);
                        if (_failZoneLogged == null)
                        {
                            _failZoneLogged = new HashSet<string>(StringComparer.Ordinal);
                        }

                        if (_failZoneLogged.Add(questId + "|" + zone))
                        {
                            VisionHelperPlugin.Logger?.LogInfo(
                                $"[任务地点] 已剔除会导致任务失败的无效区域：{displayName}（{questId}） zone={zone}");
                        }
                    }
                }

                // 任务需求物品：只扫描"进行中 ∩ 未完成"的上交 / 寻找条件（HandoverItem / FindItem）
                try
                {
                    var requiredSections = new List<EFT.Quests.ConditionCollection>(2);
                    if (template != null)
                    {
                        GatherActiveItemSections(template.Conditions, requiredSections);
                    }
                    else
                    {
                        requiredSections.AddRange(sections);
                    }

                    for (int s = 0; s < requiredSections.Count; s++)
                    {
                        EFT.Quests.ConditionCollection collection = requiredSections[s];
                        int conditionCount = SafeCount(collection);
                        for (int k = 0; k < conditionCount; k++)
                        {
                            EFT.Quests.Condition condition = null;
                            try
                            {
                                condition = collection[k];
                            }
                            catch
                            {
                                continue;
                            }

                            CollectRequiredItemDeep(quest, questId, displayName, isStory, condition, 0, false, requiredMap);
                        }
                    }
                }
                catch
                {
                    // 忽略单个任务的物品需求扫描失败
                }

                // 物品归属：扫描全部状态段（含 AutoStart / AvailableForStart，章节与 PickUp 任务的物品条件常在这些段里）
                if (template != null)
                {
                    var allSections = new List<EFT.Quests.ConditionCollection>(4);
                    try
                    {
                        GatherAllSections(template.Conditions, allSections);
                    }
                    catch
                    {
                        allSections.Clear();
                    }

                    for (int s = 0; s < allSections.Count; s++)
                    {
                        EFT.Quests.ConditionCollection collection = allSections[s];
                        int conditionCount = SafeCount(collection);
                        for (int k = 0; k < conditionCount; k++)
                        {
                            EFT.Quests.Condition condition = null;
                            try
                            {
                                condition = collection[k];
                            }
                            catch
                            {
                                continue;
                            }

                            RecordItemQuestDeep(condition, displayName, isStory, itemMap, 0);
                        }
                    }
                }
            }
        }

        private static Dictionary<string, string> EnsureChapterMap(EFT.Quests.QuestBook book,
            List<EFT.Quests.Quest> all, out int chapterCount)
        {
            if (_chapterMap != null)
            {
                chapterCount = _chapterCount;
                return _chapterMap;
            }

            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            int count = 0;
            var templateList = new List<EFT.Quests.QuestTemplate>(512);
            var templateById = new Dictionary<string, EFT.Quests.QuestTemplate>(StringComparer.Ordinal);

            // 1) 从全部任务模板构建章节映射（不依赖章节任务是否已开始 / 是否在 QuestBook 列表中）
            try
            {
                EFT.Quests.ConditionalTemplatesStorage storage = EFT.Quests.ConditionalTemplatesStorage.Instance;
                if (storage != null)
                {
                    AppendTemplates(storage.GlobalQuestTemplates, templateList, templateById);

                    try
                    {
                        Il2CppSystem.Collections.Generic.Dictionary<string, EFT.Quests.QuestTemplatesCollection> profiles =
                            storage._profileQuestTemplates;
                        if (profiles != null)
                        {
                            foreach (Il2CppSystem.Collections.Generic.KeyValuePair<string, EFT.Quests.QuestTemplatesCollection> pair in profiles)
                            {
                                AppendTemplates(pair.Value, templateList, templateById);
                            }
                        }
                    }
                    catch
                    {
                        // 忽略
                    }

                    // 直接访问 _templates 失败时再退回 API
                    if (templateList.Count == 0)
                    {
                        try
                        {
                            Il2CppSystem.Collections.Generic.IReadOnlyCollection<EFT.Quests.QuestTemplate> templates =
                                storage.GetAllQuestTemplates();
                            if (templates != null)
                            {
                                var enumerator = templates.GetEnumerator();
                                while (enumerator != null && enumerator.MoveNext())
                                {
                                    EFT.Quests.QuestTemplate t = enumerator.Current;
                                    if (t == null || string.IsNullOrEmpty(t.Id) || templateById.ContainsKey(t.Id))
                                    {
                                        continue;
                                    }

                                    templateById[t.Id] = t;
                                    templateList.Add(t);
                                }
                            }
                        }
                        catch
                        {
                            // 忽略
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogDebug("[任务地点] 扫描任务模板失败：" + ex.Message);
            }

            _templateCount = templateList.Count;

            for (int i = 0; i < templateList.Count; i++)
            {
                EFT.Quests.QuestTemplate chapter = templateList[i];
                if (!chapter.IsMainQuest && !HasChapterIcon(chapter))
                {
                    continue;
                }

                string chapterName = ResolveTemplateOwnName(chapter, chapter.Id);
                if (string.IsNullOrEmpty(chapterName) || !LooksLikeChapterTemplate(chapter))
                {
                    continue;
                }

                count++;
                MapChapterTargets(chapter, chapterName, templateById, map);
            }

            // 2) 运行时章节对象补充（含特殊包含 / 变体）
            for (int i = 0; i < all.Count; i++)
            {
                EFT.Quests.QuestChapter chapter = null;
                try
                {
                    chapter = all[i].TryCast<EFT.Quests.QuestChapter>();
                }
                catch
                {
                    chapter = null;
                }

                if (chapter == null)
                {
                    continue;
                }

                string chapterName = ResolveOwnQuestName(chapter);
                if (string.IsNullOrEmpty(chapterName))
                {
                    continue;
                }

                try
                {
                    Il2CppSystem.Collections.Generic.IEnumerable<EFT.Quests.MainQuest> subs =
                        chapter.GetSubQuests(book, true);
                    if (subs != null)
                    {
                        var enumerator = subs.GetEnumerator();
                        while (enumerator != null && enumerator.MoveNext())
                        {
                            EFT.Quests.MainQuest sub = enumerator.Current;
                            if (sub == null)
                            {
                                continue;
                            }

                            string subId = SafeQuestId(sub);
                            if (!string.IsNullOrEmpty(subId) && !map.ContainsKey(subId))
                            {
                                map[subId] = chapterName;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取章节子任务失败（" + chapterName + "）：" + ex.Message);
                }
            }

            // 3) 区域 / 条件 → 章节 反查表（用于章节触发任务、隐藏前置任务）
            var zoneHints = new Dictionary<string, string>(StringComparer.Ordinal);
            var conditionHints = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < templateList.Count; i++)
            {
                EFT.Quests.QuestTemplate t = templateList[i];
                string chapterName;
                if (!map.TryGetValue(t.Id, out chapterName) || string.IsNullOrEmpty(chapterName))
                {
                    continue;
                }

                ScanChapterHints(t, chapterName, zoneHints, conditionHints);
            }

            _zoneChapterMap = zoneHints;
            _conditionChapterMap = conditionHints;

            // 4) 全局物品归属映射（不依赖任务是否已开始；任务物品在章节开始前刷新也能正确分类）
            var itemMap = new Dictionary<string, QuestItemOwnerInfo>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < templateList.Count; i++)
            {
                EFT.Quests.QuestTemplate t = templateList[i];
                string id = t.Id;
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                bool story = t.IsMainQuest
                             || map.ContainsKey(id)
                             || string.Equals(t.TraderId, StoryTraderId, StringComparison.Ordinal);
                string displayName = null;
                string chapterName;
                if (map.TryGetValue(id, out chapterName) && !string.IsNullOrEmpty(chapterName))
                {
                    displayName = chapterName;
                    story = true;
                }
                else if (story)
                {
                    displayName = LookupChapterHint(t, null);
                    if (!string.IsNullOrEmpty(displayName))
                    {
                        // 命中章节提示
                    }
                    else
                    {
                        displayName = ResolveTemplateOwnName(t, id);
                    }

                    if (string.IsNullOrEmpty(displayName))
                    {
                        displayName = "主线剧情";
                    }
                }
                else
                {
                    displayName = ResolveTemplateOwnName(t, id);
                    if (string.IsNullOrEmpty(displayName))
                    {
                        displayName = "支线任务";
                    }
                }

                try
                {
                    var allSections = new List<EFT.Quests.ConditionCollection>(4);
                    GatherAllSections(t.Conditions, allSections);
                    for (int sc = 0; sc < allSections.Count; sc++)
                    {
                        EFT.Quests.ConditionCollection collection = allSections[sc];
                        int conditionCount = SafeCount(collection);
                        for (int k = 0; k < conditionCount; k++)
                        {
                            EFT.Quests.Condition condition = collection[k];
                            RecordItemQuestDeep(condition, displayName, story, itemMap, 0);
                        }
                    }
                }
                catch
                {
                    // 忽略单个模板的映射失败
                }
            }

            _globalItemMap = itemMap;
            _chapterMap = map;
            _chapterCount = count;
            chapterCount = count;
            return map;
        }

        private static bool HasChapterIcon(EFT.Quests.QuestTemplate template)
        {
            if (template == null)
            {
                return false;
            }

            try
            {
                string url = template.IconURL;
                return !string.IsNullOrEmpty(url)
                       && url.IndexOf("chapters_icon", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
        }

        private static void AppendTemplates(EFT.Quests.QuestTemplatesCollection collection,
            List<EFT.Quests.QuestTemplate> list, Dictionary<string, EFT.Quests.QuestTemplate> byId)
        {
            if (collection == null)
            {
                return;
            }

            Il2CppSystem.Collections.Generic.List<EFT.Quests.QuestTemplate> items = null;
            try
            {
                items = collection._templates;
            }
            catch
            {
                items = null;
            }

            if (items == null)
            {
                return;
            }

            int count;
            try
            {
                count = items.Count;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.QuestTemplate t = null;
                try
                {
                    t = items[i];
                }
                catch
                {
                    continue;
                }

                if (t == null || string.IsNullOrEmpty(t.Id) || byId.ContainsKey(t.Id))
                {
                    continue;
                }

                byId[t.Id] = t;
                list.Add(t);
            }
        }

        private static void ScanChapterHints(EFT.Quests.QuestTemplate template, string chapterName,
            Dictionary<string, string> zoneHints, Dictionary<string, string> conditionHints)
        {
            try
            {
                var sections = new List<EFT.Quests.ConditionCollection>(4);
                GatherAllSections(template.Conditions, sections);
                for (int s = 0; s < sections.Count; s++)
                {
                    EFT.Quests.ConditionCollection collection = sections[s];
                    int count = SafeCount(collection);
                    for (int i = 0; i < count; i++)
                    {
                        EFT.Quests.Condition c = null;
                        try
                        {
                            c = collection[i];
                        }
                        catch
                        {
                            c = null;
                        }

                        ScanChapterHintCondition(c, chapterName, zoneHints, conditionHints, 0);
                    }
                }
            }
            catch
            {
                // 忽略
            }
        }

        private static void ScanChapterHintCondition(EFT.Quests.Condition condition, string chapterName,
            Dictionary<string, string> zoneHints, Dictionary<string, string> conditionHints, int depth)
        {
            if (condition == null || depth > 5)
            {
                return;
            }

            string conditionId = SafeConditionKey(condition);
            if (!string.IsNullOrEmpty(conditionId) && !conditionHints.ContainsKey(conditionId))
            {
                conditionHints[conditionId] = chapterName;
            }

            try
            {
                EFT.Quests.ConditionVisitPlace visit = condition.TryCast<EFT.Quests.ConditionVisitPlace>();
                if (visit != null && !string.IsNullOrEmpty(visit.target) && !zoneHints.ContainsKey(visit.target))
                {
                    zoneHints[visit.target] = chapterName;
                }

                EFT.Quests.ConditionLocationTrigger trigger = condition.TryCast<EFT.Quests.ConditionLocationTrigger>();
                if (trigger != null && !string.IsNullOrEmpty(trigger.target) && !zoneHints.ContainsKey(trigger.target))
                {
                    zoneHints[trigger.target] = chapterName;
                }

                EFT.Quests.ConditionLeaveItemAtLocation leave = condition.TryCast<EFT.Quests.ConditionLeaveItemAtLocation>();
                if (leave != null && leave.zoneIds != null)
                {
                    int length = leave.zoneIds.Length;
                    for (int i = 0; i < length; i++)
                    {
                        string zoneId = leave.zoneIds[i];
                        if (!string.IsNullOrEmpty(zoneId) && !zoneHints.ContainsKey(zoneId))
                        {
                            zoneHints[zoneId] = chapterName;
                        }
                    }
                }

                EFT.Quests.ConditionPlaceBeacon beacon = condition.TryCast<EFT.Quests.ConditionPlaceBeacon>();
                if (beacon != null && beacon.zoneIds != null)
                {
                    int length = beacon.zoneIds.Length;
                    for (int i = 0; i < length; i++)
                    {
                        string zoneId = beacon.zoneIds[i];
                        if (!string.IsNullOrEmpty(zoneId) && !zoneHints.ContainsKey(zoneId))
                        {
                            zoneHints[zoneId] = chapterName;
                        }
                    }
                }

                EFT.Quests.ConditionInZone inZone = condition.TryCast<EFT.Quests.ConditionInZone>();
                if (inZone != null && inZone.zoneIds != null)
                {
                    int length = inZone.zoneIds.Length;
                    for (int i = 0; i < length; i++)
                    {
                        string zoneId = inZone.zoneIds[i];
                        if (!string.IsNullOrEmpty(zoneId) && !zoneHints.ContainsKey(zoneId))
                        {
                            zoneHints[zoneId] = chapterName;
                        }
                    }
                }

                EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
                if (counter != null)
                {
                    TraverseHintCollection(counter.Conditions, chapterName, zoneHints, conditionHints, depth + 1);
                }

                TraverseHintCollection(condition.ChildConditions, chapterName, zoneHints, conditionHints, depth + 1);
            }
            catch
            {
                // 忽略
            }
        }

        private static void TraverseHintCollection(Diz.Binding.BindableList<EFT.Quests.Condition> collection,
            string chapterName, Dictionary<string, string> zoneHints, Dictionary<string, string> conditionHints,
            int depth)
        {
            if (collection == null)
            {
                return;
            }

            int count;
            try
            {
                count = collection.Count;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Condition child = null;
                try
                {
                    child = collection[i];
                }
                catch
                {
                    continue;
                }

                ScanChapterHintCondition(child, chapterName, zoneHints, conditionHints, depth);
            }
        }

        /// <summary>根据任务自身的条件（区域 / 共享条件 ID）反查所属章节。</summary>
        private static string LookupChapterHint(EFT.Quests.QuestTemplate template, EFT.Quests.Quest quest)
        {
            string hinted = LookupChapterHintFromTemplate(template);
            if (!string.IsNullOrEmpty(hinted))
            {
                return hinted;
            }

            if (quest != null)
            {
                try
                {
                    var sections = new List<EFT.Quests.ConditionCollection>(4);
                    GatherAllSections(quest.Conditions, sections);
                    for (int s = 0; s < sections.Count; s++)
                    {
                        EFT.Quests.ConditionCollection collection = sections[s];
                        int count = SafeCount(collection);
                        for (int i = 0; i < count; i++)
                        {
                            string found = LookupConditionChapterHint(collection[i], 0);
                            if (!string.IsNullOrEmpty(found))
                            {
                                return found;
                            }
                        }
                    }
                }
                catch
                {
                    // 忽略
                }
            }

            return null;
        }

        private static string LookupChapterHintFromTemplate(EFT.Quests.QuestTemplate template)
        {
            if (template == null)
            {
                return null;
            }

            try
            {
                var sections = new List<EFT.Quests.ConditionCollection>(4);
                GatherAllSections(template.Conditions, sections);
                for (int s = 0; s < sections.Count; s++)
                {
                    EFT.Quests.ConditionCollection collection = sections[s];
                    int count = SafeCount(collection);
                    for (int i = 0; i < count; i++)
                    {
                        string found = LookupConditionChapterHint(collection[i], 0);
                        if (!string.IsNullOrEmpty(found))
                        {
                            return found;
                        }
                    }
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        private static string LookupConditionChapterHint(EFT.Quests.Condition condition, int depth)
        {
            if (condition == null || depth > 5)
            {
                return null;
            }

            if (_conditionChapterMap != null)
            {
                string conditionId = SafeConditionKey(condition);
                if (!string.IsNullOrEmpty(conditionId))
                {
                    string hinted;
                    if (_conditionChapterMap.TryGetValue(conditionId, out hinted) && !string.IsNullOrEmpty(hinted))
                    {
                        return hinted;
                    }
                }
            }

            if (_zoneChapterMap != null)
            {
                try
                {
                    EFT.Quests.ConditionVisitPlace visit = condition.TryCast<EFT.Quests.ConditionVisitPlace>();
                    if (visit != null)
                    {
                        string hinted = LookupZoneHint(visit.target);
                        if (!string.IsNullOrEmpty(hinted))
                        {
                            return hinted;
                        }
                    }

                    EFT.Quests.ConditionLocationTrigger trigger = condition.TryCast<EFT.Quests.ConditionLocationTrigger>();
                    if (trigger != null)
                    {
                        string hinted = LookupZoneHint(trigger.target);
                        if (!string.IsNullOrEmpty(hinted))
                        {
                            return hinted;
                        }
                    }

                    EFT.Quests.ConditionLeaveItemAtLocation leave = condition.TryCast<EFT.Quests.ConditionLeaveItemAtLocation>();
                    string zoneHit = LookupZoneHintArray(leave != null ? leave.zoneIds : null);
                    if (!string.IsNullOrEmpty(zoneHit))
                    {
                        return zoneHit;
                    }

                    EFT.Quests.ConditionPlaceBeacon beacon = condition.TryCast<EFT.Quests.ConditionPlaceBeacon>();
                    zoneHit = LookupZoneHintArray(beacon != null ? beacon.zoneIds : null);
                    if (!string.IsNullOrEmpty(zoneHit))
                    {
                        return zoneHit;
                    }

                    EFT.Quests.ConditionInZone inZone = condition.TryCast<EFT.Quests.ConditionInZone>();
                    zoneHit = LookupZoneHintArray(inZone != null ? inZone.zoneIds : null);
                    if (!string.IsNullOrEmpty(zoneHit))
                    {
                        return zoneHit;
                    }

                    EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
                    if (counter != null)
                    {
                        string nested = TraverseConditionChapterHint(counter.Conditions, depth + 1);
                        if (!string.IsNullOrEmpty(nested))
                        {
                            return nested;
                        }
                    }

                    return TraverseConditionChapterHint(condition.ChildConditions, depth + 1);
                }
                catch
                {
                    // 忽略
                }
            }

            return null;
        }

        private static string LookupZoneHintArray(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray zoneIds)
        {
            if (zoneIds == null)
            {
                return null;
            }

            try
            {
                int length = zoneIds.Length;
                for (int i = 0; i < length; i++)
                {
                    string hinted = LookupZoneHint(zoneIds[i]);
                    if (!string.IsNullOrEmpty(hinted))
                    {
                        return hinted;
                    }
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        private static string LookupZoneHint(string zoneId)
        {
            if (_zoneChapterMap == null || string.IsNullOrEmpty(zoneId))
            {
                return null;
            }

            string hinted;
            return _zoneChapterMap.TryGetValue(zoneId, out hinted) ? hinted : null;
        }

        private static string TraverseConditionChapterHint(Diz.Binding.BindableList<EFT.Quests.Condition> collection,
            int depth)
        {
            if (collection == null || depth > 5)
            {
                return null;
            }

            int count;
            try
            {
                count = collection.Count;
            }
            catch
            {
                return null;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Condition child = null;
                try
                {
                    child = collection[i];
                }
                catch
                {
                    continue;
                }

                string hinted = LookupConditionChapterHint(child, depth);
                if (!string.IsNullOrEmpty(hinted))
                {
                    return hinted;
                }
            }

            return null;
        }

        private static string ResolveTemplateOwnName(EFT.Quests.QuestTemplate template, string id)
        {
            if (template == null)
            {
                return null;
            }

            try
            {
                string name = LookupTemplateLocalization(template, id + " name");
                string resolved = TryResolveQuestName(name, id);
                if (!string.IsNullOrEmpty(resolved))
                {
                    return Sanitize(resolved);
                }

                resolved = TryResolveQuestName(template.Name, id);
                if (!string.IsNullOrEmpty(resolved))
                {
                    return Sanitize(resolved);
                }

                if (!string.IsNullOrEmpty(id))
                {
                    resolved = TryResolveQuestName(id + " name", id);
                    if (!string.IsNullOrEmpty(resolved))
                    {
                        return Sanitize(resolved);
                    }
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        private static bool LooksLikeChapterTemplate(EFT.Quests.QuestTemplate template)
        {
            try
            {
                var sections = new List<EFT.Quests.ConditionCollection>(2);
                string ignored = null;
                GatherSections(template.Conditions, sections, ref ignored);
                if (sections.Count == 0)
                {
                    return false;
                }

                int questConditions = 0;
                int otherActionConditions = 0;
                for (int s = 0; s < sections.Count; s++)
                {
                    EFT.Quests.ConditionCollection collection = sections[s];
                    int count = SafeCount(collection);
                    for (int i = 0; i < count; i++)
                    {
                        EFT.Quests.Condition c = null;
                        try
                        {
                            c = collection[i];
                        }
                        catch
                        {
                            c = null;
                        }

                        if (c == null)
                        {
                            continue;
                        }

                        if (c.TryCast<EFT.Quests.ConditionQuest>() != null)
                        {
                            questConditions++;
                        }
                        else if (c.TryCast<EFT.Quests.ConditionLevel>() != null
                                 || c.TryCast<EFT.Quests.ConditionCompletableItem>() != null)
                        {
                            // 附属条件忽略
                        }
                        else
                        {
                            otherActionConditions++;
                        }
                    }
                }

                return questConditions > 0 && otherActionConditions == 0;
            }
            catch
            {
                return false;
            }
        }

        private static void MapChapterTargets(EFT.Quests.QuestTemplate chapter, string chapterName,
            Dictionary<string, EFT.Quests.QuestTemplate> byId, Dictionary<string, string> map)
        {
            var queue = new Queue<string>();
            CollectQuestTargets(chapter, queue);

            var visited = new HashSet<string>(StringComparer.Ordinal);
            while (queue.Count > 0)
            {
                string target = queue.Dequeue();
                if (string.IsNullOrEmpty(target) || !visited.Add(target))
                {
                    continue;
                }

                if (!map.ContainsKey(target))
                {
                    map[target] = chapterName;
                }

                // 跟随任务链继续向下映射（部分章节的子目标再引用下一层子任务）
                EFT.Quests.QuestTemplate sub;
                if (byId.TryGetValue(target, out sub) && sub != null)
                {
                    CollectQuestTargets(sub, queue);
                }
            }
        }

        private static void CollectQuestTargets(EFT.Quests.QuestTemplate template, Queue<string> targets)
        {
            if (template == null)
            {
                return;
            }

            try
            {
                var sections = new List<EFT.Quests.ConditionCollection>(4);
                GatherAllSections(template.Conditions, sections);
                for (int s = 0; s < sections.Count; s++)
                {
                    EFT.Quests.ConditionCollection collection = sections[s];
                    int count = SafeCount(collection);
                    for (int i = 0; i < count; i++)
                    {
                        EFT.Quests.Condition c = null;
                        try
                        {
                            c = collection[i];
                        }
                        catch
                        {
                            c = null;
                        }

                        EFT.Quests.ConditionQuest cq = c != null ? c.TryCast<EFT.Quests.ConditionQuest>() : null;
                        if (cq != null && !string.IsNullOrEmpty(cq.target))
                        {
                            targets.Enqueue(cq.target);
                        }
                    }
                }
            }
            catch
            {
                // 忽略
            }
        }

        private static void GatherAllSections(EFT.Quests.ConditionsDict dict,
            List<EFT.Quests.ConditionCollection> into)
        {
            if (dict == null)
            {
                return;
            }

            try
            {
                foreach (Il2CppSystem.Collections.Generic.KeyValuePair<EFT.Quests.EQuestStatus, EFT.Quests.ConditionCollection> pair in dict)
                {
                    if (pair.Value != null && SafeCount(pair.Value) > 0)
                    {
                        into.Add(pair.Value);
                    }
                }
            }
            catch
            {
                // 忽略
            }
        }

        private static bool IsStoryTrader(EFT.Quests.Quest quest)
        {
            try
            {
                EFT.Quests.QuestTemplate template = quest != null ? quest.Template : null;
                if (template != null && string.Equals(template.TraderId, StoryTraderId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch
            {
                // 忽略
            }

            return false;
        }

        private static bool IsStoryQuest(EFT.Quests.Quest quest, Dictionary<string, string> chapterMap, string questId)
        {
            if (quest == null)
            {
                return false;
            }

            try
            {
                if (quest.TryCast<EFT.Quests.QuestChapter>() != null
                    || quest.TryCast<EFT.Quests.MainQuest>() != null)
                {
                    return true;
                }
            }
            catch
            {
                // 继续判断
            }

            try
            {
                EFT.Quests.QuestTemplate template = quest.Template;
                if (template != null && template.IsMainQuest)
                {
                    return true;
                }
            }
            catch
            {
                // 继续判断
            }

            return !string.IsNullOrEmpty(questId) && chapterMap != null && chapterMap.ContainsKey(questId);
        }

        /// <summary>进行中任务的条件段：Started / AvailableForFinish（物品上交条件通常都在 AvailableForFinish）。</summary>
        private static void GatherActiveItemSections(EFT.Quests.ConditionsDict dict,
            List<EFT.Quests.ConditionCollection> into)
        {
            if (dict == null)
            {
                return;
            }

            try
            {
                foreach (Il2CppSystem.Collections.Generic.KeyValuePair<EFT.Quests.EQuestStatus, EFT.Quests.ConditionCollection> pair in dict)
                {
                    if (pair.Key != EFT.Quests.EQuestStatus.Started
                        && pair.Key != EFT.Quests.EQuestStatus.AvailableForFinish)
                    {
                        continue;
                    }

                    if (pair.Value != null && SafeCount(pair.Value) > 0)
                    {
                        into.Add(pair.Value);
                    }
                }
            }
            catch
            {
                TryAddSection(dict, EFT.Quests.EQuestStatus.Started, into);
                TryAddSection(dict, EFT.Quests.EQuestStatus.AvailableForFinish, into);
            }
        }

        /// <summary>
        /// 收集"任务需求物品"：只取进行中任务里尚未完成的上交 / 寻找条件（HandoverItem / FindItem），
        /// 排除货币模板；专有任务物品（QuestItem）由调用方在扫描战利品时过滤。
        /// </summary>
        private static void CollectRequiredItemDeep(EFT.Quests.Quest quest, string questId, string questName,
            bool isStory, EFT.Quests.Condition condition, int depth, bool parentDone,
            Dictionary<string, QuestItemOwnerInfo> requiredMap)
        {
            if (condition == null || depth > 5 || requiredMap == null)
            {
                return;
            }

            // 顶层条件才检查可见性；CounterCreator 的子条件跟随父条件
            if (depth == 0 && !IsConditionVisible(quest, condition))
            {
                return;
            }

            EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
            if (counter != null)
            {
                if (parentDone || IsConditionDone(quest, counter))
                {
                    return;
                }

                TraverseRequiredCollection(quest, questId, questName, isStory, counter.Conditions, depth + 1,
                    requiredMap);
                TraverseRequiredCollection(quest, questId, questName, isStory, condition.ChildConditions, depth + 1,
                    requiredMap);
                return;
            }

            if (parentDone)
            {
                return;
            }

            bool handover = condition.TryCast<EFT.Quests.ConditionHandoverItem>() != null;
            bool find = !handover && condition.TryCast<EFT.Quests.ConditionFindItem>() != null;
            if (!handover && !find)
            {
                return;
            }

            if (IsConditionDone(quest, condition))
            {
                return;
            }

            EFT.Quests.ConditionItem item = condition.TryCast<EFT.Quests.ConditionItem>();
            if (item == null || item.target == null)
            {
                return;
            }

            int length = item.target.Length;
            for (int i = 0; i < length; i++)
            {
                string templateId = null;
                try
                {
                    templateId = item.target[i];
                }
                catch
                {
                    templateId = null;
                }

                if (string.IsNullOrEmpty(templateId) || IsCurrencyTemplate(templateId))
                {
                    continue;
                }

                AddRequiredItemQuest(requiredMap, templateId, questId, questName, isStory);
            }
        }

        private static void TraverseRequiredCollection(EFT.Quests.Quest quest, string questId, string questName,
            bool isStory, Diz.Binding.BindableList<EFT.Quests.Condition> collection, int depth,
            Dictionary<string, QuestItemOwnerInfo> requiredMap)
        {
            if (collection == null)
            {
                return;
            }

            int count;
            try
            {
                count = collection.Count;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Condition child = null;
                try
                {
                    child = collection[i];
                }
                catch
                {
                    continue;
                }

                CollectRequiredItemDeep(quest, questId, questName, isStory, child, depth, false, requiredMap);
            }
        }

        /// <summary>卢布 / 美元 / 欧元：货币不参与"任务需求物品"标记，避免把散落零钱全部标出。</summary>
        private static bool IsCurrencyTemplate(string templateId)
        {
            return string.Equals(templateId, "5449016a4bdc2d6f028b456f", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(templateId, "5696686a4bdc2da3298b456a", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(templateId, "569668774bdc2da2298b4568", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>从条件表里挑出"进行中任务"应使用的条件段。</summary>
        private static void GatherSections(EFT.Quests.ConditionsDict dict, List<EFT.Quests.ConditionCollection> into,
            ref string keysSample)
        {
            if (dict == null)
            {
                return;
            }

            var pairs = new List<Il2CppSystem.Collections.Generic.KeyValuePair<EFT.Quests.EQuestStatus, EFT.Quests.ConditionCollection>>();
            try
            {
                foreach (Il2CppSystem.Collections.Generic.KeyValuePair<EFT.Quests.EQuestStatus, EFT.Quests.ConditionCollection> pair in dict)
                {
                    pairs.Add(pair);
                }
            }
            catch
            {
                pairs = null;
            }

            if (pairs == null)
            {
                // 枚举失败时退回按键取值
                TryAddSection(dict, EFT.Quests.EQuestStatus.Started, into);
                if (into.Count == 0)
                {
                    TryAddSection(dict, EFT.Quests.EQuestStatus.AvailableForFinish, into);
                }

                keysSample = "enum-failed";
                return;
            }

            if (keysSample == null)
            {
                var parts = new List<string>(pairs.Count);
                for (int i = 0; i < pairs.Count; i++)
                {
                    try
                    {
                        parts.Add(pairs[i].Key.ToString());
                    }
                    catch
                    {
                        parts.Add("?");
                    }
                }

                keysSample = string.Join(",", parts.ToArray());
            }

            EFT.Quests.ConditionCollection started = null;
            EFT.Quests.ConditionCollection finish = null;

            for (int i = 0; i < pairs.Count; i++)
            {
                EFT.Quests.EQuestStatus key = pairs[i].Key;
                if (key == EFT.Quests.EQuestStatus.Started)
                {
                    started = pairs[i].Value;
                }
                else if (key == EFT.Quests.EQuestStatus.AvailableForFinish)
                {
                    finish = pairs[i].Value;
                }
            }

            if (SafeCount(started) > 0)
            {
                into.Add(started);
                return;
            }

            if (SafeCount(finish) > 0)
            {
                into.Add(finish);
                return;
            }

            // 其他段兜底（跳过开始/失败条件，它们通常不是当前目标）
            for (int i = 0; i < pairs.Count; i++)
            {
                EFT.Quests.EQuestStatus key = pairs[i].Key;
                if (key == EFT.Quests.EQuestStatus.AvailableForStart
                    || key == EFT.Quests.EQuestStatus.Fail
                    || key == EFT.Quests.EQuestStatus.FailRestartable
                    || key == EFT.Quests.EQuestStatus.MarkedAsFailed
                    || key == EFT.Quests.EQuestStatus.Expired)
                {
                    continue;
                }

                EFT.Quests.ConditionCollection collection = pairs[i].Value;
                if (SafeCount(collection) > 0)
                {
                    into.Add(collection);
                }
            }
        }

        private static void TryAddSection(EFT.Quests.ConditionsDict dict, EFT.Quests.EQuestStatus status,
            List<EFT.Quests.ConditionCollection> into)
        {
            try
            {
                EFT.Quests.ConditionCollection collection = null;
                if (dict.TryGetValue(status, out collection) && SafeCount(collection) > 0)
                {
                    into.Add(collection);
                }
            }
            catch
            {
                // 忽略
            }
        }

        private static int SafeCount(EFT.Quests.ConditionCollection collection)
        {
            if (collection == null)
            {
                return 0;
            }

            try
            {
                return collection.Count;
            }
            catch
            {
                return 0;
            }
        }

        private static void CollectCondition(EFT.Quests.Quest quest, string questId, string questName, bool isStory,
            EFT.Quests.Condition condition, EFT.Quests.Condition infoOwner, int depth, bool parentDone,
            List<RawTask> raw, Dictionary<string, QuestItemOwnerInfo> itemMap, ref int zoneConditionCount,
            HashSet<string> seenConditions)
        {
            if (condition == null || depth > 5)
            {
                return;
            }

            string conditionKey = SafeConditionKey(condition);
            if (!string.IsNullOrEmpty(conditionKey) && !seenConditions.Add(conditionKey))
            {
                return;
            }

            // 顶层条件才检查可见性；CounterCreator 的子条件跟随父条件显示
            if (infoOwner == null && !IsConditionVisible(quest, condition))
            {
                return;
            }

            // 物品条件：建立 物品模板 → 归属任务/章节 映射（与地点无关，也不受完成状态影响）
            RecordItemQuest(condition, questName, isStory, itemMap);

            EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
            if (counter != null)
            {
                bool counterDone = parentDone || IsConditionDone(quest, counter);
                EFT.Quests.Condition source = infoOwner ?? counter;
                TraverseCollection(quest, questId, questName, isStory, counter.Conditions, source, depth + 1, counterDone,
                    raw, itemMap, ref zoneConditionCount, seenConditions);
                TraverseCollection(quest, questId, questName, isStory, condition.ChildConditions, source, depth + 1, counterDone,
                    raw, itemMap, ref zoneConditionCount, seenConditions);
                return;
            }

            if (parentDone)
            {
                return;
            }

            // 1) 到达 / 操作指定地点
            EFT.Quests.ConditionVisitPlace visit = condition.TryCast<EFT.Quests.ConditionVisitPlace>();
            if (visit != null)
            {
                if (IsConditionDone(quest, condition))
                {
                    return;
                }

                AddRaw(raw, ref zoneConditionCount, questId, questName, visit.target,
                    BuildConditionInfo(quest, infoOwner, condition), conditionKey, isStory);
                return;
            }

            EFT.Quests.ConditionLocationTrigger trigger = condition.TryCast<EFT.Quests.ConditionLocationTrigger>();
            if (trigger != null)
            {
                if (IsConditionDone(quest, condition))
                {
                    return;
                }

                AddRaw(raw, ref zoneConditionCount, questId, questName, trigger.target,
                    BuildConditionInfo(quest, infoOwner, condition), conditionKey, isStory);
                return;
            }

            // 2) 在指定地点埋放物品
            EFT.Quests.ConditionLeaveItemAtLocation leave = condition.TryCast<EFT.Quests.ConditionLeaveItemAtLocation>();
            if (leave != null)
            {
                if (IsConditionDone(quest, condition))
                {
                    return;
                }

                string info = BuildConditionInfo(quest, infoOwner, condition);
                AddZoneIds(raw, ref zoneConditionCount, questId, questName, isStory, leave.zoneIds, info, conditionKey);
                return;
            }

            // 3) 在指定地点放置信标 / 标记
            EFT.Quests.ConditionPlaceBeacon beacon = condition.TryCast<EFT.Quests.ConditionPlaceBeacon>();
            if (beacon != null)
            {
                if (IsConditionDone(quest, condition))
                {
                    return;
                }

                string info = BuildConditionInfo(quest, infoOwner, condition);
                AddZoneIds(raw, ref zoneConditionCount, questId, questName, isStory, beacon.zoneIds, info, conditionKey);
                return;
            }

            // 4) 在指定区域内行动（如击杀敌人）；本身不单独判断 done，跟随父 CounterCreator 进度
            EFT.Quests.ConditionInZone inZone = condition.TryCast<EFT.Quests.ConditionInZone>();
            if (inZone != null)
            {
                string info = BuildConditionInfo(quest, infoOwner, condition);
                AddZoneIds(raw, ref zoneConditionCount, questId, questName, isStory, inZone.zoneIds, info, conditionKey);
            }
        }

        private static void RecordItemQuestDeep(EFT.Quests.Condition condition, string questName, bool isStory,
            Dictionary<string, QuestItemOwnerInfo> itemMap, int depth)
        {
            if (condition == null || depth > 5)
            {
                return;
            }

            RecordItemQuest(condition, questName, isStory, itemMap);

            try
            {
                EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
                if (counter != null)
                {
                    TraverseItemCollection(counter.Conditions, questName, isStory, itemMap, depth + 1);
                }

                TraverseItemCollection(condition.ChildConditions, questName, isStory, itemMap, depth + 1);
            }
            catch
            {
                // 忽略
            }
        }

        private static void TraverseItemCollection(Diz.Binding.BindableList<EFT.Quests.Condition> collection,
            string questName, bool isStory, Dictionary<string, QuestItemOwnerInfo> itemMap, int depth)
        {
            if (collection == null)
            {
                return;
            }

            int count;
            try
            {
                count = collection.Count;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Condition child = null;
                try
                {
                    child = collection[i];
                }
                catch
                {
                    continue;
                }

                RecordItemQuestDeep(child, questName, isStory, itemMap, depth);
            }
        }

        private static void RecordItemQuest(EFT.Quests.Condition condition, string questName, bool isStory,
            Dictionary<string, QuestItemOwnerInfo> itemMap)
        {
            if (itemMap == null || condition == null || string.IsNullOrEmpty(questName))
            {
                return;
            }

            try
            {
                EFT.Quests.ConditionItem item = condition.TryCast<EFT.Quests.ConditionItem>();
                if (item != null && item.target != null)
                {
                    int length = item.target.Length;
                    for (int i = 0; i < length; i++)
                    {
                        string templateId = null;
                        try
                        {
                            templateId = item.target[i];
                        }
                        catch
                        {
                            templateId = null;
                        }

                        AddItemQuest(itemMap, templateId, questName, isStory);
                    }

                    return;
                }

                EFT.Quests.ConditionCompletableItem completable =
                    condition.TryCast<EFT.Quests.ConditionCompletableItem>();
                if (completable != null && !string.IsNullOrEmpty(completable.target))
                {
                    AddItemQuest(itemMap, completable.target, questName, isStory);
                }
            }
            catch
            {
                // 忽略单个条件的映射失败
            }
        }

        private static void AddItemQuest(Dictionary<string, QuestItemOwnerInfo> map, string templateId,
            string questName, bool isStory)
        {
            if (string.IsNullOrEmpty(templateId) || string.IsNullOrEmpty(questName))
            {
                return;
            }

            QuestItemOwnerInfo existing;
            if (!map.TryGetValue(templateId, out existing) || existing == null)
            {
                map[templateId] = new QuestItemOwnerInfo { Name = questName, Story = isStory };
                return;
            }

            // 只要有一个主线任务要求该物品，颜色类别就按主线剧情显示；
            // 名称仍把所有要求该物品的任务（含主线 + 支线）一起列出
            if (isStory)
            {
                existing.Story = true;
            }

            // 泛化名称（主线剧情 / 支线任务）让位给具体的章节名 / 任务名
            bool existingGeneric = IsGenericQuestName(existing.Name);
            bool newGeneric = IsGenericQuestName(questName);
            if (existingGeneric && !newGeneric)
            {
                existing.Name = questName;
                return;
            }

            if (newGeneric)
            {
                return;
            }

            if (ContainsQuestName(existing.Name, questName))
            {
                return;
            }

            // 多个任务要求同一物品：全部列出，用 " / " 连接（不再限制为两个）
            existing.Name = existing.Name + " / " + questName;
        }

        /// <summary>
        /// "任务需求物品"映射专用：除合并显示名 / 主线标记外，还记录要求该物品的每个任务（QuestId），
        /// 供「任务管理」按支线任务分别启用 / 禁用标记。
        /// </summary>
        private static void AddRequiredItemQuest(Dictionary<string, QuestItemOwnerInfo> map, string templateId,
            string questId, string questName, bool isStory)
        {
            if (string.IsNullOrEmpty(templateId) || string.IsNullOrEmpty(questName))
            {
                return;
            }

            QuestItemOwnerInfo existing;
            if (!map.TryGetValue(templateId, out existing) || existing == null)
            {
                existing = new QuestItemOwnerInfo { Name = questName, Story = isStory };
                map[templateId] = existing;
            }
            else
            {
                // 只要有一个主线任务要求该物品，颜色类别就按主线剧情显示
                if (isStory)
                {
                    existing.Story = true;
                }

                // 泛化名称（主线剧情 / 支线任务）让位给具体的章节名 / 任务名
                bool existingGeneric = IsGenericQuestName(existing.Name);
                bool newGeneric = IsGenericQuestName(questName);
                if (existingGeneric && !newGeneric)
                {
                    existing.Name = questName;
                }
                else if (!newGeneric && !ContainsQuestName(existing.Name, questName))
                {
                    // 多个任务要求同一物品：全部列出，用 " / " 连接
                    existing.Name = existing.Name + " / " + questName;
                }
            }

            if (existing.Refs == null)
            {
                existing.Refs = new List<QuestItemOwnerRef>(2);
            }

            for (int i = 0; i < existing.Refs.Count; i++)
            {
                QuestItemOwnerRef r = existing.Refs[i];
                if (r == null)
                {
                    continue;
                }

                bool same = !string.IsNullOrEmpty(questId)
                    ? string.Equals(r.QuestId, questId, StringComparison.OrdinalIgnoreCase)
                    : string.IsNullOrEmpty(r.QuestId) && string.Equals(r.Name, questName, StringComparison.Ordinal)
                      && r.Story == isStory;
                if (same)
                {
                    r.Name = questName;
                    r.Story = r.Story || isStory;
                    return;
                }
            }

            existing.Refs.Add(new QuestItemOwnerRef
            {
                QuestId = questId ?? string.Empty,
                Name = questName,
                Story = isStory
            });
        }

        private static bool IsGenericQuestName(string name)
        {
            return string.Equals(name, "主线剧情", StringComparison.Ordinal)
                   || string.Equals(name, "支线任务", StringComparison.Ordinal);
        }

        private static bool ContainsQuestName(string combinedName, string questName)
        {
            if (string.IsNullOrEmpty(combinedName) || string.IsNullOrEmpty(questName))
            {
                return false;
            }

            string[] parts = combinedName.Split(new[] { " / " }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i], questName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static void TraverseCollection(EFT.Quests.Quest quest, string questId, string questName, bool isStory,
            Diz.Binding.BindableList<EFT.Quests.Condition> collection, EFT.Quests.Condition infoOwner,
            int depth, bool parentDone, List<RawTask> raw, Dictionary<string, QuestItemOwnerInfo> itemMap,
            ref int zoneConditionCount, HashSet<string> seenConditions)
        {
            if (collection == null)
            {
                return;
            }

            int count;
            try
            {
                count = collection.Count;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Condition child = null;
                try
                {
                    child = collection[i];
                }
                catch
                {
                    continue;
                }

                if (child != null)
                {
                    CollectCondition(quest, questId, questName, isStory, child, infoOwner, depth, parentDone,
                        raw, itemMap, ref zoneConditionCount, seenConditions);
                }
            }
        }

        private static void AddZoneIds(List<RawTask> raw, ref int zoneConditionCount, string questId,
            string questName, bool isStory, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray zoneIds,
            string info, string conditionId)
        {
            if (zoneIds == null)
            {
                return;
            }

            int length;
            try
            {
                length = zoneIds.Length;
            }
            catch
            {
                return;
            }

            for (int i = 0; i < length; i++)
            {
                string zoneId = null;
                try
                {
                    zoneId = zoneIds[i];
                }
                catch
                {
                    continue;
                }

                if (string.IsNullOrEmpty(zoneId))
                {
                    continue;
                }

                AddRaw(raw, ref zoneConditionCount, questId, questName, zoneId, info, conditionId, isStory);
            }
        }

        private static void AddRaw(List<RawTask> raw, ref int zoneConditionCount, string questId, string questName,
            string zoneId, string info, string conditionId, bool isStory)
        {
            if (string.IsNullOrEmpty(zoneId))
            {
                return;
            }

            zoneConditionCount++;
            raw.Add(new RawTask
            {
                QuestId = questId ?? string.Empty,
                QuestName = questName ?? "任务地点",
                Info = info ?? string.Empty,
                Story = isStory,
                ZoneId = zoneId,
                ConditionId = conditionId ?? string.Empty
            });
        }

        private static void EnsureZoneIndex()
        {
            if (_zoneIndex != null)
            {
                return;
            }

            var index = new Dictionary<string, List<Transform>>(StringComparer.Ordinal);
            int triggerCount = 0;
            int questObjectCount = 0;

            try
            {
                EFT.Interactive.TriggerWithId[] triggers =
                    UnityEngine.Object.FindObjectsOfType<EFT.Interactive.TriggerWithId>(true);
                if (triggers != null)
                {
                    triggerCount = triggers.Length;
                    for (int i = 0; i < triggers.Length; i++)
                    {
                        EFT.Interactive.TriggerWithId trigger = triggers[i];
                        if (trigger == null)
                        {
                            continue;
                        }

                        Transform transform = null;
                        try
                        {
                            transform = trigger.transform;
                        }
                        catch
                        {
                            transform = null;
                        }

                        if (transform == null)
                        {
                            continue;
                        }

                        string id = null;
                        try
                        {
                            id = trigger.Id;
                        }
                        catch
                        {
                            id = null;
                        }

                        AddZoneTransform(index, id, transform);

                        EFT.Interactive.PlaceItemTrigger placeTrigger = trigger.TryCast<EFT.Interactive.PlaceItemTrigger>();
                        if (placeTrigger != null)
                        {
                            string triggerId = null;
                            try
                            {
                                triggerId = placeTrigger.TriggerId;
                            }
                            catch
                            {
                                triggerId = null;
                            }

                            AddZoneTransform(index, triggerId, transform);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogDebug("[任务地点] 扫描场景触发器失败：" + ex.Message);
            }

            try
            {
                EFT.Quests.QuestLocationObject[] objects =
                    UnityEngine.Object.FindObjectsOfType<EFT.Quests.QuestLocationObject>(true);
                if (objects != null)
                {
                    questObjectCount = objects.Length;
                    for (int i = 0; i < objects.Length; i++)
                    {
                        EFT.Quests.QuestLocationObject obj = objects[i];
                        if (obj == null)
                        {
                            continue;
                        }

                        Transform transform = null;
                        string id = null;
                        string conditionId = null;
                        try
                        {
                            transform = obj.transform;
                            id = obj.Id;
                            conditionId = obj.ConditionId;
                        }
                        catch
                        {
                            transform = null;
                        }

                        AddZoneTransform(index, id, transform);
                        if (!string.IsNullOrEmpty(conditionId))
                        {
                            AddZoneTransform(index, "cond:" + conditionId, transform);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                VisionHelperPlugin.Logger?.LogDebug("[任务地点] 扫描任务对象失败：" + ex.Message);
            }

            _triggerCount = triggerCount;
            _questObjectCount = questObjectCount;
            _zoneIndex = index;
        }

        private static void AddZoneTransform(Dictionary<string, List<Transform>> index, string id, Transform transform)
        {
            if (string.IsNullOrEmpty(id) || transform == null)
            {
                return;
            }

            List<Transform> list;
            if (!index.TryGetValue(id, out list))
            {
                list = new List<Transform>(1);
                index[id] = list;
            }

            if (!list.Contains(transform))
            {
                list.Add(transform);
            }
        }

        private static string BuildConditionInfo(EFT.Quests.Quest quest, EFT.Quests.Condition infoOwner,
            EFT.Quests.Condition condition)
        {
            string text = SafeConditionInfo(quest, infoOwner ?? condition);
            if (string.IsNullOrEmpty(text) && infoOwner != null)
            {
                text = SafeConditionInfo(quest, condition);
            }

            return text ?? string.Empty;
        }

        private static bool IsConditionVisible(EFT.Quests.Quest quest, EFT.Quests.Condition condition)
        {
            try
            {
                return quest.CheckVisibilityStatus(condition);
            }
            catch
            {
                return true;
            }
        }

        private static bool IsConditionDone(EFT.Quests.Quest quest, EFT.Quests.Condition condition)
        {
            if (quest == null || condition == null)
            {
                return false;
            }

            try
            {
                return quest.IsConditionDone(condition);
            }
            catch
            {
                // 退回直接查已完成集合
            }

            try
            {
                EFT.Quests.CompletedConditionsCollection completed = quest.CompletedConditions;
                if (completed != null)
                {
                    return completed.Contains(condition);
                }
            }
            catch
            {
                // 忽略
            }

            return false;
        }

        private static string SafeConditionKey(EFT.Quests.Condition condition)
        {
            try
            {
                return condition.id.ToString();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>条件文本（剧情目标 / 任务条目）：优先模板本地化，未本地化则返回空。</summary>
        private static string SafeConditionInfo(EFT.Quests.Quest quest, EFT.Quests.Condition condition)
        {
            if (condition == null)
            {
                return string.Empty;
            }

            string id = SafeConditionKey(condition);
            string text = null;

            // 1) 任务模板自带的本地化字典（剧情条件文本主要存在这里）
            text = LookupTemplateLocalization(quest, id);
            if (IsUsableConditionText(text, id, condition))
            {
                return TrimConditionText(text);
            }

            // 2) 全局本地化（Localized 扩展）
            if (!string.IsNullOrEmpty(id))
            {
                string localized = LocalizeText(id);
                if (IsUsableConditionText(localized, id, condition))
                {
                    return TrimConditionText(localized);
                }
            }

            // 3) 游戏自带格式化描述（未本地化时通常返回 id / 键名，这类结果丢弃）
            try
            {
                string formatted = condition.FormattedDescription;
                if (IsUsableConditionText(formatted, id, condition))
                {
                    return TrimConditionText(formatted);
                }
            }
            catch
            {
                // 忽略
            }

            return string.Empty;
        }

        private static bool IsUsableConditionText(string text, string key, EFT.Quests.Condition condition)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string trimmed = text.Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(key) && string.Equals(trimmed, key, StringComparison.Ordinal))
            {
                return false;
            }

            if (LooksLikeMongoId(trimmed))
            {
                return false;
            }

            if (trimmed.EndsWith(" name", StringComparison.Ordinal)
                || trimmed.EndsWith(" description", StringComparison.Ordinal)
                || trimmed.StartsWith("Condition/", StringComparison.Ordinal))
            {
                return false;
            }

            if (LooksLikeRawConditionTarget(condition, trimmed) || LooksLikeInternalId(trimmed))
            {
                return false;
            }

            return true;
        }

        private static bool LooksLikeRawConditionTarget(EFT.Quests.Condition condition, string text)
        {
            if (condition == null || string.IsNullOrEmpty(text))
            {
                return false;
            }

            try
            {
                EFT.Quests.ConditionOneTarget one = condition.TryCast<EFT.Quests.ConditionOneTarget>();
                if (one != null && string.Equals(one.target, text, StringComparison.Ordinal))
                {
                    return true;
                }

                EFT.Quests.ConditionMultipleTargets many =
                    condition.TryCast<EFT.Quests.ConditionMultipleTargets>();
                if (many != null && many.target != null)
                {
                    int length = many.target.Length;
                    for (int i = 0; i < length; i++)
                    {
                        if (string.Equals(many.target[i], text, StringComparison.Ordinal))
                        {
                            return true;
                        }
                    }
                }

                EFT.Quests.ConditionInZone inZone = condition.TryCast<EFT.Quests.ConditionInZone>();
                if (inZone != null && inZone.zoneIds != null)
                {
                    int length = inZone.zoneIds.Length;
                    for (int i = 0; i < length; i++)
                    {
                        if (string.Equals(inZone.zoneIds[i], text, StringComparison.Ordinal))
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // 忽略
            }

            return false;
        }

        /// <summary>类似 "Witness_1_visit" / "chapter_labyrinth_start_visit" 的未本地化内部 ID。</summary>
        private static bool LooksLikeInternalId(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length < 4 || text.Length > 80)
            {
                return false;
            }

            bool hasUnderscore = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '_' || c == '-' || c == '.')
                {
                    hasUnderscore = true;
                    continue;
                }

                bool ascii = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                if (!ascii)
                {
                    return false;
                }
            }

            return hasUnderscore;
        }

        private static string TrimConditionText(string text)
        {
            string clean = Sanitize(text).Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length > 48)
            {
                clean = clean.Substring(0, 48) + "…";
            }

            return clean;
        }

        private static string LookupTemplateLocalization(EFT.Quests.Quest quest, string key)
        {
            if (quest == null)
            {
                return null;
            }

            try
            {
                return LookupTemplateLocalization(quest.Template, key);
            }
            catch
            {
                return null;
            }
        }

        private static string LookupTemplateLocalization(EFT.Quests.QuestTemplate template, string key)
        {
            if (template == null || string.IsNullOrEmpty(key))
            {
                return null;
            }

            try
            {
                Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Collections.Generic.Dictionary<string, string>> loc =
                    template.Localization;
                if (loc == null)
                {
                    return null;
                }

                string[] languages = BuildLanguageCandidates();
                for (int i = 0; i < languages.Length; i++)
                {
                    string value = TryGetLocalizedEntry(loc, languages[i], key);
                    if (!string.IsNullOrEmpty(value))
                    {
                        return value;
                    }
                }

                // 最后兜底：任意语言里有就用（通常不会走到）
                try
                {
                    foreach (Il2CppSystem.Collections.Generic.KeyValuePair<string, Il2CppSystem.Collections.Generic.Dictionary<string, string>> pair in loc)
                    {
                        if (pair.Value == null)
                        {
                            continue;
                        }

                        string value = null;
                        if (pair.Value.TryGetValue(key, out value) && !string.IsNullOrEmpty(value))
                        {
                            return value;
                        }
                    }
                }
                catch
                {
                    // 忽略
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        private static string TryGetLocalizedEntry(
            Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Collections.Generic.Dictionary<string, string>> loc,
            string language, string key)
        {
            if (loc == null || string.IsNullOrEmpty(language))
            {
                return null;
            }

            try
            {
                Il2CppSystem.Collections.Generic.Dictionary<string, string> table = null;
                if (!loc.TryGetValue(language, out table) || table == null)
                {
                    return null;
                }

                string value = null;
                if (table.TryGetValue(key, out value))
                {
                    return value;
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        private static string[] BuildLanguageCandidates()
        {
            var languages = new List<string>(6);
            string culture = null;
            try
            {
                EFT.LocalizationManager manager = EFT.LocalizationManager.Instance;
                if (manager != null)
                {
                    culture = manager.Culture;
                }
            }
            catch
            {
                culture = null;
            }

            if (!string.IsNullOrEmpty(culture))
            {
                AddUnique(languages, culture);
                string lower = culture.ToLowerInvariant();
                AddUnique(languages, lower);
                int dash = lower.IndexOf('-');
                if (dash > 0)
                {
                    AddUnique(languages, lower.Substring(0, dash));
                }

                if (lower.StartsWith("zh", StringComparison.Ordinal))
                {
                    AddUnique(languages, "ch");
                }
                else if (lower.StartsWith("cs", StringComparison.Ordinal))
                {
                    AddUnique(languages, "cz");
                }
            }

            AddUnique(languages, "ch");
            AddUnique(languages, "en");
            return languages.ToArray();
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            list.Add(value);
        }

        private static string ResolveOwnQuestName(EFT.Quests.Quest quest)
        {
            try
            {
                if (quest != null)
                {
                    string id = SafeQuestId(quest);
                    string name = null;
                    try
                    {
                        name = quest.Name;
                    }
                    catch
                    {
                        name = null;
                    }

                    string resolved = TryResolveQuestName(name, id);
                    if (resolved != null)
                    {
                        return Sanitize(resolved);
                    }

                    EFT.Quests.QuestTemplate template = quest.Template;
                    if (template != null)
                    {
                        // 任务模板自带的本地化字典（部分任务名只存在这里）
                        string fromTemplate = LookupTemplateLocalization(template, id + " name");
                        resolved = TryResolveQuestName(fromTemplate, id);
                        if (resolved != null)
                        {
                            return Sanitize(resolved);
                        }

                        resolved = TryResolveQuestName(template.Name, id);
                        if (resolved != null)
                        {
                            return Sanitize(resolved);
                        }
                    }

                    if (!string.IsNullOrEmpty(id))
                    {
                        resolved = TryResolveQuestName(id + " name", id);
                        if (resolved != null)
                        {
                            return Sanitize(resolved);
                        }
                    }
                }
            }
            catch
            {
                // 退回空
            }

            return null;
        }

        private static string TryResolveQuestName(string candidate, string id)
        {
            if (string.IsNullOrEmpty(candidate))
            {
                return null;
            }

            string localized = LocalizeText(candidate);
            string chosen = string.IsNullOrEmpty(localized) ? candidate : localized;
            if (!string.IsNullOrEmpty(id) && chosen == id)
            {
                return null;
            }

            if (chosen.EndsWith(" name", StringComparison.Ordinal))
            {
                return null;
            }

            if (LooksLikeMongoId(chosen))
            {
                return null;
            }

            return chosen.Trim();
        }

        private static bool LooksLikeMongoId(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length != 24)
            {
                return false;
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }

        private static string SafeQuestId(EFT.Quests.Quest quest)
        {
            try
            {
                if (quest != null)
                {
                    EFT.Quests.QuestTemplate template = quest.Template;
                    if (template != null && !string.IsNullOrEmpty(template.Id))
                    {
                        return template.Id;
                    }

                    string id = quest.Id;
                    if (!string.IsNullOrEmpty(id))
                    {
                        return id;
                    }
                }
            }
            catch
            {
                // 忽略
            }

            return string.Empty;
        }

        private static string SafeObjectId(UnityEngine.Object obj)
        {
            try
            {
                return obj.GetInstanceID().ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch
            {
                return "0";
            }
        }

        private static string LocalizeText(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return key;
            }

            try
            {
                string localized = key.Localized();
                if (!string.IsNullOrEmpty(localized))
                {
                    return localized;
                }
            }
            catch
            {
                // 忽略，返回原文本
            }

            return key;
        }

        private static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            // Unity 富文本没有转义语法，尖括号会破坏 <color> 标签，直接剔除
            if (text.IndexOf('<') >= 0 || text.IndexOf('>') >= 0)
            {
                return text.Replace("<", string.Empty).Replace(">", string.Empty);
            }

            return text;
        }
    }
}
