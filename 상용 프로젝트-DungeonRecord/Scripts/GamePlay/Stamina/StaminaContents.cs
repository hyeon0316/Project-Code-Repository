using System;
using System.Collections.Generic;
using System.Globalization;
using BackEnd;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

public struct StaminaContentsParam
{
    public enum EType
    {
        Updated,
    }

    public EType Type;
    public int CurStamina;
    public int MaxStamina;
    public TimeSpan TimeToNextRecovery;
    public TimeSpan TimeToFullRecovery;

    public StaminaContentsParam(EType type, int cur, int max, TimeSpan timeToNext, TimeSpan timeToFull)
    {
        Type = type;
        CurStamina = cur;
        MaxStamina = max;
        TimeToNextRecovery = timeToNext;
        TimeToFullRecovery = timeToFull;
    }
}

public class StaminaContents : IManagableContents, GlobalEvent<StaminaContentsParam>.IManagableHandler
{
    private const float UI_UPDATE_INTERVAL = 1.0f;

    private GlobalEvent<StaminaContentsParam> m_GlobalEvent = new();
    private StaminaData m_Data;
    private int m_CachedStamina;
    private float m_UIUpdateTimer;

    public void Initialize()
    {
        m_CachedStamina = 0;
        LoadData();
        RecalculateStamina();
    }

    public void UnInitialize()
    {
    }

    public void OnUpdate(float deltaTime)
    {
        m_GlobalEvent.OnUpdate();

        if (m_CachedStamina >= BDatabase.StaminaConfig.MaxStamina)
            return;

        m_UIUpdateTimer += deltaTime;
        if (m_UIUpdateTimer >= UI_UPDATE_INTERVAL)
        {
            m_UIUpdateTimer = 0f;
            RecalculateStamina();

            Send(new StaminaContentsParam(
                StaminaContentsParam.EType.Updated,
                m_CachedStamina,
                BDatabase.StaminaConfig.MaxStamina,
                GetTimeToNextRecovery(),
                GetTimeToFullRecovery()
            ));
        }
    }

    public void RegisterHandler(GlobalEvent<StaminaContentsParam>.IEventHandler handler)
    {
        m_GlobalEvent.RegisterHandler(handler);
    }

    public void UnRegisterHandler(GlobalEvent<StaminaContentsParam>.IEventHandler handler)
    {
        m_GlobalEvent.UnRegisterHandler(handler);
    }

    public void Send(StaminaContentsParam parameter)
    {
        m_GlobalEvent.Send(parameter);
    }

    private void LoadData()
    {
        m_Data = UserManager.Instance.UserData.Stamina;
        if (!string.IsNullOrEmpty(m_Data.LastRecoveryTimeUtc))
            return;

        var now = BServerTime.Get();
        m_Data.CurStamina = BDatabase.StaminaConfig.MaxStamina;
        m_Data.LastRecoveryTimeUtc = now.ToString("o");
        m_Data.DailyResetDateUtc = now.Date.ToString("o");
    }

    public void ApplyServerData(StaminaData data)
    {
        m_Data.CurStamina = data.CurStamina;
        m_Data.LastRecoveryTimeUtc = data.LastRecoveryTimeUtc;
        m_Data.DailyGemRechargeCount = data.DailyGemRechargeCount;
        m_Data.DailyResetDateUtc = data.DailyResetDateUtc;
        RecalculateStamina();
        SendUpdated();
    }

    public int GetDailyGemRechargeCount()
    {
        CheckDailyReset();
        return m_Data.DailyGemRechargeCount;
    }

    public bool HasEnoughStamina(int cost)
    {
        RecalculateStamina();
        return m_CachedStamina >= cost;
    }

    public bool TryConsumeStamina(int cost)
    {
        RecalculateStamina();

        if (m_CachedStamina < cost)
        {
            HDebug.LogError($"[Stamina] Not enough stamina. cost:{cost}, curStamina:{m_CachedStamina}");
            return false;
        }

        // 소비 전 회복분을 확정
        CommitRecovery();

        bool wasFull = m_Data.CurStamina >= BDatabase.StaminaConfig.MaxStamina;
        m_Data.CurStamina -= cost;
        if (wasFull && m_Data.CurStamina < BDatabase.StaminaConfig.MaxStamina)
            m_Data.LastRecoveryTimeUtc = BServerTime.Get().ToString("o");
        m_CachedStamina = m_Data.CurStamina;

        Send(new StaminaContentsParam(
            StaminaContentsParam.EType.Updated,
            m_CachedStamina,
            BDatabase.StaminaConfig.MaxStamina,
            GetTimeToNextRecovery(),
            GetTimeToFullRecovery()
        ));

        return true;
    }

