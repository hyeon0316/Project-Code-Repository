using Amazon.Lambda.Core;
using BackEnd;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using BackendSharedLib;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace BackendFunction
{
    /// <summary>
    /// 스태미나 충전. type=item이면 회복 아이템 1개, 그 외는 젬으로 충전한다.
    /// </summary>
    public class BFunc
    {
        public Stream Function(Stream stream, ILambdaContext context)
        {
            try
            {
                Backend.Initialize(ref stream);
                ReadBatcher.Clear();
                WriteBatcher.Clear();

                string gameConfigTableID = Backend.Content["gameConfigTableID"].ToString();

                var tableResult = GameConfigTable.Set(gameConfigTableID);
                if (!string.IsNullOrEmpty(tableResult))
                    return ReturnObject.Error(8000, tableResult);

                var bro = Backend.GameData.GetMyData("UserData", new Where());
                if (!bro.IsSuccess())
                    return ReturnObject.Error($"{bro.ErrorCode} : {bro.Message}");

                var userJson = bro.FlattenRows()[0]["userData"];
                var userData = JsonConvert.DeserializeObject<UserData>(userJson.ToJson());
                if (RequestGuard.TryReplay(userData, out var replay))
                    return replay;

                var now = DateTime.UtcNow;
                var record = StaminaCalc.Commit(userData, now);

                if (Backend.HasKey("type") && Backend.Content["type"].ToString() == "item")
                {
                    var costs = new List<TransactionItemSpec>
                    {
                        new() { ID = GameConfigTable.GetValue("StaminaItemID"), Amount = 1 }
                    };
                    RewardService.GiveReward(new List<TransactionItemSpec>(), RewardFullPolicy.Overflow,
                        gameConfigTableID, userData, costs, flush: false);
                    record.CurStamina += GameConfigTable.GetValue("StaminaItemAmount");
                }
                else
                {
                    StaminaCalc.ResetDailyIfNeeded(record, now);
                    if (record.DailyGemRechargeCount >= GameConfigTable.GetValue("StaminaGemDailyMax"))
                        return ReturnObject.Error(6004, $"Daily gem recharge limit. count={record.DailyGemRechargeCount}");

                    int gemCost = GameConfigTable.GetValue("StaminaGemCost");
                    int gemID = (int)CurrencyKey.GEM;
                    if (!userData.Balances.TryGetValue(gemID, out int ownedGem) || ownedGem < gemCost)
                    {
                        var sParam = new Param();
                        sParam.Add("msg", $"Not enough gems. Owned: {ownedGem}, Required: {gemCost}");
                        return ReturnObject.Suspect(sParam);
                    }

                    userData.Balances[gemID] = ownedGem - gemCost;
                    record.DailyGemRechargeCount++;
                    record.CurStamina += GameConfigTable.GetValue("StaminaGemAmount");
                }

                var resultJson = JsonConvert.SerializeObject(record);
                var writeResult = RequestGuard.Commit(userData, resultJson);
                if (!string.IsNullOrEmpty(writeResult))
                    return ReturnObject.Error(writeResult);

                return ReturnObject.Success(resultJson);
            }
            catch (RewardException re)
            {
                return ReturnObject.Error(re.Code, re.Detail);
            }
            catch (Exception e)
            {
                return ReturnObject.Error(8001, e.Message);
            }
        }
    }
}
