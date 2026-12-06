using System.Collections.Generic;

public interface IProgressTracker
{
    public string QuestID { get; }
    public IEnumerable<EGameEventType> InterestedSignals { get; }
    public bool IsCompleted { get; }
    public void OnSignal(EGameEventType type, string id, int value);
    public string SaveState();
    public void LoadState(string state);
}
