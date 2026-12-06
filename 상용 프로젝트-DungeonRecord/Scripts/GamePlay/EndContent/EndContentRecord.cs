using System.Collections.Generic;

[System.Serializable]
public class TowerParty
{
    public List<ECharacterType> Members = new();
    public bool IsLocked;
}

[System.Serializable]
public class TowerCharacterState
{
    public float HpRate = 1f;
    public float MpRate = 1f;
}

[System.Serializable]
public class TowerRecord
{
    public int NextFloor;
    public int BestFloor;
    public List<TowerParty> Parties = new();
    public Dictionary<ECharacterType, TowerCharacterState> CharacterStates = new();
}

[System.Serializable]
public class LabyrinthRecord
{
    public int BestScore;
}

[System.Serializable]
public class TrialRecord
{
    public string CycleKey;
    public HashSet<string> ClearedDungeonIDs = new();
}

[System.Serializable]
public class EndContentData
{
    public TowerRecord Tower = new();
    public LabyrinthRecord Labyrinth = new();
    public TrialRecord Trial = new();
}
