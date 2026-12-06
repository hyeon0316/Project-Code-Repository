using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

public class EndContentContents : IManagableContents
{
    private EndContentData m_Data = new();
    private bool m_IsDataChanged;

    public void Initialize()
    {
        LoadData();

        SaveManager.Instance.OnSaveTime += SaveData;
        ApplicationEventsManager.Instance.OnExit += SaveData;
        ApplicationEventsManager.Instance.OnPause += SaveData;
    }

    public void UnInitialize()
    {
        SaveManager.Instance.OnSaveTime -= SaveData;
        ApplicationEventsManager.Instance.OnExit -= SaveData;
        ApplicationEventsManager.Instance.OnPause -= SaveData;
    }

    public void OnUpdate(float deltaTime)
    {
    }

    public bool IsPermanent(EEndContentType type)
    {
        return type != EEndContentType.SeasonTrial;
    }

    public T GetContent<T>(EEndContentType type) where T : EndContentSO
    {
        if (IsPermanent(type))
            return SODatabase.EndContentList.Find(s => s.ContentType == type) as T;

        string seasonID = BDatabase.GetTrialSeasonID(TrialCycle.GetCurrentIndex());
        if (seasonID == null)
            return null;

        return SODatabase.FindEndContent(seasonID) as T;
    }

    public string GetTrialClaimKey(string rewardID)
    {
        return $"{TrialCycle.GetKey(TrialCycle.GetCurrentIndex())}_{rewardID}";
    }

    public TowerRecord GetTowerRecord()
    {
        return m_Data.Tower;
    }

    public LabyrinthRecord GetLabyrinthRecord()
    {
        return m_Data.Labyrinth;
    }

    public TrialRecord GetTrialRecord()
    {
        if (GetContent<SeasonTrialSO>(EEndContentType.SeasonTrial) == null)
            return null;

        string cycleKey = TrialCycle.GetKey(TrialCycle.GetCurrentIndex());
        if (m_Data.Trial.CycleKey != cycleKey)
        {
            m_Data.Trial = new TrialRecord { CycleKey = cycleKey };
            m_IsDataChanged = true;
        }
        return m_Data.Trial;
    }

    public TowerRecord GetTowerRecord(int partySlotCount)
    {
        var record = GetTowerRecord();
        if (record == null)
            return null;

        while (record.Parties.Count < partySlotCount)
        {
            record.Parties.Add(new TowerParty());
            m_IsDataChanged = true;
        }
        return record;
    }

    public TowerCharacterState GetTowerCharacterState(ECharacterType type)
    {
        var record = GetTowerRecord();
        if (record != null && record.CharacterStates.TryGetValue(type, out var state))
            return state;

        return new TowerCharacterState();
    }

    public int FindTowerPartyIndex(ECharacterType type)
    {
        var record = GetTowerRecord();
        if (record == null)
            return -1;

        return record.Parties.FindIndex(p => p.Members.Contains(type));
    }

    public void SetTowerPartyMembers(int partyIndex, List<ECharacterType> members)
    {
        var record = GetTowerRecord();
        if (record == null || record.Parties[partyIndex].IsLocked)
            return;

        record.Parties[partyIndex].Members = new List<ECharacterType>(members);
        m_IsDataChanged = true;
        SaveData();
    }

    public void RecordTowerClear(int floor, int partyIndex, Dictionary<ECharacterType, TowerCharacterState> states)
    {
        var record = GetTowerRecord();
        if (record == null || floor != record.NextFloor)
            return;

        foreach (var pair in states)
            record.CharacterStates[pair.Key] = pair.Value;
        record.Parties[partyIndex].IsLocked = true;
        record.NextFloor++;
        record.BestFloor = Math.Max(record.BestFloor, record.NextFloor);
        m_IsDataChanged = true;
        SaveData();
    }

    public void ResetTower()
    {
        var record = GetTowerRecord();
        if (record == null)
            return;

        record.NextFloor = 0;
        foreach (var party in record.Parties)
            party.IsLocked = false;
        record.CharacterStates.Clear();
        m_IsDataChanged = true;
        SaveData();
    }

    public void RecordLabyrinthScore(int score)
    {
        var record = GetLabyrinthRecord();
        if (record == null || score <= record.BestScore)
            return;

        record.BestScore = score;
        m_IsDataChanged = true;
        SaveData();
    }

    public bool IsTrialDungeon(DungeonSO dungeon)
    {
        var season = GetContent<SeasonTrialSO>(EEndContentType.SeasonTrial);
        return season != null && season.Dungeons.Contains(dungeon);
    }

    public void RecordTrialClear(string dungeonID)
    {
        var record = GetTrialRecord();
        if (record == null || !record.ClearedDungeonIDs.Add(dungeonID))
            return;

        m_IsDataChanged = true;
        SaveData();
    }

    private void LoadData()
    {
        var jsonData = DataManager.Instance.GetJsonData(GlobalVariable.CONTENTS_END_CONTENT_KEY);
        if (jsonData == null)
            return;

        m_Data = JsonConvert.DeserializeObject<EndContentData>(jsonData.ToString());
    }

    private void SaveData()
    {
        if (!m_IsDataChanged)
            return;

        SaveManager.Instance.SaveCloudData(GlobalVariable.CONTENTS_END_CONTENT_KEY, m_Data).ContinueWith(success =>
        {
            if (!success)
            {
                HDebug.LogError("[EndContent] SaveData failed");
                return;
            }
            m_IsDataChanged = false;
        }).Forget();
    }
}
