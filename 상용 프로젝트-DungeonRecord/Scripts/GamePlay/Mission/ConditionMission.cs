using System;
using System.Collections.Generic;

/// <summary>
/// 복합 조건 미션 베이스 클래스.
/// 여러 신호를 구독하고 내부 상태로 조건 충족 여부를 평가한다.
/// 예: 무피격 클리어(TakeDamage + ClearDungeon), 특정 퀘스트 완료(CompleteQuest).
/// 조건별 파생 클래스에서 InterestedSignals와 OnSignal을 구현한다.
/// </summary>
public abstract class ConditionMission : IProgressTracker
{
    public string QuestID { get; private set; }
    public abstract bool IsCompleted { get; }
    public abstract IEnumerable<EGameEventType> InterestedSignals { get; }

    public event Action<IProgressTracker> OnCompleted;
    public event Action<IProgressTracker> OnProgressChanged;

    protected ConditionMission(string id)
    {
        QuestID = id;
    }

    public abstract void OnSignal(EGameEventType type, string id, int value);
    public abstract string SaveState();
    public abstract void LoadState(string state);

    protected void Complete()
    {
        ProgressSignalRouter.Unregister(this);
        OnCompleted?.Invoke(this);
    }

    protected void NotifyProgressChanged()
    {
        OnProgressChanged?.Invoke(this);
    }
}