    /// <summary>
    /// 서버에서 처리
    /// </summary>
    public void TryRechargeWithGems()
    {
        CheckDailyReset();

        if (m_Data.DailyGemRechargeCount >= BDatabase.StaminaConfig.MaxDailyGemRechargeCount)
        {
            UIManager.Instance.PopupSystem.PushMessage<OKPopupParam>(SystemPopup.AssetID, Localize.Get("STAMINA_GEM_RECHARGE_LIMIT"));
            return;
        }

        int gemBalance = UserManager.Instance.UserData.Balances[(int)ECostType.GEM];
        if (gemBalance < BDatabase.StaminaConfig.GemRechargeCost)
        {
            UIManager.Instance.PopupSystem.PushMessage<OKPopupParam>(SystemPopup.AssetID, Localize.Get("COMMON_CURRENCY_SHORTAGE"));
            return;
        }

        int gemCost = BDatabase.StaminaConfig.GemRechargeCost;
        int amount = BDatabase.StaminaConfig.GemRechargeAmount;
        UserManager.Instance.SpendBalance((int)ECostType.GEM, gemCost);
        AddStamina(amount);
        m_Data.DailyGemRechargeCount++;

        SendRecharge("gem", amount,
            () =>
            {
                UserManager.Instance.AddBalance((int)ECostType.GEM, gemCost);
                m_Data.DailyGemRechargeCount--;
            },
            () => GameEventReporter.Report(EGameEventType.SpendGem, "", gemCost)).Forget();
    }

    public void TryRechargeWithItem(int itemID)
    {
        var inventory = ContentsManager.Instance.Get<InventoryContents>();
        var costDic = new Dictionary<int, int> { { itemID, 1 } };
        int amount = BDatabase.StaminaConfig.ItemRechargeAmount;
        inventory.RemoveStackableItem(costDic);
        AddStamina(amount);

        SendRecharge("item", amount, () => inventory.AddStackableItem(costDic), null).Forget();
    }

    private async UniTask SendRecharge(string type, int amount, Action rollbackCost, Action onSuccess)
    {
        var param = new Param();
        param.Add("gameConfigTableID", BDatabase.TableIDDic["GameConfigTable"]);
        param.Add("type", type);

        var bro = await BFuncInvoker.InvokeAsync("Stamina", param, BFuncInvoker.RETRY_MAX);
        bool isRetryable = BFuncResponseHandler.IsRetryable(bro);
        var result = BFuncResponseHandler.Parse(bro, "Stamina/Recharge");
        if (result == null)
        {
            m_Data.CurStamina -= amount;
            m_CachedStamina = m_Data.CurStamina;
            if (!isRetryable)
                rollbackCost();
            SendUpdated();
            return;
        }

        ApplyServerData(JsonConvert.DeserializeObject<StaminaData>(result.ToString()));
        onSuccess?.Invoke();
    }

    private void CheckDailyReset()
    {
        DateTime now = BServerTime.Get();
        DateTime today = now.Date;

        DateTime lastResetDate = DateTime.Parse(m_Data.DailyResetDateUtc, null, DateTimeStyles.AdjustToUniversal).Date;
        if (today > lastResetDate)
        {
            m_Data.DailyResetDateUtc = today.ToString("o");
            m_Data.DailyGemRechargeCount = 0;
        }
    }

    private void RecalculateStamina()
    {
        if (m_Data.CurStamina >= BDatabase.StaminaConfig.MaxStamina)
        {
            m_CachedStamina = m_Data.CurStamina;
            return;
        }

        DateTime lastRecovery = DateTime.Parse(m_Data.LastRecoveryTimeUtc, null, DateTimeStyles.AdjustToUniversal);
        DateTime now = BServerTime.Get();
        double elapsedSeconds = (now - lastRecovery).TotalSeconds;

        if (elapsedSeconds < 0)
            elapsedSeconds = 0;

        int recovered = (int)(elapsedSeconds / BDatabase.StaminaConfig.RecoveryIntervalSeconds);
        m_CachedStamina = Mathf.Min(m_Data.CurStamina + recovered, BDatabase.StaminaConfig.MaxStamina);
    }

