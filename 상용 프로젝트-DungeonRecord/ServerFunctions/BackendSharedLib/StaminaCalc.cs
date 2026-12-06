using System;
using System.Globalization;

namespace BackendSharedLib
{
    public static class StaminaCalc
    {
        public static StaminaRecord Commit(UserData userData, DateTime nowUtc)
        {
            int max = GameConfigTable.GetValue("MaxStamina");
            int interval = GameConfigTable.GetValue("StaminaRecoverySec");

            var record = userData.Stamina;
            if (string.IsNullOrEmpty(record.LastRecoveryTimeUtc))
            {
                record.CurStamina = max;
                record.LastRecoveryTimeUtc = nowUtc.ToString("o");
                record.DailyResetDateUtc = nowUtc.Date.ToString("o");
            }

            if (record.CurStamina >= max)
                return record;

            DateTime lastRecovery = ParseUtc(record.LastRecoveryTimeUtc);
            double elapsedSeconds = Math.Max(0, (nowUtc - lastRecovery).TotalSeconds);
            int recovered = (int)(elapsedSeconds / interval);
            if (recovered > 0)
            {
                record.CurStamina = Math.Min(record.CurStamina + recovered, max);
                record.LastRecoveryTimeUtc = lastRecovery.AddSeconds((double)recovered * interval).ToString("o");
            }

            if (record.CurStamina >= max)
                record.LastRecoveryTimeUtc = nowUtc.ToString("o");

            return record;
        }

        public static bool TryConsume(StaminaRecord record, int cost, DateTime nowUtc)
        {
            if (record.CurStamina < cost)
                return false;

            int max = GameConfigTable.GetValue("MaxStamina");
            bool wasFull = record.CurStamina >= max;
            record.CurStamina -= cost;
            if (wasFull && record.CurStamina < max)
                record.LastRecoveryTimeUtc = nowUtc.ToString("o");
            return true;
        }

        public static void ResetDailyIfNeeded(StaminaRecord record, DateTime nowUtc)
        {
            if (nowUtc.Date <= ParseUtc(record.DailyResetDateUtc).Date)
                return;

            record.DailyResetDateUtc = nowUtc.Date.ToString("o");
            record.DailyGemRechargeCount = 0;
        }

        private static DateTime ParseUtc(string value)
        {
            return DateTime.Parse(value, null, DateTimeStyles.AdjustToUniversal);
        }
    }
}
