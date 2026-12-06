using System;
using System.Collections.Generic;

public class CounterMission : IProgressTracker
{
    public string QuestID { get; private set; }
    public int CurValue { get; private set; }
    public int GoalValue { get; private set; }
    public bool IsCompleted => CurValue >= GoalValue;
    public IEnumerable<EGameEventType> InterestedSignals => m_Signals;
    public event Action<IProgressTracker> OnCompleted;
    public event Action<IProgressTracker> OnProgressChanged;

    /// <summary>
    /// targetID가 빈 문자열이면 아무 대상이나 카운트. 채우면 해당 id 신호만 카운트.
    /// </summary>
    private readonly string m_TargetID;
    private readonly List<EGameEventType> m_Signals;


    public CounterMission(string id, EGameEventType signal, string targetID, int goalValue)
    {
        QuestID = id;
        m_TargetID = targetID;
        GoalValue = goalValue;
        m_Signals = new List<EGameEventType> { signal };
    }

    public void OnSignal(EGameEventType type, string id, int value)
    {
        if (IsCompleted)
            return;
        if (!m_Signals.Contains(type))
            return;
        if (!string.IsNullOrEmpty(m_TargetID) && id != m_TargetID)
            return;

        CurValue = Math.Min(CurValue + value, GoalValue);
        OnProgressChanged?.Invoke(this);

        if (IsCompleted)
        {
            ProgressSignalRouter.Unregister(this);
            OnCompleted?.Invoke(this);
        }
    }

    public string SaveState()
    {
        return CurValue.ToString();
    }

    public void LoadState(string state)
    {
        if (!int.TryParse(state, out var v))
            v = 0;
        CurValue = Math.Min(v, GoalValue);
    }
}
