using System;
using System.Linq;
using Newtonsoft.Json;
using System.Collections.Generic;
using BackEnd.BackndLitJson;
using UnityEngine;

public class ItemTable
{
    public Dictionary<int, ItemData> ItemDataDic = new();
    public List<ItemData> CharacterExpItems { get; private set; } = new();
    public List<ItemData> WeaponExpItems { get; private set; } = new();
    public List<ItemData> WearableExpItems { get; private set; } = new();
    public Dictionary<int, WeaponItemEntry> WeaponItemDic = new();
    public Dictionary<string, WearableSetsEffectEntry> WearableSetsEffectDic = new();
    public Dictionary<EItemType, List<WearableTypeMainEntry>> WearableTypeMainDic = new();
    public Dictionary<EBonusStatType, WearableSubStatEntry> WearableSubStatDic = new();
    public Dictionary<string, Dictionary<int, List<WeaponGrowthCurveEntry>>> WeaponGrowthDic = new();
    public Dictionary<ERarityType, Dictionary<int, int>> WeaponMaxLevelPerPhase = new();
    public Dictionary<ERarityType, List<WeaponExpEntry>> WeaponExpDic = new();
    public Dictionary<ERarityType, List<WearableExpEntry>> WearableExpDic = new();

    private List<ItemBaseEntry> m_ItemBaseList;

    public void SetItemBaseEntry(string json)
    {
        var jsonData = JsonMapper.ToObject(json);
        m_ItemBaseList = new List<ItemBaseEntry>();
        for (int i = 0; i < jsonData.Count; i++)
        {
            var entry = new ItemBaseEntry();
            var entryJson = jsonData[i];
            entry.ItemID = int.Parse(entryJson["ItemID"].ToString());
            entry.Type = Enum.Parse<EItemType>(entryJson["Type"].ToString());
            entry.NameKey = entryJson["Name"].ToString();
            entry.FlavorTextKey = entryJson["FlavorText"].ToString();
            entry.SpriteAddress = entryJson["SpriteAddress"].ToString();
            string dropSources = entryJson["DropSources"].ToString();
            entry.DropSources = string.IsNullOrEmpty(dropSources)
                ? Array.Empty<string>()
                : dropSources.Split(';');
            entry.Param = entryJson["Param"].ToString();
            m_ItemBaseList.Add(entry);
        }
    }

    public void SetWeaponItemEntry(string json)
    {
        var jsonData = JsonMapper.ToObject(json);
        for (int i = 0; i < jsonData.Count; i++)
        {
            var entry = new WeaponItemEntry();
            var entryJson = jsonData[i];
            entry.ItemID = int.Parse(entryJson["ItemID"].ToString());
            entry.CurveID = entryJson["CurveID"].ToString();
            entry.SubStatType = (EBonusStatType)Enum.Parse(typeof(EBonusStatType), entryJson["SubStatType"].ToString());
            entry.Effects = entryJson["Effects"].ToString().Split(';');
            WeaponItemDic[entry.ItemID] = entry;
        }
    }

    public void SetWeaponGrowthCurveEntry(string json)
    {
        var jsonData = JsonMapper.ToObject(json);
        for (int i = 0; i < jsonData.Count; i++)
        {
            var entry = new WeaponGrowthCurveEntry();
            var entryJson = jsonData[i];
            entry.CurveID = entryJson["CurveID"].ToString();
            entry.ModPhase = int.Parse(entryJson["ModPhase"].ToString());
            entry.Level = int.Parse(entryJson["Level"].ToString());
            entry.BaseATK = int.Parse(entryJson["BaseATK"].ToString());
            entry.ATKScale = float.Parse(entryJson["ATKScale"].ToString());
            entry.ATKPercent = float.Parse(entryJson["ATKPercent"].ToString());
            entry.CRITRate = float.Parse(entryJson["CRITRate"].ToString());
            entry.DEFPercent = float.Parse(entryJson["DEFPercent"].ToString());
            entry.MPRegen = float.Parse(entryJson["MPRegen"].ToString());
            entry.HPPercent = float.Parse(entryJson["HPPercent"].ToString());
            entry.MPPercent = float.Parse(entryJson["MPPercent"].ToString());

            if (!WeaponGrowthDic.TryGetValue(entry.CurveID, out var phaseDic))
            {
                phaseDic = new Dictionary<int, List<WeaponGrowthCurveEntry>>();
                WeaponGrowthDic[entry.CurveID] = phaseDic;
            }
            if (!phaseDic.TryGetValue(entry.ModPhase, out var list))
            {
                list = new List<WeaponGrowthCurveEntry>();
                phaseDic[entry.ModPhase] = list;
            }
            list.Add(entry);
        }
    }

