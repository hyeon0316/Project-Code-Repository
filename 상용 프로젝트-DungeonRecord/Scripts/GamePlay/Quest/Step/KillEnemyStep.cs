using System;
using System.Collections.Generic;

public class KillEnemyStep : QuestStep
{
    public override bool IsCompleted => m_CurKilledCount >= m_TargetEnemyCount;

    public override IEnumerable<EGameEventType> InterestedSignals => m_Signals;
    private readonly List<EGameEventType> m_Signals = new() { EGameEventType.KillEnemy };

    private int m_TargetEnemyCount;
    private string m_TargetEnemyID; // 빈 문자열이면 아무 적이나 카운트
    private int m_CurKilledCount;

    public KillEnemyStep(string targetEnemyID, int targetEnemyCount)
    {
        m_TargetEnemyID = targetEnemyID;
        m_TargetEnemyCount = targetEnemyCount;
    }

    public override void LoadState(string state)
    {
        if (!int.TryParse(state, out var v))
            v = 0;
        m_CurKilledCount = Math.Min(v, m_TargetEnemyCount);
    }

    public override string SaveState()
    {
        return m_CurKilledCount.ToString();
    }

    public override void OnSignal(EGameEventType type, string id, int value)
    {
        if (IsCompleted)
            return;
        if (!string.IsNullOrEmpty(m_TargetEnemyID) && id != m_TargetEnemyID)
            return;

        m_CurKilledCount = Math.Min(m_CurKilledCount + value, m_TargetEnemyCount);
        ChangeStepState(SaveState());

        if (IsCompleted)
            CompleteStep();
    }

    public override string GetObjective()
    {
        string objective = string.IsNullOrEmpty(m_TargetEnemyID)
            ? string.Format(Objective.Value, m_TargetEnemyCount)
            : string.Format(Objective.Value, $"{{enemy:{m_TargetEnemyID}}}", m_TargetEnemyCount);

        return $"{TextTokenResolver.Resolve(objective)} ({m_CurKilledCount}/{m_TargetEnemyCount})";
    }
}
