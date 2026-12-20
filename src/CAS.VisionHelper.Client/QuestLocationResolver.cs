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
    /// 任务地点解析：
    ///   · 读取玩家 QuestBook 中状态为 Started 的任务；
    ///   · 遍历其条件（含 CounterCreator 内嵌子条件），收集需要到达 / 交互的区域：
    ///       VisitPlace / LocationTrigger（到达、操作指定地点）
    ///       LeaveItemAtLocation / PlaceBeacon（在指定地点埋放物品 / 放置信标）
    ///       InZone（在指定区域内击杀等，通常与 Kills 等条件同属一个 CounterCreator）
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
            _nextRefreshAt = 0f;
            _lastDiagSignature = null;
        }

        internal static List<QuestLocationPlacement> GetPlacements(EFT.Player me, float now)
        {
            if (me == null)
            {
                return null;
            }

            if (_placements == null || now >= _nextRefreshAt)
            {
                _nextRefreshAt = now + 0.75f;
                Rebuild(me);
            }

            return _placements;
        }

        private static void Rebuild(EFT.Player me)
        {
            var raw = new List<RawTask>(32);
            int activeQuests = 0;
            int zoneConditionCount = 0;
            int conditionTotal = 0;

            try
            {
                CollectQuestTasks(me, raw, ref activeQuests, ref zoneConditionCount, ref conditionTotal);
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
                List<Transform> anchors;
                if (_zoneIndex == null || !_zoneIndex.TryGetValue(task.ZoneId, out anchors)
                    || anchors == null || anchors.Count == 0)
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

            string signature = activeQuests + "|" + conditionTotal + "|" + raw.Count + "|" + placements.Count
                               + "|" + _triggerCount + "|" + _questObjectCount + "|" + string.Join(",", unresolved);
            if (signature != _lastDiagSignature && (activeQuests > 0 || raw.Count > 0))
            {
                _lastDiagSignature = signature;
                string unresolvedText = unresolved.Count == 0
                    ? "无"
                    : string.Join("；", unresolved.GetRange(0, Mathf.Min(unresolved.Count, 8)))
                      + (unresolved.Count > 8 ? " 等" : string.Empty);
                VisionHelperPlugin.Logger?.LogInfo(
                    $"[任务地点] 进行中任务={activeQuests} 条件总数={conditionTotal} 地点条件={zoneConditionCount} " +
                    $"区域={raw.Count} 触发器={_triggerCount} 任务对象={_questObjectCount} 标记={placements.Count} 未匹配={unresolvedText}");
            }
        }

        private static void CollectQuestTasks(EFT.Player me, List<RawTask> raw, ref int activeQuests,
            ref int zoneConditionCount, ref int conditionTotal)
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
                bool enumerated = false;

                try
                {
                    Il2CppSystem.Collections.Generic.IEnumerable<EFT.Quests.Condition> conditions =
                        quest.GetConditions<EFT.Quests.Condition>(EFT.Quests.EQuestStatus.Started);
                    if (conditions != null)
                    {
                        var enumerator = conditions.GetEnumerator();
                        while (enumerator != null && enumerator.MoveNext())
                        {
                            EFT.Quests.Condition condition = enumerator.Current;
                            if (condition != null)
                            {
                                enumerated = true;
                                conditionTotal++;
                                CollectCondition(quest, questId, questName, condition, null, 0,
                                    raw, ref zoneConditionCount, seenConditions);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    VisionHelperPlugin.Logger?.LogDebug("[任务地点] 遍历任务条件失败（" + questName + "）：" + ex.Message);
                }

                // 兜底：直接从 Conditions 字典取 Started 状态的条件集合
                if (!enumerated)
                {
                    try
                    {
                        EFT.Quests.ConditionsDict dict = quest.Conditions;
                        EFT.Quests.ConditionCollection collection = null;
                        if (dict != null
                            && dict.TryGetValue(EFT.Quests.EQuestStatus.Started, out collection)
                            && collection != null)
                        {
                            int conditionCount = collection.Count;
                            for (int k = 0; k < conditionCount; k++)
                            {
                                EFT.Quests.Condition condition = collection[k];
                                if (condition == null)
                                {
                                    continue;
                                }

                                conditionTotal++;
                                CollectCondition(quest, questId, questName, condition, null, 0,
                                    raw, ref zoneConditionCount, seenConditions);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        VisionHelperPlugin.Logger?.LogDebug("[任务地点] 读取任务条件字典失败（" + questName + "）：" + ex.Message);
                    }
                }
            }
        }

        private static void CollectCondition(EFT.Quests.Quest quest, string questId, string questName,
            EFT.Quests.Condition condition, EFT.Quests.Condition infoOwner, int depth, List<RawTask> raw,
            ref int zoneConditionCount, HashSet<string> seenConditions)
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

            EFT.Quests.ConditionCounterCreator counter = condition.TryCast<EFT.Quests.ConditionCounterCreator>();
            if (counter != null)
            {
                if (IsConditionDone(quest, counter))
                {
                    return;
                }

                EFT.Quests.Condition source = infoOwner ?? counter;
                TraverseCollection(quest, questId, questName, counter.Conditions, source, depth + 1,
                    raw, ref zoneConditionCount, seenConditions);
                TraverseCollection(quest, questId, questName, condition.ChildConditions, source, depth + 1,
                    raw, ref zoneConditionCount, seenConditions);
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

        private static void TraverseCollection(EFT.Quests.Quest quest, string questId, string questName,
            Diz.Binding.BindableList<EFT.Quests.Condition> collection, EFT.Quests.Condition infoOwner,
            int depth, List<RawTask> raw, ref int zoneConditionCount, HashSet<string> seenConditions)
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
                    CollectCondition(quest, questId, questName, child, infoOwner, depth,
                        raw, ref zoneConditionCount, seenConditions);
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
                        try
                        {
                            transform = obj.transform;
                            id = obj.Id;
                        }
                        catch
                        {
                            transform = null;
                        }

                        AddZoneTransform(index, id, transform);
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
            try
            {
                return quest.IsConditionDone(condition);
            }
            catch
            {
                return false;
            }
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
                    string name = quest.Name;
                    if (!string.IsNullOrEmpty(name))
                    {
                        return Sanitize(LocalizeText(name));
                    }

                    EFT.Quests.QuestTemplate template = quest.Template;
                    if (template != null && !string.IsNullOrEmpty(template.Name))
                    {
                        return Sanitize(LocalizeText(template.Name));
                    }
                }
            }
            catch
            {
                // 退回通用名
            }

            return "任务地点";
        }

        private static string SafeQuestId(EFT.Quests.Quest quest)
        {
            try
            {
                if (quest != null)
                {
                    string id = quest.Id;
                    if (!string.IsNullOrEmpty(id))
                    {
                        return id;
                    }

                    EFT.Quests.QuestTemplate template = quest.Template;
                    if (template != null && !string.IsNullOrEmpty(template.Id))
                    {
                        return template.Id;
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