    public void SetWeaponExpEntry(string json)
    {
        var entries = JsonConvert.DeserializeObject<List<WeaponExpEntry>>(json);
        WeaponExpDic.Clear();
        WeaponMaxLevelPerPhase.Clear();
        foreach (var entry in entries)
        {
            if (!WeaponExpDic.TryGetValue(entry.Rarity, out var list))
            {
                list = new List<WeaponExpEntry>();
                WeaponExpDic[entry.Rarity] = list;
            }
            list.Add(entry);

            if (!WeaponMaxLevelPerPhase.TryGetValue(entry.Rarity, out var phaseDic))
            {
                phaseDic = new Dictionary<int, int>();
                WeaponMaxLevelPerPhase[entry.Rarity] = phaseDic;
            }
            if (!phaseDic.TryGetValue(entry.ModPhase, out int cur) || entry.Level > cur)
                phaseDic[entry.ModPhase] = entry.Level;
        }

        //ExpTranslation이 레벨을 인덱스로 환산하므로 등급별 목록이 레벨 순이어야 한다.
        foreach (var list in WeaponExpDic.Values)
            list.Sort((a, b) => a.Level.CompareTo(b.Level));
    }

    public void SetWearableExpEntry(string json)
    {
        var entries = JsonConvert.DeserializeObject<List<WearableExpEntry>>(json);
        WearableExpDic.Clear();
        foreach (var entry in entries)
        {
            if (!WearableExpDic.TryGetValue(entry.Rarity, out var list))
            {
                list = new List<WearableExpEntry>();
                WearableExpDic[entry.Rarity] = list;
            }
            list.Add(entry);
        }

        //ExpTranslation이 레벨을 인덱스로 환산하므로 등급별 목록이 레벨 순이어야 한다.
        foreach (var list in WearableExpDic.Values)
            list.Sort((a, b) => a.Level.CompareTo(b.Level));
    }


    public void SetWearableSetsEffectEntry(string json)
    {
        var jsonData = JsonMapper.ToObject(json);
        for (int i = 0; i < jsonData.Count; i++)
        {
            var entry = new WearableSetsEffectEntry();
            var entryJson = jsonData[i];
            entry.SetsID = entryJson["SetsID"].ToString();
            entry.SetsName = entryJson["SetsName"].ToString();
            entry.Effects = entryJson["Effects"].ToString().Split(';');
            //Effects와 인덱스로 대응한다. 상시 효과도 None을 명시해 칸을 비우지 않는다.
            entry.TriggerTypes = entryJson["TriggerTypes"].ToString().Split(';')
                .Select(Enum.Parse<EffectTriggerType>).ToArray();
            WearableSetsEffectDic[entry.SetsID] = entry;
        }
    }

    public void SetWearableTypeMain(string json)
    {
        var jsonData = JsonMapper.ToObject(json);
        for (int i = 0; i < jsonData.Count; i++)
        {
            var entry = new WearableTypeMainEntry();
            var entryJson = jsonData[i];
            entry.ItemType = Enum.Parse<EItemType>(entryJson["Type"].ToString());
            entry.MainStat = Enum.Parse<EBonusStatType>(entryJson["MainStat"].ToString());
            entry.RarityStartValues = entryJson["RarityStartValues"].ToString().Split(';')
                .Select(float.Parse).ToArray();
            entry.RarityGrowthValues = entryJson["RarityGrowthValues"].ToString().Split(';')
                .Select(float.Parse).ToArray();
            if (!WearableTypeMainDic.ContainsKey(entry.ItemType))
                WearableTypeMainDic[entry.ItemType] = new List<WearableTypeMainEntry>();
            WearableTypeMainDic[entry.ItemType].Add(entry);
        }
    }

