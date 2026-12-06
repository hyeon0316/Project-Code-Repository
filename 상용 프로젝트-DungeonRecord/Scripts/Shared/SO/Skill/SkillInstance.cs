
public class PassiveSkill
{
    public int TriggerCount { get; private set; }
    public PassiveSkillSO Data;
    public string GroupID;

    public PassiveSkill(PassiveSkillSO data, string groupID)
    {
        Data = data;
        GroupID = groupID;
    }

    public bool TryTrigger(IRandomSource random)
    {
        if (Data.MaxTriggerCount > 0 && TriggerCount >= Data.MaxTriggerCount)
            return false;

        if (Data.Chance < 1f && random.Value() >= Data.Chance)
            return false;

        TriggerCount++;
        return true;
    }

    public void ResetTriggerCount()
    {
        TriggerCount = 0;
    }
}

public class ActiveSkill
{
    public ActiveSkillSO Data;
    public ActiveSkill(ActiveSkillSO data)
    {
        Data = data;
    }
}