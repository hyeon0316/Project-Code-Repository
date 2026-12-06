using Cysharp.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using BackEnd;
using LitJson;
using Newtonsoft.Json;

public struct InventoryContentsParam
{
    public enum EType
    {
        Refresh,
    }

    public EType Type;

    public InventoryContentsParam(EType type)
    {
        Type = type;
    }
}

public class InventoryContents : IManagableContents, GlobalEvent<InventoryContentsParam>.IManagableHandler
{
    private GlobalEvent<InventoryContentsParam> m_GlobalEvent = new();
    //key는 개별 EItemType이 아닌 카테고리(ItemCategories.ALL)다.
    private Dictionary<EItemType, List<Item>> m_OwnedItemsDic = new();
    private HashSet<long> m_LockedItemIDs = new();
    private bool m_IsLockChanged;


    public void Initialize()
    {
        InitInventory();
        LoadLock();
        LoadEquip();
        LoadStackable();

        SaveManager.Instance.OnSaveTime += SaveLock;
        ApplicationEventsManager.Instance.OnExit += SaveLock;
        ApplicationEventsManager.Instance.OnPause += SaveLock;
    }

    public void UnInitialize()
    {
        m_OwnedItemsDic.Clear();
        m_LockedItemIDs.Clear();

        SaveManager.Instance.OnSaveTime -= SaveLock;
        ApplicationEventsManager.Instance.OnExit -= SaveLock;
        ApplicationEventsManager.Instance.OnPause -= SaveLock;
    }

    public void OnUpdate(float deltaTime)
    {
        m_GlobalEvent.OnUpdate();
    }

    public void RegisterHandler(GlobalEvent<InventoryContentsParam>.IEventHandler handler)
    {
        m_GlobalEvent.RegisterHandler(handler);
    }

    public void UnRegisterHandler(GlobalEvent<InventoryContentsParam>.IEventHandler handler)
    {
        m_GlobalEvent.UnRegisterHandler(handler);
    }

    public void Send(InventoryContentsParam parameter)
    {
        m_GlobalEvent.Send(parameter);
    }

    private void InitInventory()
    {
        foreach (var category in ItemCategories.ALL)
        {
            m_OwnedItemsDic[category] = new List<Item>();
        }
    }

    private List<Item> GetBucket(EItemType type)
    {
        var category = ItemCategories.GetCategory(type);
        if (category == EItemType.None)
        {
            HDebug.LogError($"[Inventory] No bucket for item type: {type}");
            return null;
        }

        return m_OwnedItemsDic[category];
    }

    private void LoadEquip()
    {
        var jsonData = DataManager.Instance.GetJsonData(GlobalVariable.CONTENTS_INVENTORY_EQUIP_KEY);
        if (jsonData == null)
            return;

        var weaponDic = JsonConvert.DeserializeObject<Dictionary<long, string>>(jsonData["weapons"].ToJson());
        AddEquipItem(weaponDic, false);
        var wearableDic = JsonConvert.DeserializeObject<Dictionary<long, string>>(jsonData["wearables"].ToJson());
        AddEquipItem(wearableDic, false);

        if (m_LockedItemIDs.RemoveWhere(id => FindEquippableItem(id) == null) > 0)
            m_IsLockChanged = true;
    }

    private void LoadLock()
    {
        var jsonData = DataManager.Instance.GetJsonData(GlobalVariable.CONTENTS_INVENTORY_LOCK_KEY);
        if (jsonData == null)
            return;

        var ids = JsonConvert.DeserializeObject<Dictionary<string, List<long>>>(jsonData.ToString())["items"];
        m_LockedItemIDs = new HashSet<long>(ids);
    }

    private void SaveLock()
    {
        if (!m_IsLockChanged)
            return;

        SaveManager.Instance.SaveCloudData(GlobalVariable.CONTENTS_INVENTORY_LOCK_KEY,
            new { items = m_LockedItemIDs }).ContinueWith(success =>
            {
                if (!success)
                {
                    HDebug.LogError("[Inventory] SaveLock failed");
                    return;
                }
                m_IsLockChanged = false;
            }).Forget();
    }

    public void ToggleLock(EquippableItem item)
    {
        SetLock(item, !item.IsLocked);
    }

    private void SetLock(EquippableItem item, bool isLocked)
    {
        item.IsLocked = isLocked;
        if (isLocked)
            m_LockedItemIDs.Add(item.InstanceID);
        else
            m_LockedItemIDs.Remove(item.InstanceID);
        m_IsLockChanged = true;
    }