    public void SetWearableSubStat(string json)
    {
        var jsonData = JsonMapper.ToObject(json);
        for (int i = 0; i < jsonData.Count; i++)
        {
            var entry = new WearableSubStatEntry();
            var entryJson = jsonData[i];
            entry.Type = Enum.Parse<EBonusStatType>(entryJson["Type"].ToString());
            entry.RarityGrowthValues = entryJson["RarityGrowthValues"].ToString().Split(';')
                .Select(float.Parse).ToArray();
            WearableSubStatDic[entry.Type] = entry;
        }
    }

    public void Build(Dictionary<string, EffectEntry> effectDic)
    {
        foreach (var baseEntry in m_ItemBaseList)
        {
            ItemData itemData;

            if ((baseEntry.Type & EItemType.Weapon) != 0)
            {
                WeaponItemEntry weaponEntry = WeaponItemDic[baseEntry.ItemID];
                var effects = new EffectEntry[weaponEntry.Effects.Length];
                for (int i = 0; i < weaponEntry.Effects.Length; i++)
                {
                    if (effectDic.TryGetValue(weaponEntry.Effects[i], out var effect))
                        effects[i] = effect;
                }

                itemData = new WeaponItemData(baseEntry, weaponEntry, effects);
            }
            else if ((baseEntry.Type & EItemType.Wearable) != 0)
            {
                WearableSetsEffectEntry setsEffect = null;
                EffectEntry[] effects = null;
                if (!string.IsNullOrEmpty(baseEntry.Param)
                    && WearableSetsEffectDic.TryGetValue(baseEntry.Param, out setsEffect))
                {
                    effects = new EffectEntry[setsEffect.Effects.Length];
                    for (int i = 0; i < setsEffect.Effects.Length; i++)
                    {
                        if (effectDic.TryGetValue(setsEffect.Effects[i], out var effect))
                            effects[i] = effect;
                    }

                    setsEffect.TotalCount++;
                }
                itemData = new WearableItemData(baseEntry, setsEffect, effects);
            }
            else if ((baseEntry.Type & EItemType.Consumable) != 0)
            {
                effectDic.TryGetValue(baseEntry.Param, out var effectEntry);
                itemData = new ConsumableItemData(baseEntry, effectEntry);
            }
            else
            {
                itemData = new ItemData(baseEntry);
            }

            ItemDataDic[baseEntry.ItemID] = itemData;
        }

        m_ItemBaseList.Clear();
        m_ItemBaseList = null;

        //ExpAmount는 세 재료 타입 모두 값을 가지므로 타입으로 갈라야 목록이 섞이지 않는다.
        foreach (var itemData in ItemDataDic.Values)
        {
            if (itemData.ExpAmount <= 0)
                continue;

            if ((itemData.Base.Type & EItemType.CharacterExpMaterial) != 0)
                CharacterExpItems.Add(itemData);
            else if ((itemData.Base.Type & EItemType.WeaponExpMaterial) != 0)
                WeaponExpItems.Add(itemData);
            else if ((itemData.Base.Type & EItemType.WearableExpMaterial) != 0)
                WearableExpItems.Add(itemData);
        }

        CharacterExpItems.Sort(CompareByRarity);
        WeaponExpItems.Sort(CompareByRarity);
        WearableExpItems.Sort(CompareByRarity);
    }

    private static int CompareByRarity(ItemData x, ItemData y)
    {
        return x.Base.Rarity.CompareTo(y.Base.Rarity);
    }

