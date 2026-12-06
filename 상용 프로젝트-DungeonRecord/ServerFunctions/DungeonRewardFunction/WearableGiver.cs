using BackEnd;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BackendSharedLib;

namespace BackendFunction
{
    public static class WearableGiver
    {
        public static Stream Give(string rewardID, string rewardTableID, string gameConfigTableID, string expTableID)
        {
            int underscoreIdx = rewardID.IndexOf('_');
            if (underscoreIdx < 0 || !int.TryParse(rewardID.AsSpan(underscoreIdx + 1), out int worldModPhase))
                return ReturnObject.Error(5000, $"Invalid rewardID format (expected \"{{dungeonID}}_{{worldModPhase}}\"): {rewardID}");

            var wearableDropTableID = Backend.Content["wearableDropTableID"].ToString();
            var wearableTypeMainStatTableID = Backend.Content["wearableTypeMainStatTableID"].ToString();
            var wearableSubStatTableID = Backend.Content["wearableSubStatTableID"].ToString();

            var dropResult = DungeonWearableDropTable.Set(wearableDropTableID);
            if (!string.IsNullOrEmpty(dropResult))
                return ReturnObject.Error(dropResult);

            var rewardTableResult = DungeonRewardTable.Set(rewardTableID);
            if (!string.IsNullOrEmpty(rewardTableResult))
                return ReturnObject.Error(rewardTableResult);

            var mainStatResult = WearableTypeMainTable.Set(wearableTypeMainStatTableID);
            if (!string.IsNullOrEmpty(mainStatResult))
                return ReturnObject.Error(mainStatResult);

            if (!DungeonWearableDropTable.Entries.TryGetValue(worldModPhase, out var dropEntries) || dropEntries.Count == 0)
                return ReturnObject.Error($"No drop entries for worldModPhase {worldModPhase}");

            if (!DungeonRewardTable.Entries.TryGetValue(rewardID, out var candidates) || candidates.Count == 0)
                return ReturnObject.Error($"No reward candidates for rewardID {rewardID}");

            foreach (var c in candidates)
            {
                if (ItemID.IsWeapon(c.ItemID) || ItemID.IsCharacter(c.ItemID))
                    return ReturnObject.Error(5001, $"Weapon/character item mixed in reward pool: {c.ItemID}");
            }

            var wearableCands = candidates.Where(c => ItemID.IsWearable(c.ItemID)).ToList();
            var extraCands = candidates.Where(c => !ItemID.IsWearable(c.ItemID)).ToList();
            if (wearableCands.Count == 0)
                return ReturnObject.Error(5000, $"No wearable candidates for rewardID {rewardID}");

            var rand = new Random();
            var rarityCounts = new List<(int rarity, int count)>(dropEntries.Count);
            int totalCount = 0;
            int totalSubStatCount = 0;
            foreach (var drop in dropEntries)
            {
                int count = rand.Next(drop.Min, drop.Max + 1);
                rarityCounts.Add((drop.Rarity, count));
                totalCount += count;
                totalSubStatCount += GetSubStatCount(drop.Rarity) * count;
            }

            bool useStamina = Backend.HasKey("stamina");
            ReadBatcher.EnqueueRead("Inventory_Equip");
            if (useStamina)
                ReadBatcher.EnqueueRead("UserData");
            var readResult = ReadBatcher.Flush();
            if (readResult.ContainsKey("error"))
                return ReturnObject.Error($"Get inventory failed: {readResult["error"]}");

            UserData userData = null;
            if (useStamina)
            {
                userData = JsonConvert.DeserializeObject<UserData>(readResult["UserData"]["userData"].ToJson());
                if (RequestGuard.TryReplay(userData, out var replay))
                    return replay;

                var staminaError = DungeonStamina.TryConsume(userData, rewardID, gameConfigTableID);
                if (staminaError != null)
                    return staminaError;
            }

            var invenJsonData = readResult["Inventory_Equip"];
            var ownedItems = JsonConvert.DeserializeObject<Dictionary<long, string>>(invenJsonData["wearables"].ToJson());

            var rewardItemIDs = new List<int>(totalCount);
            var rewardRarities = new List<int>(totalCount);
            var mainStatCountDic = new Dictionary<string, int>();
            foreach (var (rarity, count) in rarityCounts)
            {
                for (int i = 0; i < count; i++)
                {
                    int baseID = wearableCands[rand.Next(wearableCands.Count)].ItemID;
                    int itemID = baseID + rarity * 1000;
                    string subTypeName = ItemID.GetEquipSubTypeName(itemID);
                    if (!mainStatCountDic.ContainsKey(subTypeName))
                        mainStatCountDic.Add(subTypeName, 0);
                    mainStatCountDic[subTypeName]++;
                    rewardItemIDs.Add(itemID);
                    rewardRarities.Add(rarity);
                }
            }

            var newItemMainStatDic = new Dictionary<string, List<string>>();
            foreach (var pair in mainStatCountDic)
            {
                for (int i = 0; i < pair.Value; i++)
                {
                    var mainStats = WearableTypeMainTable.Entries[pair.Key];
                    string targetMainStat = mainStats[rand.Next(0, mainStats.Count)];
                    if (!newItemMainStatDic.ContainsKey(pair.Key))
                        newItemMainStatDic.Add(pair.Key, new List<string>());
                    newItemMainStatDic[pair.Key].Add(targetMainStat);
                }
            }

            var subBro = Backend.Probability.GetProbabilitys(wearableSubStatTableID, totalSubStatCount);
            if (!subBro.IsSuccess())
                return ReturnObject.Error("Get subStat probabilitys failed" + subBro.ToString());

            var subJsonData = subBro.GetFlattenJSON()["elements"];
            var result = new TransactionResult();
            int subOffset = 0;
            for (int i = 0; i < totalCount; i++)
            {
                int itemID = rewardItemIDs[i];
                int rarity = rewardRarities[i];
                string subTypeName = ItemID.GetEquipSubTypeName(itemID);

                var subStats = new List<BonusStat>();
                int subCount = GetSubStatCount(rarity);
                for (int j = 0; j < subCount; j++)
                {
                    string statType = subJsonData[subOffset + j]["Type"].ToString();
                    subStats.Add(new BonusStat(statType));
                }
                subOffset += subCount;

                string mainStatType = newItemMainStatDic[subTypeName][0];
                newItemMainStatDic[subTypeName].RemoveAt(0);
                string subStatStr = JsonConvert.SerializeObject(subStats);
                string newItem = $"{itemID}|0|{mainStatType}|{subStatStr}";
                long newID = InstanceIdGen.Next();
                ownedItems.Add(newID, newItem);
                result.EquipItemDic.Add(newID, newItem);
            }

            var param = new Param();
            param.Add("wearables", ownedItems);
            WriteBatcher.EnqueueWrite("Inventory_Equip", param);

            if (extraCands.Count > 0)
            {
                var extraRewards = new List<TransactionItemSpec>(extraCands.Count);
                foreach (var c in extraCands)
                    extraRewards.Add(new TransactionItemSpec { ID = c.ItemID, Amount = rand.Next(c.Min, c.Max + 1) });

                var extraResult = RewardService.GiveReward(extraRewards, RewardFullPolicy.Overflow, gameConfigTableID, userData, null, expTableID, flush: !useStamina);
                result.StackableDic = extraResult.StackableDic;
                result.GainedExp = extraResult.GainedExp;
            }
            else if (!useStamina)
            {
                var writeResult = WriteBatcher.Flush();
                if (!string.IsNullOrEmpty(writeResult))
                    return ReturnObject.Error(writeResult);
            }

            if (!useStamina)
                return ReturnObject.Success(JsonConvert.SerializeObject(result));

            result.Stamina = userData.Stamina;
            var resultJson = JsonConvert.SerializeObject(result);
            var commitResult = RequestGuard.Commit(userData, resultJson);
            if (!string.IsNullOrEmpty(commitResult))
                return ReturnObject.Error(commitResult);
            return ReturnObject.Success(resultJson);
        }

        private static int GetSubStatCount(int rarity)
        {
            return rarity switch
            {
                2 => 4, // S
                1 => 3, // A
                0 => 2, // B
                _ => 0
            };
        }
    }
}
