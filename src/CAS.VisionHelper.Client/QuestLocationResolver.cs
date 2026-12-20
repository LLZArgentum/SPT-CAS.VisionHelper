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
        internal string ZoneId;
        internal string ConditionId;
        internal Transform Anchor;
        internal string Key;
    }

    /// <summary>
    /// 进行中任务解析（地点 + 任务物品归属）：
    ///   · 读取玩家 QuestBook 中状态为 Started 的任务；
    ///   · 条件读取自任务模板 <c>Quest.Template.Conditions</c>（按状态段存放：Started / AvailableForFinish），
    ///     遍历条件（含 CounterCreator 内嵌子条件），收集需要到达 / 交互的区域：
    ///       VisitPlace / LocationTrigger（到达、操作指定地点）
    ///       LeaveItemAtLocation / PlaceBeacon（在指定地点埋放物品 / 放置信标）
    ///       InZone（在指定区域内击杀等，通常与 Kills 等条件同属一个 CounterCreator）
    ///     以及物品类条件（FindItem / HandoverItem / CompletableItem 等），建立
    ///     "物品模板 ID → 所属任务名" 映射供任务物品标记使用；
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
            internal string ZoneId;
            internal string ConditionId;
        }

        private static int _worldId;
        private static bool _hasWorld;
        private static Dictionary<string, List<Transform>> _zoneIndex;
        private static int _triggerCount;
        private static int _questObjectCount;

        private static List<QuestLocationPlacement> _placements;
        private static Dictionary<string, string> _itemQuestMap;
        private static float _nextRefreshAt;
        private static string _lastDiagSignature;

        internal static void ResetForWorld(int worldId)
        {
            if (_hasWorld && worldId == _worldId)
            {
                return;
            }

            _hasWorld = true;
            _worldId = worldId;
            _zoneIndex = null;
            _triggerCount = 0;
            _questObjectCount = 0;
            _placements = null;
            _itemQuestMap = null;
            _nextRefreshAt = 0f;
            _lastDiagSignature = null;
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

        /// <summary>物品模板 ID → 进行中任务名（多个任务用 " / " 连接）。</summary>
        internal static Dictionary<string, string> GetItemQuestMap(EFT.Player me, float now)
        {
            if (me == null)
            {
                return null;
            }

            EnsureFresh(me, now);
            return _itemQuestMap;
        }

        private static void EnsureFresh(EFT.Player me, float now)
        {
            if (_placements == null || now >= _nextRefreshAt)
            {
                _nextRefreshAt = now + 0.75f;
                Rebuild(me);
            }
        }

        private static void Rebuild(EFT.Player me)
        {
            var raw = new List<RawTask>(32);
            var itemMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int activeQuests = 0;
            int zoneConditionCount = 0;
            int conditionTotal = 0;
            string keysSample = null;

            try
            {
                CollectQuestTasks(me, raw, itemMap, ref activeQuests, ref zoneConditionCount,
                    ref conditionTotal, ref keysSample);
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
                        ZoneId = task.ZoneId,
                        ConditionId = task.ConditionId,
                        Anchor = anchor,
                        Key = key
                    });
                }
            }

            _placements = placements;
            _itemQuestMap = itemMap;

            string signature = activeQuests + "|" + conditionTotal + "|" + raw.Count + "|" + placements.Count
                               + "|" + _triggerCount + "|" + _questObjectCount + "|" + (keysSample ?? string.Empty)
                               + "|" + string.Join(",", unresolved);
            if (signature != _lastDiagSignature && (activeQuests > 0 || raw.Count > 0))
            {
                _lastDiagSignature = signature;
                string unresolvedText = unresolved.Count == 0
                    ? "无"
                    : string.Join("；", unresolved.GetRange(0, Mathf.Min(unresolved.Count, 8)))
                      + (unresolved.Count > 8 ? " 等" : string.Empty);
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[任务地点] 进行中任务={activeQuests} 条件总数={conditionTotal} 地点条件={zoneConditionCount} " +
                    $"区域={raw.Count} 触发器={_triggerCount} 任务对象={_questObjectCount} 标记={placements.Count} " +
                    $"物品映射={itemMap.Count} 条件键={keysSample ?? "无"} 未匹配={unresolvedText}");
            }
        }

        private static void CollectQuestTasks(EFT.Player me, List<RawTask> raw, Dictionary<string, string> itemMap,
            ref int activeQuests, ref int zoneConditionCount, ref int conditionTotal, ref string keysSample)
        {
            EFT.Quests.QuestController controller;
            try
            {
                controller = me.QuestController;
            }
            catch
            {
                return;
            }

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

            for (int i = 0; i < count; i++)
            {
                EFT.Quests.Quest quest = null;
                try
                {
                    quest = list != null ? list[i] : book[i];
                }
                catch
                {
                    continue;
                }

                if (quest == null)
                {
                    continue;
                }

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
                string questName = SafeQuestName(quest);
                string questId = SafeQuestId(quest);
                var seenConditions = new HashSet<string>(StringComparer.Ordinal);

                var sections = new List<EFT.Quests.ConditionCollection>(2);

                // 1) 首选：任务模板的条件表（按状态段存放：AvailableForStart / AvailableForFinish ...）
                string templateKeys = null;
                try
                {
                    EFT.Quests.QuestTemplate template = quest.Template;
                    if (template != null)
                    {
                        GatherSections(template.Conditions, sections, ref templateKeys);
                    }
                }
                catch (Exception ex)
                {
                    VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取任务模板条件失败（" + questName + "）：" + ex.Message);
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
                        VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取运行时条件失败（" + questName + "）：" + ex.Message);
                    }

                    if (keysSample == null)
                    {
                        keysSample = "rt:" + (runtimeKeys ?? "?");
                    }
                }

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
                        CollectCondition(quest, questId, questName, condition, null, 0, false,
                            raw, itemMap, ref zoneConditionCount, seenConditions);
                    }
                }
            }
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

        private static void CollectCondition(EFT.Quests.Quest quest, string questId, string questName,
            EFT.Quests.Condition condition, EFT.Quests.Condition infoOwner, int depth, bool parentDone,
            List<RawTask> raw, Dictionary<string, string> itemMap, ref int zoneConditionCount,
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

            // 物品条件：建立 物品模板 → 任务名 映射（与地点无关，也不受完成状态影响）
            RecordItemQuest(condition, questName, itemMap);

            EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
            if (counter != null)
            {
                bool counterDone = parentDone || IsConditionDone(quest, counter);
                EFT.Quests.Condition source = infoOwner ?? counter;
                TraverseCollection(quest, questId, questName, counter.Conditions, source, depth + 1, counterDone,
                    raw, itemMap, ref zoneConditionCount, seenConditions);
                TraverseCollection(quest, questId, questName, condition.ChildConditions, source, depth + 1, counterDone,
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
                    BuildConditionInfo(infoOwner, condition, "前往指定地点"), conditionKey);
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
                    BuildConditionInfo(infoOwner, condition, "前往指定地点"), conditionKey);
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

                string info = BuildConditionInfo(infoOwner, condition, "在指定地点埋放物品");
                AddZoneIds(raw, ref zoneConditionCount, questId, questName, leave.zoneIds, info, conditionKey);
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

                string info = BuildConditionInfo(infoOwner, condition, "在指定地点放置标记");
                AddZoneIds(raw, ref zoneConditionCount, questId, questName, beacon.zoneIds, info, conditionKey);
                return;
            }

            // 4) 在指定区域内行动（如击杀敌人）；本身不单独判断 done，跟随父 CounterCreator 进度
            EFT.Quests.ConditionInZone inZone = condition.TryCast<EFT.Quests.ConditionInZone>();
            if (inZone != null)
            {
                string info = BuildConditionInfo(infoOwner, condition, "在指定区域行动");
                AddZoneIds(raw, ref zoneConditionCount, questId, questName, inZone.zoneIds, info, conditionKey);
            }
        }

        private static void RecordItemQuest(EFT.Quests.Condition condition, string questName,
            Dictionary<string, string> itemMap)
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

                        AddItemQuest(itemMap, templateId, questName);
                    }

                    return;
                }

                EFT.Quests.ConditionCompletableItem completable =
                    condition.TryCast<EFT.Quests.ConditionCompletableItem>();
                if (completable != null && !string.IsNullOrEmpty(completable.target))
                {
                    AddItemQuest(itemMap, completable.target, questName);
                }
            }
            catch
            {
                // 忽略单个条件的映射失败
            }
        }

        private static void AddItemQuest(Dictionary<string, string> map, string templateId, string questName)
        {
            if (string.IsNullOrEmpty(templateId) || string.IsNullOrEmpty(questName))
            {
                return;
            }

            string existing;
            if (!map.TryGetValue(templateId, out existing) || string.IsNullOrEmpty(existing))
            {
                map[templateId] = questName;
                return;
            }

            if (existing == questName
                || existing.StartsWith(questName + " / ", StringComparison.Ordinal)
                || existing.EndsWith(" / " + questName, StringComparison.Ordinal)
                || existing.IndexOf(" / " + questName + " / ", StringComparison.Ordinal) >= 0)
            {
                return;
            }

            map[templateId] = existing + " / " + questName;
        }

        private static void TraverseCollection(EFT.Quests.Quest quest, string questId, string questName,
            Diz.Binding.BindableList<EFT.Quests.Condition> collection, EFT.Quests.Condition infoOwner,
            int depth, bool parentDone, List<RawTask> raw, Dictionary<string, string> itemMap,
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
                    CollectCondition(quest, questId, questName, child, infoOwner, depth, parentDone,
                        raw, itemMap, ref zoneConditionCount, seenConditions);
                }
            }
        }

        private static void AddZoneIds(List<RawTask> raw, ref int zoneConditionCount, string questId,
            string questName, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray zoneIds, string info,
            string conditionId)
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

                AddRaw(raw, ref zoneConditionCount, questId, questName, zoneId, info, conditionId);
            }
        }

        private static void AddRaw(List<RawTask> raw, ref int zoneConditionCount, string questId, string questName,
            string zoneId, string info, string conditionId)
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

        private static string BuildConditionInfo(EFT.Quests.Condition infoOwner, EFT.Quests.Condition condition,
            string fallback)
        {
            string text = SafeConditionInfo(infoOwner ?? condition);
            if (string.IsNullOrEmpty(text))
            {
                text = SafeConditionInfo(condition);
            }

            return string.IsNullOrEmpty(text) ? fallback : text;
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

        private static string SafeConditionInfo(EFT.Quests.Condition condition)
        {
            try
            {
                if (condition != null)
                {
                    string text = condition.FormattedDescription;
                    if (!string.IsNullOrEmpty(text))
                    {
                        text = Sanitize(text).Replace("\r", " ").Replace("\n", " ").Trim();
                        if (text.Length > 40)
                        {
                            text = text.Substring(0, 40) + "…";
                        }

                        return text;
                    }
                }
            }
            catch
            {
                // 没有描述就留空
            }

            return string.Empty;
        }

        private static string SafeQuestName(EFT.Quests.Quest quest)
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
                // 退回通用名
            }

            return "任务地点";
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

            return chosen;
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