    private void InitLock(EquippableItem item, int itemID, bool isNewItem)
    {
        if (isNewItem && ItemID.IsRarityLocked(itemID))
            SetLock(item, true);
        else
            item.IsLocked = m_LockedItemIDs.Contains(item.InstanceID);
    }

    private void LoadStackable()
    {
        var jsonData = DataManager.Instance.GetJsonData(GlobalVariable.CONTENTS_INVENTORY_STACK_KEY);
        if (jsonData == null)
            return;

        var dic = JsonConvert.DeserializeObject<Dictionary<int, int>>(jsonData["items"].ToJson());
        AddStackableItem(dic);
    }

    public Dictionary<int, int> AddStackableItem(Dictionary<int, int> items)
    {
        var appliedDic = new Dictionary<int, int>();
        foreach (var p in items)
        {
            if (ItemID.IsCurrency(p.Key))
            {
                UserManager.Instance.AddBalance(p.Key, p.Value);
                appliedDic[p.Key] = appliedDic.GetValueOrDefault(p.Key) + p.Value;
            }
            else //stackable
            {
                var itemData = BDatabase.ItemTable.ItemDataDic[p.Key];
                var list = GetBucket(itemData.Base.Type);
                if (list == null)
                    continue;

                int maxStack = BDatabase.GetGameConfig("MaxStack").Value;
                int applied;
                var ownedItem = list.Find(i => i.Info.Base.ItemID == p.Key);
                if (ownedItem != null)
                {
                    int before = ownedItem.CurCount;
                    ownedItem.CurCount = System.Math.Max(before, System.Math.Min(before + p.Value, maxStack));
                    applied = ownedItem.CurCount - before;
                }
                else
                {
                    applied = System.Math.Min(p.Value, maxStack);
                    Item newItem = itemData is ConsumableItemData consumableData
                        ? new ConsumableItem(consumableData, applied)
                        : new Item(itemData, applied);
                    list.Add(newItem);
                }

                if (applied > 0)
                    appliedDic[p.Key] = appliedDic.GetValueOrDefault(p.Key) + applied;
            }
        }
        return appliedDic;
    }

    public int GetRemainSlotCount(EItemType category)
    {
        return BDatabase.GetGameConfig(category.ToString()).Value - m_OwnedItemsDic[category].Count;
    }

    public bool IsStackOverflow(Dictionary<int, int> items)
    {
        int maxStack = BDatabase.GetGameConfig("MaxStack").Value;
        foreach (var p in items)
        {
            if (!ItemID.IsStackable(p.Key))
                continue;

            var ownedItem = FindItem(p.Key);
            int owned = ownedItem != null ? ownedItem.CurCount : 0;
            if (owned + p.Value > maxStack)
                return true;
        }
        return false;
    }

    public void AddEquipItem(Dictionary<long, string> items, bool isNewItem = true)
    {
        foreach (var p in items)
        {
            var parts = p.Value.Split('|');
            int itemID = int.Parse(parts[0]);
            var itemData = BDatabase.ItemTable.GetItemData(itemID);
            var list = GetBucket(itemData.Base.Type);
            if (list == null)
                continue;

            EquippableItem newItem;
            if (ItemID.IsWearable(itemID))
                newItem = new WearableItem(p.Key, parts, itemData as WearableItemData);
            else // weapon
                newItem = new WeaponItem(p.Key, parts, itemData as WeaponItemData);

            InitLock(newItem, itemID, isNewItem);
            list.Add(newItem);
        }
    }

    public void AddWeaponItem(long instanceID, int itemID)
    {
        var itemData = BDatabase.ItemTable.GetItemData(itemID);
        var list = GetBucket(itemData.Base.Type);
        if (list == null)
            return;

        string[] parts = { itemID.ToString(), "0", "0", "0" };
        var newItem = new WeaponItem(instanceID, parts, itemData as WeaponItemData);
        InitLock(newItem, itemID, true);
        list.Add(newItem);
    }

    public void RemoveItem(Item item, int count = 1)
    {
        var items = GetBucket(item.Info.Base.Type);
        if (items == null)
            return;

        if (item is EquippableItem equipItem)
        {
            items.Remove(item);
            if (m_LockedItemIDs.Remove(equipItem.InstanceID))
                m_IsLockChanged = true;
        }
        else
        {
            var targetItem = items.Find(i => i.Info.Base.ItemID == item.Info.Base.ItemID);
            if (targetItem == null)
            {
                HDebug.LogError($"[Inventory] RemoveItem failed. ItemID not found: {item.Info.Base.ItemID}");
                return;
            }
            if (targetItem.CurCount >= count)
            {
                targetItem.CurCount -= count;
                if (targetItem.CurCount == 0)
                    items.Remove(targetItem);
            }
        }
    }