    /// <summary>
    /// 회복된 스태미나를 Data에 확정하고 LastRecoveryTimeUtc를 갱신
    /// </summary>
    private void CommitRecovery()
    {
        if (m_Data.CurStamina >= BDatabase.StaminaConfig.MaxStamina)
            return;

        DateTime lastRecovery = DateTime.Parse(m_Data.LastRecoveryTimeUtc, null, DateTimeStyles.AdjustToUniversal);
        DateTime now = BServerTime.Get();
        double elapsedSeconds = (now - lastRecovery).TotalSeconds;

        if (elapsedSeconds < 0)
            elapsedSeconds = 0;

        int recovered = (int)(elapsedSeconds / BDatabase.StaminaConfig.RecoveryIntervalSeconds);
        if (recovered > 0)
        {
            m_Data.CurStamina = Mathf.Min(m_Data.CurStamina + recovered, BDatabase.StaminaConfig.MaxStamina);
            // 소비된 시간만큼만 전진 (나머지 시간은 보존)
            double consumedSeconds = recovered * BDatabase.StaminaConfig.RecoveryIntervalSeconds;
            m_Data.LastRecoveryTimeUtc = lastRecovery.AddSeconds(consumedSeconds).ToString("o");
        }

        if (m_Data.CurStamina >= BDatabase.StaminaConfig.MaxStamina)
        {
            m_Data.LastRecoveryTimeUtc = now.ToString("o");
        }
    }

    public TimeSpan GetTimeToNextRecovery()
    {
        RecalculateStamina();
        if (m_CachedStamina >= BDatabase.StaminaConfig.MaxStamina)
            return TimeSpan.Zero;

        DateTime lastRecovery = DateTime.Parse(m_Data.LastRecoveryTimeUtc, null, DateTimeStyles.AdjustToUniversal);
        DateTime now = BServerTime.Get();
        double elapsedSeconds = (now - lastRecovery).TotalSeconds;
        int recovered = (int)(elapsedSeconds / BDatabase.StaminaConfig.RecoveryIntervalSeconds);
        double remainingInCycle = elapsedSeconds - (recovered * BDatabase.StaminaConfig.RecoveryIntervalSeconds);
        double secondsToNext = BDatabase.StaminaConfig.RecoveryIntervalSeconds - remainingInCycle;

        return TimeSpan.FromSeconds(Math.Max(0, secondsToNext));
    }

    public TimeSpan GetTimeToFullRecovery()
    {
        RecalculateStamina();
        if (m_CachedStamina >= BDatabase.StaminaConfig.MaxStamina)
            return TimeSpan.Zero;

        int remaining = BDatabase.StaminaConfig.MaxStamina - m_CachedStamina;
        TimeSpan timeToNext = GetTimeToNextRecovery();
        double totalSeconds = timeToNext.TotalSeconds + (remaining - 1) * BDatabase.StaminaConfig.RecoveryIntervalSeconds;

        return TimeSpan.FromSeconds(totalSeconds);
    }

    public void AddStamina(int amount)
    {
        RecalculateStamina();
        CommitRecovery();

        m_Data.CurStamina += amount;
        m_CachedStamina = m_Data.CurStamina;

        Send(new StaminaContentsParam(
            StaminaContentsParam.EType.Updated,
            m_CachedStamina,
            BDatabase.StaminaConfig.MaxStamina,
            GetTimeToNextRecovery(),
            GetTimeToFullRecovery()
        ));
    }

    public int GetCurStamina()
    {
        RecalculateStamina();
        return m_CachedStamina;
    }

    private void SendUpdated()
    {
        Send(new StaminaContentsParam(
            StaminaContentsParam.EType.Updated,
            m_CachedStamina,
            BDatabase.StaminaConfig.MaxStamina,
            GetTimeToNextRecovery(),
            GetTimeToFullRecovery()
        ));
    }

}
