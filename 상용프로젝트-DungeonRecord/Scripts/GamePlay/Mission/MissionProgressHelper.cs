using System;
using System.Collections.Generic;
using System.Linq;

public static class MissionProgressHelper
{
    public static event Action<MissionEntry> OnMissionCompleted;
    public static event Action<EMissionCategory> OnProgressChanged;

    private static readonly Dictionary<EMissionCategory, Dictionary<string, MissionProgress>> m_Stores = new();
    private static readonly Dictionary<string, IProgressTracker> m_Trackers = new();

    public static void RegisterStore(EMissionCategory category, Dictionary<string, MissionProgress> store, HashSet<string> excludeIDs = null)
    {
        m_Stores[category] = store;

        foreach (var entry in BDatabase.MissionDic.Values)
        {
            if (entry.Category != category)
                continue;

            if (excludeIDs != null && excludeIDs.Contains(entry.MissionID))
                continue;

            if (!store.ContainsKey(entry.MissionID))
                store[entry.MissionID] = new MissionProgress { State = "" };

            RegisterTracker(entry, store[entry.MissionID]);
        }
    }

    public static void RemoveTracker(string missionID)
    {
        if (m_Trackers.TryGetValue(missionID, out var tracker))
        {
            ProgressSignalRouter.Unregister(tracker);
            m_Trackers.Remove(missionID);
        }
    }

    public static void RestoreTracker(string missionID, MissionProgress progress)
    {
        if (!BDatabase.MissionDic.TryGetValue(missionID, out var entry))
            return;
        if (!m_Stores.TryGetValue(entry.Category, out var store))
            return;
        store[missionID] = progress;
        RegisterTracker(entry, progress);
    }

    public static void Clear()
    {
        m_Trackers.Clear();
        m_Stores.Clear();
    }

    private static void RegisterTracker(MissionEntry entry, MissionProgress progress)
    {
        if (progress.IsClaimed)
            return;

        IProgressTracker tracker = entry.ConditionType switch
        {
            EMissionConditionType.None => new CounterMission(entry.MissionID, entry.EventType, entry.TargetID, entry.GoalValue),
            EMissionConditionType.NoDamageClear => new NoDamageClearMission(entry.MissionID, entry.TargetID),
            _ => throw new System.NotImplementedException($"Unknown ConditionType: {entry.ConditionType}")
        };
        tracker.LoadState(progress.State);

        void OnProgress(IProgressTracker t)
        {
            progress.State = t.SaveState();
            OnProgressChanged?.Invoke(entry.Category);
        }
        void OnComplete(IProgressTracker t)
        {
            progress.State = t.SaveState();
            OnMissionCompleted?.Invoke(entry);
            OnProgressChanged?.Invoke(entry.Category);
        }

        if (tracker is CounterMission counter)
        {
            counter.OnProgressChanged += OnProgress;
            counter.OnCompleted += OnComplete;
        }
        else if (tracker is ConditionMission condition)
        {
            condition.OnProgressChanged += OnProgress;
            condition.OnCompleted += OnComplete;
        }


        m_Trackers[entry.MissionID] = tracker;

        if (!tracker.IsCompleted)
            ProgressSignalRouter.Register(tracker);
    }

    public static MissionProgress GetProgress(string missionID)
    {
        if (!BDatabase.MissionDic.TryGetValue(missionID, out var entry))
            return null;
        if (!m_Stores.TryGetValue(entry.Category, out var store))
            return null;
        store.TryGetValue(missionID, out var progress);
        return progress;
    }

    public static bool IsCompleted(string missionID)
    {
        if (!m_Trackers.TryGetValue(missionID, out var tracker))
            return false;
        return tracker.IsCompleted;
    }

    public static bool HasAnyClaimable(EMissionCategory category)
    {
        if (!m_Stores.TryGetValue(category, out var store))
            return false;

        foreach (var entry in BDatabase.MissionDic.Values)
        {
            if (entry.Category != category) continue;
            if (!store.TryGetValue(entry.MissionID, out var progress)) continue;
            if (!progress.IsClaimed
                && m_Trackers.TryGetValue(entry.MissionID, out var tracker)
                && tracker.IsCompleted)
                return true;
        }
        return false;
    }

    public static List<MissionEntry> GetMissions(EMissionCategory category, EMissionType type)
    {
        return BDatabase.MissionDic.Values
            .Where(e => e.Category == category && e.MissionType == type)
            .OrderBy(e => GetSortOrder(e.MissionID))
            .ToList();
    }

    private static int GetSortOrder(string missionID)
    {
        var progress = GetProgress(missionID);
        if (progress == null || progress.IsClaimed)
            return 2;
        return IsCompleted(missionID) ? 0 : 1;
    }

    public static void ResetProgress(EMissionCategory category, EMissionType type)
    {
        if (!m_Stores.TryGetValue(category, out var store))
            return;

        foreach (var entry in BDatabase.MissionDic.Values)
        {
            if (entry.Category != category || entry.MissionType != type) continue;
            if (!store.TryGetValue(entry.MissionID, out var progress)) continue;

            if (m_Trackers.TryGetValue(entry.MissionID, out var old))
            {
                ProgressSignalRouter.Unregister(old);
                m_Trackers.Remove(entry.MissionID);
            }

            progress.State = "";
            progress.IsClaimed = false;
            RegisterTracker(entry, progress);
        }
    }
}