    public void RemoveStackableItem(Dictionary<int, int> items)
    {
        foreach (var p in items)
        {
            if (ItemID.IsCurrency(p.Key))
            {
                UserManager.Instance.SpendBalance(p.Key, p.Value);
            }
            else
            {
                var itemData = BDatabase.ItemTable.ItemDataDic[p.Key];
                var list = GetBucket(itemData.Base.Type);
                if (list == null)
                    continue;

                var ownedItem = list.Find(i => i.Info.Base.ItemID == p.Key);
                if (ownedItem == null)
                    continue;
                ownedItem.CurCount -= p.Value;
                if (ownedItem.CurCount <= 0)
                    list.Remove(ownedItem);
            }
        }
    }

    public void ConsumeItem(List<TransactionItemSpec> items)
    {
        if (items == null || items.Count == 0)
            return;

        var consumeDic = items.BuildStackableDic();
        RemoveStackableItem(consumeDic);
        Send(new InventoryContentsParam(InventoryContentsParam.EType.Refresh));

        SendConsumeStackableRequest(items, consumeDic).Forget();
    }

    public void ConsumeItem(List<long> equipInstanceIDs)
    {
        if (equipInstanceIDs == null || equipInstanceIDs.Count == 0)
            return;

        var removedItems = new List<EquippableItem>();
        foreach (var instanceID in equipInstanceIDs)
        {
            var item = FindEquippableItem(instanceID);
            if (item == null)
            {
                HDebug.LogError($"[Inventory] ConsumeItem failed. InstanceID not found: {instanceID}");
                continue;
            }
            RemoveItem(item);
            removedItems.Add(item);
        }
        if (removedItems.Count == 0)
            return;

        Send(new InventoryContentsParam(InventoryContentsParam.EType.Refresh));

        SendConsumeEquipRequest(equipInstanceIDs, removedItems).Forget();
    }

    private async UniTask SendConsumeStackableRequest(List<TransactionItemSpec> items, Dictionary<int, int> consumeDic)
    {
        BackendReturnObject bro = null;
        var param = new Param();
        param.Add("items", JsonConvert.SerializeObject(items));

        SendQueue.Enqueue(Backend.BFunc.InvokeFunction, "ConsumeItem", param, callback =>
        {
            bro = callback;
        });
        await UniTask.WaitUntil(() => bro != null);

        bool isRetryable = BFuncResponseHandler.IsRetryable(bro);
        var result = BFuncResponseHandler.Parse(bro, "ConsumeItem/Stackable");
        if (result == null && !isRetryable)
        {
            AddStackableItem(consumeDic);
            Send(new InventoryContentsParam(InventoryContentsParam.EType.Refresh));
        }
    }

    private async UniTask SendConsumeEquipRequest(List<long> equipInstanceIDs, List<EquippableItem> removedItems)
    {
        BackendReturnObject bro = null;
        var param = new Param();
        param.Add("equipInstanceIDs", JsonConvert.SerializeObject(equipInstanceIDs));

        SendQueue.Enqueue(Backend.BFunc.InvokeFunction, "ConsumeItem", param, callback =>
        {
            bro = callback;
        });
        await UniTask.WaitUntil(() => bro != null);

        bool isRetryable = BFuncResponseHandler.IsRetryable(bro);
        var result = BFuncResponseHandler.Parse(bro, "ConsumeItem/Equip");
        if (result == null && !isRetryable)
        {
            RestoreEquipItems(removedItems);
            Send(new InventoryContentsParam(InventoryContentsParam.EType.Refresh));
        }
    }

    public async UniTask<bool> LevelUpWeapon(WeaponItem weapon, List<TransactionItemSpec> consumeExpItems,
        int consumeGold, long totalExp)
    {
        var param = new Param();
        param.Add("type", "weaponLevel");
        param.Add("tableID", BDatabase.TableIDDic["WeaponExpTable"]);
        param.Add("instanceID", weapon.InstanceID);
        param.Add("consumeGold", consumeGold);
        param.Add("totalExp", totalExp);
        param.Add("consumeExpItems", consumeExpItems);

        var result = await InvokeEquipGrowth(param, "EquipGrowth/WeaponLevelUp");
        if (result == null)
            return false;

        var costDic = BuildLevelUpCostDic(consumeExpItems, consumeGold);
        RemoveStackableItem(costDic);
        GameEventReporter.ReportSpend(costDic);
        long newTotalExp = long.Parse(result["NewTotalExp"].ToString());
        weapon.ApplyGrowth(weapon.ModPhase, newTotalExp);
        GameEventReporter.Report(EGameEventType.LevelUpWeapon, weapon.Info.Base.ItemID.ToString());
        return true;
    }

