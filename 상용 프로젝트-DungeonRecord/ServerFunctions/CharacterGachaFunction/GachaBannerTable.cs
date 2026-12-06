using BackEnd;
using BackendSharedLib;
using LitJson;
using System;
using System.Collections.Generic;
using System.Globalization;
namespace BackendFunction
{
    public class GachaBanner
    {
        public const string GROUP_NORMAL = "Normal";
        public const string GROUP_LIMITED = "Limited";

        public string BannerID;
        public string Group;
        public DateTime StartDate;
        public DateTime EndDate;
        public string PickupCharacterID;

        public int PickupCharacterType
        {
            get { return (int)Enum.Parse<CharacterType>(PickupCharacterID); }
        }

        public bool IsOpen(DateTime now)
        {
            return now >= StartDate && now < EndDate;
        }
    }



    public static class GachaBannerTable
    {
        public static List<GachaBanner> Banners = new();
        private static string cachedTableID;

        public static string Set(string tableID)
        {
            if (cachedTableID == tableID)
                return "";

            var bro = Backend.Chart.GetChartContents(tableID);
            if (!bro.IsSuccess())
                return $"{bro.ErrorCode} : {bro.Message}";

            var jsonData = bro.FlattenRows();
            Banners.Clear();
            for (int i = 0; i < jsonData.Count; i++)
            {
                var d = jsonData[i];
                Banners.Add(new GachaBanner
                {
                    BannerID = d["BannerID"].ToString(),
                    Group = d["Group"].ToString(),
                    StartDate = ParseDate(d, "StartDate", DateTime.MinValue),
                    EndDate = ParseDate(d, "EndDate", DateTime.MaxValue),
                    PickupCharacterID = d["PickupCharacterID"].ToString()
                });
            }

            cachedTableID = tableID;
            return "";
        }

        public static GachaBanner FindLimited(string bannerID)
        {
            return Banners.Find(b => b.Group == GachaBanner.GROUP_LIMITED && b.BannerID == bannerID);
        }

        public static List<int> GetOpenNormalCharacters(DateTime now, int excludeType)
        {
            var result = new List<int>();
            foreach (var b in Banners)
            {
                if (b.Group != GachaBanner.GROUP_NORMAL || !b.IsOpen(now))
                    continue;

                int type = b.PickupCharacterType;
                if (type != excludeType)
                    result.Add(type);
            }
            return result;
        }

        private static DateTime ParseDate(JsonData d, string key, DateTime emptyValue)
        {
            string value = d[key].ToString();
            if (string.IsNullOrEmpty(value))
                return emptyValue;

            return DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        }
    }
}
