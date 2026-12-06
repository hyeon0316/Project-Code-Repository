using System.Collections.Generic;

public class Ally : Character
{
    public ECharacterType CharType { get; private set; }
    public CharacterExpTranslation XPTranslation;

    private List<EquippableItem> m_EquipItems = new(5);
    private Dictionary<string, int> m_SkillLevelDic;

    public int LevelModPhase => XPTranslation.CurModPhase;
    public int DupeModPhase { get; private set; }
    public int DupeTokenOwned { get; private set; }
    public bool CanAscend => XPTranslation.NeedsAscension
        && LevelModPhase < UserManager.Instance.WorldModPhase;

    private Dictionary<string, int> m_DupeSkillBonusDic = new();
    private List<DupePassiveSO> m_DupePassives = new();
    private HashSet<WearableSetsEffectEntry> m_ActiveSets = new();

    public Ally(ECharacterType type)
    {
        m_SkillLevelDic = new();
        XPTranslation = new();
        CharType = type;
        var baseInfo = SODatabase.GetCharacterBaseInfo(type);
        Init(XPTranslation.CurLevel, baseInfo.StatGrowthID, LevelModPhase);
        ApplyBaseAlwaysPassives();
        ApplyAllDupeEffects();
    }

    private void Init(int level, string growthID, int modPhase)
    {
        var statScaling = BDatabase.CharacterTable.GetStatScaling(growthID, level, modPhase);
        var baseStat = BDatabase.CharacterTable.BaseStatDic[CharType];

        MaxHp.SetBaseValue(baseStat.HP * statScaling.HPScale);
        MaxMp.SetBaseValue(baseStat.MP * statScaling.MPScale);
        Attack.SetBaseValue(baseStat.ATK * statScaling.ATKScale);
        Defense.SetBaseValue(baseStat.DEF * statScaling.DEFScale);
        Speed.SetBaseValue(baseStat.Speed);
    }

    public Ally(CharacterRecord record,
        Dictionary<long, ECharacterType> equipOwners)
    {
        XPTranslation = new();
        CharType = record.Type;

        var inventoryContents = ContentsManager.Instance.Get<InventoryContents>();
        foreach (var pair in equipOwners)
        {
            //dict는 전 캐릭터 공용이라 내 것만 골라야 한다.
            if (pair.Value != CharType)
                continue;

            var item = inventoryContents.FindEquippableItem(pair.Key);
            if (item == null)
                throw new System.Exception($"[Suspect] Item not found in inventory. {pair.Key} {pair.Value}");

            item.Equip(this);
            m_EquipItems.Add(item);
        }

        DupeModPhase = record.DupeTokenUsed;
        DupeTokenOwned = record.DupeTokenOwned;
        m_SkillLevelDic = record.SkillLevelDic;
        //AddExp가 페이즈 상한을 보므로 단계를 먼저 넣어야 한다. 순서가 바뀌면 레벨이 0단계 상한으로 깎인다.
        XPTranslation.SetModPhase(record.LevelModPhase);
        XPTranslation.AddExp(record.TotalExp);
        var baseInfo = SODatabase.GetCharacterBaseInfo(record.Type);
        Init(XPTranslation.CurLevel, baseInfo.StatGrowthID, LevelModPhase);
        ApplyBaseAlwaysPassives();
        ApplyAllDupeEffects();
        RefreshSetsEffects();
    }

    public void GainXp(long xp)
    {
        if (XPTranslation.AddExp(xp))
        {
            var baseInfo = SODatabase.GetCharacterBaseInfo(CharType);
            Init(XPTranslation.CurLevel, baseInfo.StatGrowthID, LevelModPhase);
        }
    }

    public void Ascend()
    {
        XPTranslation.SetModPhase(LevelModPhase + 1);
        var baseInfo = SODatabase.GetCharacterBaseInfo(CharType);
        Init(XPTranslation.CurLevel, baseInfo.StatGrowthID, LevelModPhase);
    }

    public void UpgradeDupePhase()
    {
        var baseInfo = SODatabase.GetCharacterBaseInfo(CharType);
        if (DupeModPhase >= baseInfo.DupeEffects.Count)
            return;

        ApplyDupeEffect(baseInfo.DupeEffects[DupeModPhase]);
        DupeModPhase++;
    }

    public IReadOnlyList<DupePassiveSO> GetDupePassives()
    {
        return m_DupePassives;
    }

    private void ApplyAllDupeEffects()
    {
        var baseInfo = SODatabase.GetCharacterBaseInfo(CharType);
        for (int i = 0; i < DupeModPhase && i < baseInfo.DupeEffects.Count; i++)
        {
            ApplyDupeEffect(baseInfo.DupeEffects[i]);
        }
    }

    private void ApplyDupeEffect(DupeEffectSO effect)
    {
        if (effect is DupeStatSO stat)
            AddStatValue(stat.StatType, stat.Value, stat);
        else if (effect is DupeSkillLevelSO skill)
            m_DupeSkillBonusDic[skill.SkillID] = skill.BonusLevel;
        else if (effect is DupePassiveSO passive)
        {
            m_DupePassives.Add(passive);
            ApplyAlwaysPassive(passive.Passive);
        }
    }

    private void ApplyBaseAlwaysPassives()
    {
        var group = SODatabase.GetCharacterBaseInfo(CharType).PassiveSkillGroup;
        if (group == null || group.Skills == null)
            return;

        float scalingValue = BDatabase.GetSkillScalingValue(group.ID, GetSkillLevel(group.ID));
        foreach (var passive in group.Skills)
            ApplyAlwaysPassive(passive, scalingValue);
    }