    public async UniTask<bool> AscendWeapon(WeaponItem weapon, string ascensionID)
    {
        var param = new Param();
        param.Add("type", "weaponAscension");
        param.Add("tableID", BDatabase.TableIDDic["AscensionCostTable"]);
        //tableID가 비용 테이블이라, 단계 상한 도달 검사용 경험치 테이블을 따로 보낸다.
        param.Add("expTableID", BDatabase.TableIDDic["WeaponExpTable"]);
        param.Add("targetRowID", ascensionID);
        param.Add("instanceID", weapon.InstanceID);

        var result = await InvokeEquipGrowth(param, "EquipGrowth/WeaponAscend");
        if (result == null)
            return false;

        //응답에 비용이 없어 요청 시점 단계의 비용 테이블로 차감한다.
        var costs = BDatabase.GetAscensionCost(EAscensionType.Weapon, ascensionID,weapon.ModPhase + 1);
        if (costs != null)
        {
            var costDic = new Dictionary<int, int>();
            foreach (var c in costs)
            {
                costDic.TryGetValue(c.ItemID, out int amount);
                costDic[c.ItemID] = amount + c.Amount;
            }
            RemoveStackableItem(costDic);
            GameEventReporter.ReportSpend(costDic);
        }

        int newModPhase = int.Parse(result["NewModPhase"].ToString());
        long newTotalExp = long.Parse(result["NewTotalExp"].ToString());
        weapon.ApplyGrowth(newModPhase, newTotalExp);
        GameEventReporter.Report(EGameEventType.AscendWeapon, weapon.Info.Base.ItemID.ToString());
        return true;
    }

    public async UniTask<bool> LevelUpWearable(WearableItem wearable, List<TransactionItemSpec> consumeExpItems,
        int consumeGold, long totalExp)
    {
        var param = new Param();
        param.Add("type", "wearableLevel");
        param.Add("tableID", BDatabase.TableIDDic["WearableExpTable"]);
        param.Add("instanceID", wearable.InstanceID);
        param.Add("consumeGold", consumeGold);
        param.Add("totalExp", totalExp);
        param.Add("consumeExpItems", consumeExpItems);

        var result = await InvokeEquipGrowth(param, "EquipGrowth/WearableLevelUp");
        if (result == null)
            return false;

        var costDic = BuildLevelUpCostDic(consumeExpItems, consumeGold);
        RemoveStackableItem(costDic);
        GameEventReporter.ReportSpend(costDic);
        long newTotalExp = long.Parse(result["NewTotalExp"].ToString());
        //UpdatedSubStats는 문자열로 직렬화된 강화 후 전체 부옵 목록이다.
        string subStatsJson = result["UpdatedSubStats"].ToString();
        wearable.ApplyGrowth(newTotalExp, subStatsJson);
        GameEventReporter.Report(EGameEventType.LevelUpWearable, wearable.Info.Base.ItemID.ToString());
        return true;
    }

    public async UniTask<TransactionResult> DiscardEquipItems(List<EquippableItem> items)
    {
        var instanceIDs = new List<long>();
        foreach (var item in items)
        {
            instanceIDs.Add(item.InstanceID);
        }

        var param = new Param();
        param.Add("instanceIDs", JsonConvert.SerializeObject(instanceIDs));
        param.Add("itemBaseTableID", BDatabase.TableIDDic["ItemBaseTable"]);
        param.Add("weaponExpTableID", BDatabase.TableIDDic["WeaponExpTable"]);
        param.Add("wearableExpTableID", BDatabase.TableIDDic["WearableExpTable"]);
        param.Add("gameConfigTableID", BDatabase.TableIDDic["GameConfigTable"]);

        using (new LoadingScope(ELoadingType.Center))
        {
            var bro = await BFuncInvoker.InvokeAsync("DiscardEquip", param, BFuncInvoker.RETRY_MAX);
            var result = BFuncResponseHandler.Parse(bro, "DiscardEquip/Execute");
            if (result == null)
                return null;

            string json = result.IsString ? result.ToString() : result.ToJson();
            var changeResult = JsonConvert.DeserializeObject<TransactionResult>(json);
            foreach (var item in items)
            {
                RemoveItem(item);
            }
            AddStackableItem(changeResult.StackableDic);
            Send(new InventoryContentsParam(InventoryContentsParam.EType.Refresh));
            return changeResult;
        }
    }