    /// <summary>
    /// wearable은 동일 장비가 여러 등급으로 드랍되어 인스턴스 ID에 등급이 실려 있고,
    /// ItemBaseTable에는 등급 0인 원본 한 행만 존재하므로 등급 자릿수를 죽여 조회한다.
    /// 그 외 아이템은 등급별로 별개 행이므로 ID를 그대로 쓴다.
    /// </summary>
    public ItemData GetItemData(int itemID)
    {
        int key = ItemID.IsWearable(itemID) ? ItemID.GetBaseID(itemID) : itemID;
        return ItemDataDic[key];
    }

    public (int baseATK, float subStatValue) GetWeaponStat(string curveID, EBonusStatType subStatType, int level, int modPhase)
    {
        var curve = GetWeaponCurve(curveID, level, modPhase);
        if (curve == null)
            return (0, 0);

        int baseATK = Mathf.RoundToInt(curve.BaseATK * curve.ATKScale);

        float subStatValue = 0f;
        switch (subStatType)
        {
            case EBonusStatType.ATKPercent:
                subStatValue = curve.ATKPercent;
                break;
            case EBonusStatType.DEFPercent:
                subStatValue = curve.DEFPercent;
                break;
            case EBonusStatType.HPPercent:
                subStatValue = curve.HPPercent;
                break;
            case EBonusStatType.MPPercent:
                subStatValue = curve.MPPercent;
                break;
            case EBonusStatType.CRITRate:
                subStatValue = curve.CRITRate;
                break;
            case EBonusStatType.MPRegen:
                subStatValue = curve.MPRegen;
                break;
        }

        return (baseATK, subStatValue);
    }

    public float GetWearableMainStat(EItemType itemType, EBonusStatType mainStatType, ERarityType rarity, int level)
    {
        if (!WearableTypeMainDic.TryGetValue(itemType, out var mainTypes))
        {
            HDebug.LogError($"Failed to find wearable main stat type. itemType={itemType}");
            return 0f;
        }

        var entry = mainTypes.Find(e => e.MainStat == mainStatType);
        if (entry == null)
        {
            HDebug.LogError($"Failed to find wearable main stat. itemType={itemType} mainStat={mainStatType}");
            return 0f;
        }

        int index = (int)rarity;
        return entry.RarityStartValues[index] + entry.RarityGrowthValues[index] * level;
    }

    public float GetWearableSubStat(EBonusStatType subStatType, ERarityType rarity, int upgradeCount)
    {
        if (!WearableSubStatDic.TryGetValue(subStatType, out var entry))
        {
            HDebug.LogError($"Failed to find wearable sub stat. subStat={subStatType}");
            return 0f;
        }

        return (upgradeCount + 1) * entry.RarityGrowthValues[(int)rarity];
    }

    private WeaponGrowthCurveEntry GetWeaponCurve(string curveID, int level, int modPhase)
    {
        if (!WeaponGrowthDic.TryGetValue(curveID, out var phaseDic))
        {
            HDebug.LogError($"Failed to find weapon growth curve. curveID={curveID}");
            return null;
        }

        if (!phaseDic.TryGetValue(modPhase, out var list))
        {
            HDebug.LogError($"Failed to find weapon growth modPhase. curveID={curveID} modPhase={modPhase}");
            return null;
        }

        var entry = list.Find(e => e.Level == level);
        if (entry == null)
        {
            HDebug.LogError($"Out of range weapon growth. curveID={curveID} level={level} modPhase={modPhase}");
            return list[^1];
        }

        return entry;
    }

    public void Clear()
    {
        ItemDataDic.Clear();
        CharacterExpItems.Clear();
        WeaponExpItems.Clear();
        WearableExpItems.Clear();
        WeaponItemDic.Clear();
        WeaponGrowthDic.Clear();
        WeaponMaxLevelPerPhase.Clear();
        WeaponExpDic.Clear();
        WearableExpDic.Clear();
        WearableSetsEffectDic.Clear();
        WearableTypeMainDic.Clear();
    }

}
