public static class QuestStepFactory
{
    public static QuestStep Create(QuestStepDataSO data)
    {
        QuestStep step = data switch
        {
            KillEnemyStepDataSO d => new KillEnemyStep(d.TargetEnemyID, d.TargetCount),
            TalkActorStepDataSO d => new TalkActorStep(d.ActorID, d.Dialogue),
            DungeonEntryStepDataSO d => new DungeonEntryStep(d.DungeonID),
            DungeonClearStepDataSO d => new DungeonClearStep(d.DungeonID),
            _ => throw new System.NotImplementedException($"Unhandled QuestStepDataSO type: {data.GetType().Name}")
        };

        step.Objective = new LString(data.ObjectiveKey);
        step.Description = new LString(data.Description);
        step.StepID = data.ID;
        return step;
    }
}
