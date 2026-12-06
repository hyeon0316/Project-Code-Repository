using Amazon.Lambda.Core;
using BackEnd;
using System;
using System.IO;
using BackendSharedLib;

[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace BackendFunction
{
    public class BFunc
    {
        public Stream Function(Stream stream, ILambdaContext context)
        {
            try
            {
                Backend.Initialize(ref stream);
                ReadBatcher.Clear();
                WriteBatcher.Clear();

                var rewardID = Backend.Content["rewardID"].ToString();
                var rewardTableID = Backend.Content["RewardTableID"].ToString();
                var gameConfigTableID = Backend.Content["gameConfigTableID"].ToString();
                var expTableID = Backend.Content["expTableID"].ToString();

                return Backend.HasKey("isWearable")
                    ? WearableGiver.Give(rewardID, rewardTableID, gameConfigTableID, expTableID)
                    : StackableGiver.Give(rewardID, rewardTableID, gameConfigTableID, expTableID);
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
