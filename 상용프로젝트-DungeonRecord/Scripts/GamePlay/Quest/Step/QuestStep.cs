using System.Collections.Generic;

public abstract class QuestStep : IProgressTracker
{
    public string QuestID { get; private set; }
    public string StepID;
    public LString Objective;
    public LString Description;
    public abstract bool IsCompleted { get; }
    public abstract IEnumerable<EGameEventType> InterestedSignals { get; }

    protected int m_StepIndex;

    public abstract void LoadState(string state);
    public abstract string SaveState();
    public abstract void OnSignal(EGameEventType type, string id, int value);

    public void InitStep(string questID, int stepIndex, string state)
    {
        QuestID = questID;
        m_StepIndex = stepIndex;
        LoadState(state);
    }

    protected void ChangeStepState(string state)
    {
        ContentsManager.Instance.Get<QuestContents>().ChangeQuestStepState(QuestID, m_StepIndex, state);
    }

    public virtual void CompleteStep()
    {
        ProgressSignalRouter.Unregister(this);
        GameEventReporter.Report(EGameEventType.CompleteQuestStep, StepID);
        _ = ContentsManager.Instance.Get<QuestContents>().AdvanceQuest(QuestID);
    }

    public Quest GetQuest()
    {
        return ContentsManager.Instance.Get<QuestContents>().GetQuestById(QuestID);
    }

    public virtual string GetObjective()
    {
        return TextTokenResolver.Resolve(Objective.Value);
    }

    public virtual string GetDescription()
    {
        return TextTokenResolver.Resolve(Description.Value);
    }
}
