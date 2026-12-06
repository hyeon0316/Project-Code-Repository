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

                var shopTableID = Backend.Content["shopTableID"].ToString();
                var gameConfigTableID = Backend.Content["gameConfigTableID"].ToString();

                var tableResult = ShopTable.Set(shopTableID);
                if (!string.IsNullOrEmpty(tableResult))
                    return ReturnObject.Error(tableResult);

                if (Backend.HasKey("token"))
                    return RealPurchase.Run(gameConfigTableID);

                return VirtualPurchase.Run(gameConfigTableID);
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
