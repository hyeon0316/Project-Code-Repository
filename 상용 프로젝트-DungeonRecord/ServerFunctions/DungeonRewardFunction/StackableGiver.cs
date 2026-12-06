using BackEnd;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using BackendSharedLib;

namespace BackendFunction
{
    public static class StackableGiver
    {
        public static Stream Give(string rewardID, string rewardTableID, string gameConfigTableID, string expTableID)
        {
            var rewardTableResult = DungeonRewardTable.Set(rewardTableID);
            if (!string.IsNullOrEmpty(rewardTableResult))
                return ReturnObject.Error(rewardTableResult);

            if (!DungeonRewardTable.Entries.TryGetValue(rewardID, out var candidates) || candidates.Count == 0)
                return ReturnObject.Error(5000, $"No reward candidates for rewardID {rewardID}");

            foreach (var c in candidates)
            {
                if (!ItemID.IsStackable(c.ItemID) && !ItemID.IsCurrency(c.ItemID) && !ItemID.IsExp(c.ItemID))
                    return ReturnObject.Error(5001, $"Non-stackable/exp item mixed in reward pool: {c.ItemID}");
            }

            bool isOneTime = !Backend.HasKey("stamina");

            var userBro = Backend.GameData.GetMyData("UserData", new Where());
            if (!userBro.IsSuccess())
                return ReturnObject.Error($"Get UserData failed: {userBro.ErrorCode}");

            var userData = JsonConvert.DeserializeObject<UserData>(userBro.FlattenRows()[0]["userData"].ToJson());
            if (RequestGuard.TryReplay(userData, out var replay))
                return replay;

            if (!isOneTime)
            {
                var staminaError = DungeonStamina.TryConsume(userData, rewardID, gameConfigTableID);
                if (staminaError != null)
                    return staminaError;
            }
            else
            {
                string claimKey = rewardID;
                if (Backend.HasKey("isTrial"))
                {
                    string prefix = TrialCycle.GetClaimKeyPrefix(DateTime.UtcNow);
                    claimKey = prefix + rewardID;
                    userData.ClaimedDungeonRewardIDs.RemoveWhere(k => k.StartsWith(TrialCycle.KEY_PREFIX) && !k.StartsWith(prefix));
                }

                if (userData.ClaimedDungeonRewardIDs.Contains(claimKey))
                {
                    var p = new Param();
                    p.Add("msg", "일회성 던전 보상 중복 수령 시도");
                    p.Add("rewardID", claimKey);
                    return ReturnObject.AlreadyClaimed(p);
                }

                userData.ClaimedDungeonRewardIDs.Add(claimKey);
            }

            var rand = new Random();
            var rewards = new List<TransactionItemSpec>(candidates.Count);
            foreach (var c in candidates)
            {
                int amt = rand.Next(c.Min, c.Max + 1);
                rewards.Add(new TransactionItemSpec { ID = c.ItemID, Amount = amt });
            }

            var result = RewardService.GiveReward(rewards, RewardFullPolicy.Overflow, gameConfigTableID, userData, null, expTableID, flush: false);
            if (!isOneTime)
                result.Stamina = userData.Stamina;

            var resultJson = JsonConvert.SerializeObject(result);
            var writeResult = RequestGuard.Commit(userData, resultJson);
            if (!string.IsNullOrEmpty(writeResult))
                return ReturnObject.Error(writeResult);
            return ReturnObject.Success(resultJson);
        }
    }
}