    private async UniTask<JsonData> InvokeEquipGrowth(Param param, string logTag)
    {
        using (new LoadingScope(ELoadingType.Center))
        {
            var bro = await BFuncInvoker.InvokeAsync("Growth", param, BFuncInvoker.RETRY_MAX);
            var result = BFuncResponseHandler.Parse(bro, logTag);
            if (result == null)
                return null;

            //서버가 payload를 한 번 직렬화해서 보내므로 success는 JSON 문자열이다. 필드 접근 전에 다시 파싱한다.
            return result.IsString ? JsonMapper.ToObject(result.ToString()) : result;
        }
    }

    private Dictionary<int, int> BuildLevelUpCostDic(List<TransactionItemSpec> consumeExpItems, int consumeGold)
    {
        var costDic = consumeExpItems.BuildStackableDic();
        if (consumeGold > 0)
        {
            costDic.TryGetValue((int)ECostType.GOLD, out int gold);
            costDic[(int)ECostType.GOLD] = gold + consumeGold;
        }

        return costDic;
    }

    private void RestoreEquipItems(List<EquippableItem> items)
    {
        foreach (var item in items)
        {
            var list = GetBucket(item.Info.Base.Type);
            if (list == null)
                continue;

            list.Add(item);
            if (item.IsLocked && m_LockedItemIDs.Add(item.InstanceID))
                m_IsLockChanged = true;
        }
    }

    /// <summary>
    /// 카테고리든 세부 타입이든 해당 플래그에 걸리는 아이템을 모은다.
    /// </summary>
    private void CollectItems(EItemType type, List<Item> results)
    {
        foreach (var pair in m_OwnedItemsDic)
        {
            if ((pair.Key & type) == 0)
                continue;

            foreach (var item in pair.Value)
            {
                if ((item.Info.Base.Type & type) != 0)
                    results.Add(item);
            }
        }
    }

    public PooledList<Item> GetCategoryItems(EItemType category)
    {
        var pooledList = new PooledList<Item>();
        CollectItems(category, pooledList.List);
        return pooledList;
    }

    public PooledList<Item> GetTypeItems(EItemType type)
    {
        var pooledList = new PooledList<Item>();
        CollectItems(type, pooledList.List);
        return pooledList;
    }

    public int GetMaxCategorySlotCount()
    {
        int maxCount = 0;
        foreach (var category in ItemCategories.ALL)
        {
            int count = m_OwnedItemsDic[category].Count;
            if (count > maxCount)
                maxCount = count;
        }

        return maxCount;
    }

    /// <summary>
    /// 카테고리 안에서 개별 EItemType 하나가 가질 수 있는 최대 개수.
    /// 인벤토리 슬롯 풀은 단일 타입만 표시하므로 합계가 아닌 최대치가 필요하다.
    /// </summary>
    public int GetMaxTypeItemCount(EItemType category)
    {
        var bucket = GetBucket(category);
        if (bucket == null)
            return 0;

        var countDic = new Dictionary<EItemType, int>();
        foreach (var item in bucket)
        {
            var type = item.Info.Base.Type;
            countDic.TryGetValue(type, out int count);
            countDic[type] = count + 1;
        }

        int maxCount = 0;
        foreach (var pair in countDic)
        {
            if (pair.Value > maxCount)
                maxCount = pair.Value;
        }

        return maxCount;
    }

    public Dictionary<int, int> GetStackableItemDic()
    {
        var result = new Dictionary<int, int>();
        foreach (var pair in m_OwnedItemsDic)
        {
            if ((pair.Key & EItemType.Equip) != 0)
                continue;
            foreach (var item in pair.Value)
                result[item.Info.Base.ItemID] = item.CurCount;
        }
        return result;
    }

    public Item FindItem(int itemID)
    {
        var itemData = BDatabase.ItemTable.GetItemData(itemID);
        if (itemData == null)
            return null;

        var category = ItemCategories.GetCategory(itemData.Base.Type);
        if (category == EItemType.None)
            return null;

        foreach (var item in m_OwnedItemsDic[category])
        {
            if (item.Info.Base.ItemID == itemID)
                return item;
        }

        return null;
    }

    public EquippableItem FindEquippableItem(long instanceID)
    {
        foreach (var pair in m_OwnedItemsDic)
        {
            if ((pair.Key & EItemType.Equip) == 0)
                continue;

            foreach (var item in pair.Value)
            {
                if (item is EquippableItem eItem && eItem.InstanceID == instanceID)
                    return eItem;
            }
        }

        return null;
    }

}
