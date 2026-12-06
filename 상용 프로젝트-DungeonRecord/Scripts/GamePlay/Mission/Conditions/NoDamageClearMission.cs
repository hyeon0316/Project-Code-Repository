using System.Collections.Generic;

public class NoDamageClearMission : ConditionMission
{
    public override bool IsCompleted => m_Cleared;
    public override IEnumerable<EGameEventType> InterestedSignals => SIGNALS;
    private readonly string m_TargetDungeonID;
    private bool m_Cleared;
    private static readonly List<EGameEventType> SIGNALS = new() { EGameEventType.ClearDungeon };

    public NoDamageClearMission(string id, string targetDungeonID) : base(id)
    {
        m_TargetDungeonID = targetDungeonID;
    }

    public override void OnSignal(EGameEventType type, string id, int value)
    {
        if (m_Cleared)
            return;

        if (!string.IsNullOrEmpty(m_TargetDungeonID) && id != m_TargetDungeonID)
            return;

        if (!ContentsManager.Instance.Get<DungeonContents>().DungeonProgress.TookDamage)
        {
            m_Cleared = true;
            Complete();
        }
        else
        {
            NotifyProgressChanged();
        }
    }

    public override string SaveState() => m_Cleared ? "1" : "0";

    public override void LoadState(string state)
    {
        m_Cleared = state == "1";
    }
}