    private void RemoveBaseAlwaysPassives()
    {
        var group = SODatabase.GetCharacterBaseInfo(CharType).PassiveSkillGroup;
        if (group == null || group.Skills == null)
            return;

        foreach (var passive in group.Skills)
        {
            if (passive == null || passive.TriggerType != EffectTriggerType.None)
                continue;

            EquipEffectApplier.Remove(this, passive.EffectIDs, passive);
        }
    }

    /// <summary>상시(None) 패시브의 스탯 효과는 캐릭터 스탯에 영구 적용된다. 던전 State는 이를 복제해 쓴다.</summary>
    private void ApplyAlwaysPassive(PassiveSkillSO passive, float scalingValue = 1f)
    {
        if (passive == null || passive.TriggerType != EffectTriggerType.None)
            return;

        EquipEffectApplier.Apply(this, passive.EffectIDs, passive, scalingValue);
    }

    public void EquipItem(EquippableItem item, ECharacterType type)
    {
        var contents = ContentsManager.Instance.Get<CharacterDataContents>();
        var equippedItem = m_EquipItems.Find(i => i.Info.Base.Type == item.Info.Base.Type);
        if (equippedItem != null)
            UnEquipItem(equippedItem);

        item.Equip(this);
        m_EquipItems.Add(item);
        contents.AddEquipItemOnwer(item.InstanceID, type);
        RefreshSetsEffects();
    }

    public void UnEquipItem(EquippableItem item)
    {
        var contents = ContentsManager.Instance.Get<CharacterDataContents>();
        item.UnEquip(this);
        m_EquipItems.Remove(item);
        contents.RemoveEquipItemOnwer(item.InstanceID);
        RefreshSetsEffects();
    }

    /// <summary>
    /// 강화로 바뀐 장비 수치를 다시 적용한다. UnEquip은 값이 아닌 출처로 modifier를 지우므로
    /// 아이템을 먼저 갱신한 뒤 호출해도 된다. UnEquipItem과 달리 착용자 기록은 건드리지 않는다.
    /// </summary>
    public void ReapplyEquipItem(EquippableItem item)
    {
        item.UnEquip(this);
        item.Equip(this);
    }

    private void RefreshSetsEffects()
    {
        var equippedCountDic = new Dictionary<WearableSetsEffectEntry, int>();
        foreach (var item in m_EquipItems)
        {
            if (item.Info is not WearableItemData wearable || wearable.SetsEffect == null)
                continue;

            equippedCountDic.TryGetValue(wearable.SetsEffect, out int count);
            equippedCountDic[wearable.SetsEffect] = count + 1;
        }

        //해제된 세트를 먼저 걷어낸다. 순회 중 수정되지 않도록 복사본을 돈다.
        var activeSets = new List<WearableSetsEffectEntry>(m_ActiveSets);
        foreach (var entry in activeSets)
        {
            equippedCountDic.TryGetValue(entry, out int equipped);
            if (equipped >= entry.TotalCount)
                continue;

            EquipEffectApplier.Remove(this, entry.Effects, entry.TriggerTypes, entry);
            m_ActiveSets.Remove(entry);
        }

        foreach (var pair in equippedCountDic)
        {
            var entry = pair.Key;
            if (entry.TotalCount == 0 || pair.Value < entry.TotalCount
                || m_ActiveSets.Contains(entry))
                continue;

            EquipEffectApplier.Apply(this, entry.Effects, entry.TriggerTypes, entry);
            m_ActiveSets.Add(entry);
        }
    }

    public IEnumerable<WearableSetsEffectEntry> GetActiveSetsEntries()
    {
        return m_ActiveSets;
    }

    /// <summary>
    /// 장비(무기/방어구)와 발동 중인 세트 효과가 해당 스탯에 더해준 수치.
    /// 장비를 제외한 나머지 보정은 제외된다.
    /// </summary>
    public float GetEquipContribution(EBonusStatType statType)
    {
        return GetStatByType(statType).GetContribution(IsEquipSource);
    }

    private bool IsEquipSource(StatModifier mod)
    {
        return mod.Source is EquippableItem || mod.Source is WearableSetsEffectEntry;
    }

    public void LevelUpSkill(string skillID)
    {
        int curLevel = GetBaseSkillLevel(skillID);
        SetSkillLevel(skillID, curLevel + 1);

        var group = SODatabase.GetCharacterBaseInfo(CharType).PassiveSkillGroup;
        if (group != null && group.ID == skillID)
        {
            RemoveBaseAlwaysPassives();
            ApplyBaseAlwaysPassives();
        }
    }

    public void SetSkillLevel(string skillID, int level)
    {
        m_SkillLevelDic[skillID] = level;
    }

    public int GetSkillLevel(string skillID)
    {
        int level = GetBaseSkillLevel(skillID);
        if (m_DupeSkillBonusDic.TryGetValue(skillID, out int bonus))
            level += bonus;

        return level;
    }

    public int GetBaseSkillLevel(string skillID)
    {
        if (m_SkillLevelDic.TryGetValue(skillID, out int level))
            return level;
        else
            return 1;
    }

    public IReadOnlyList<EquippableItem> GetEquipItems()
    {
        return m_EquipItems;
    }

    public void AddDupeTokenOnwed()
    {
        DupeTokenOwned++;
    }

    public void SetDupeTokenOwned(int count)
    {
        DupeTokenOwned = count;
    }

    public CharacterRecord ToRecord()
    {
        return new CharacterRecord
        {
            Type = CharType,
            SkillLevelDic = m_SkillLevelDic,
            TotalExp = XPTranslation.GetTotalAccumulatedExp(),
            LevelModPhase = LevelModPhase,
            DupeTokenUsed = DupeModPhase,
            DupeTokenOwned = DupeTokenOwned
        };
    }
}
