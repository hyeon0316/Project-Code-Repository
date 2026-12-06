using System.Collections.Generic;

namespace BackendSharedLib
{
    public class UserData
    {
        public long TotalExp;
        public int WorldModPhase;
        public int LastReceivedRewardLevel;
        // 뒤끝 TransactionWriteV2는 Dictionary 키가 오름차순이 아니면 bad signature로 실패한다.
        public SortedDictionary<int, int> Balances = new();
        public int StartingCharacter;
        public HashSet<string> ClaimedDungeonRewardIDs = new();
        public int NormalPityCount;
        public int LimitedPityCount;
        public bool IsLimitedGuaranteed;
        public int NormalWeaponStack;
        public int LimitedWeaponStack;
        public List<RequestRecord> RequestLogs = new();
        public List<PendingGrant> PendingGrants = new();
        public StaminaRecord Stamina = new();
    }

    public class PendingGrant
    {
        public string ID;
        public List<TransactionItemSpec> Items = new();
    }

    public class RequestRecord
    {
        public string ID;
        public string Result;
    }
}
