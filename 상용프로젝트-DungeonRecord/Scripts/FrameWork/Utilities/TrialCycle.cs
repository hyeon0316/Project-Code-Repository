using System;

public static class TrialCycle
{
    public static int GetCurrentIndex()
    {
        DateTime gameDate = BServerTime.Get().AddHours(24 - GlobalVariable.DAILY_RESET_HOUR).Date;
        DateTime anchor = GlobalVariable.TRIAL_ANCHOR_MONTH;
        int index = (gameDate.Year - anchor.Year) * 12 + gameDate.Month - anchor.Month;
        if (gameDate.Day < GlobalVariable.TRIAL_RESET_DAY)
            index--;
        return index;
    }

    public static DateTime GetOpenAt(int index)
    {
        DateTime anchor = GlobalVariable.TRIAL_ANCHOR_MONTH;
        return new DateTime(anchor.Year, anchor.Month, GlobalVariable.TRIAL_RESET_DAY, 0, 0, 0, DateTimeKind.Utc)
            .AddMonths(index).AddHours(GlobalVariable.DAILY_RESET_HOUR - 24);
    }

    public static DateTime GetCloseAt(int index)
    {
        return GetOpenAt(index + 1);
    }

    public static string GetKey(int index)
    {
        return $"Trial#{index}";
    }
}
