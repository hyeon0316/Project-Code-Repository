using System.Collections.Generic;

public static class ProgressSignalRouter
{
    private static readonly Dictionary<EGameEventType, List<IProgressTracker>> m_Index = new();

    static ProgressSignalRouter()
    {
        GameEventReporter.OnReported += OnReported;
    }

    public static void Register(IProgressTracker tracker)
    {
        foreach (var signal in tracker.InterestedSignals)
        {
            if (!m_Index.TryGetValue(signal, out var list))
            {
                list = new List<IProgressTracker>();
                m_Index[signal] = list;
            }

            if (!list.Contains(tracker))
                list.Add(tracker);
        }
    }

    public static void Unregister(IProgressTracker tracker)
    {
        foreach (var signal in tracker.InterestedSignals)
        {
            if (m_Index.TryGetValue(signal, out var list))
                list.Remove(tracker);
        }
    }

    public static void Clear()
    {
        m_Index.Clear();
    }

    private static void OnReported(EGameEventType type, string id, int value)
    {
        if (!m_Index.TryGetValue(type, out var list) || list.Count == 0)
            return;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            list[i].OnSignal(type, id, value);
        }
    }
}
