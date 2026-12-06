using Cysharp.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

public static class SODatabase
{
    public static Dictionary<ECharacterType, CharacterBaseInfoSO> CharacterBaseInfoDic;
    public static Dictionary<EEnemyType, EnemyBaseInfoSO> EnemyBaseInfoDic;
    public static List<QuestSO> QuestList;
    public static List<DungeonSO> DungeonList;
    public static Dictionary<ETutorialID, TutorialSO> TutorialDic;
    public static Dictionary<(EGameEventType, string), TutorialSO> TutorialTriggerDic;
    public static Dictionary<string, ActorSO> ActorDic;
    public static Dictionary<EContentsType, UnlockContentData> UnlockContentDic;
    public static List<EndContentSO> EndContentList;
    public static List<TownSceneData> TownSceneList;
    private static bool m_IsInit;

    public static async UniTask InitAsync()
    {
        if (m_IsInit)
            return;

        var characterHandle = Addressables.LoadAssetAsync<CharacterBaseInfoParentSO>("CharacterBaseInfo");
        var questHandle = Addressables.LoadAssetAsync<QuestParentSO>("Quest");
        var dungeonHandle = Addressables.LoadAssetAsync<DungeonParentSO>("Dungeon");
        var cardHandle = Addressables.LoadAssetAsync<CardParentSO>("Card");
        var tutorialHandle = Addressables.LoadAssetAsync<TutorialParentSO>("Tutorial");
        var actorHandle = Addressables.LoadAssetAsync<ActorParentSO>("Actor");
        var unlockHandle = Addressables.LoadAssetAsync<UnlockParentSO>("Unlock");
        var endContentHandle = Addressables.LoadAssetAsync<EndContentParentSO>("EndContent");
        var townSceneHandle = Addressables.LoadAssetAsync<TownSceneTableSO>("TownScene");

        try
        {
            await UniTask.WhenAll(
                characterHandle.ToUniTask(),
                questHandle.ToUniTask(),
                dungeonHandle.ToUniTask(),
                cardHandle.ToUniTask(),
                tutorialHandle.ToUniTask(),
                actorHandle.ToUniTask(),
                unlockHandle.ToUniTask(),
                endContentHandle.ToUniTask(),
                townSceneHandle.ToUniTask());

            SetCharacterBaseInfo(characterHandle.Result);
            QuestList = questHandle.Result.QuestList;
            DungeonList = dungeonHandle.Result.List;
            CardManager.Init(cardHandle.Result.CardList);
            SetTutorial(tutorialHandle.Result);
            SetActor(actorHandle.Result);
            SetUnlock(unlockHandle.Result);
            EndContentList = endContentHandle.Result.List;
            TownSceneList = townSceneHandle.Result.List;
        }
        catch
        {
            // 성공 시에는 핸들을 유지한다. 해제하면 번들이 언로드되어 Dic/List에 담긴 SO가 파괴된다.
            Addressables.Release(characterHandle);
            Addressables.Release(questHandle);
            Addressables.Release(dungeonHandle);
            Addressables.Release(cardHandle);
            Addressables.Release(tutorialHandle);
            Addressables.Release(actorHandle);
            Addressables.Release(unlockHandle);
            Addressables.Release(endContentHandle);
            Addressables.Release(townSceneHandle);
            throw;
        }

        m_IsInit = true;
    }

    private static void SetCharacterBaseInfo(CharacterBaseInfoParentSO asset)
    {
        CharacterBaseInfoDic = new();
        foreach (var c in asset.CharacterList)
        {
            CharacterBaseInfoDic[c.Type] = c;
        }

        EnemyBaseInfoDic = new();
        foreach (var e in asset.EnemyList)
        {
            EnemyBaseInfoDic[e.Type] = e;
        }
    }

    private static void SetTutorial(TutorialParentSO asset)
    {
        TutorialDic = new();
        TutorialTriggerDic = new();
        foreach (var t in asset.TutorialList)
        {
            TutorialDic[t.ID] = t;

            var key = (t.Trigger, t.TriggerParamter);
            if (TutorialTriggerDic.ContainsKey(key))
                HDebug.LogError($"Duplicate tutorial trigger key. {t.Trigger}, {t.TriggerParamter}");
            TutorialTriggerDic[key] = t;
        }
    }

    private static void SetActor(ActorParentSO asset)
    {
        ActorDic = new();
        foreach (var a in asset.ActorList)
        {
            ActorDic[a.ID] = a;
        }
    }

    private static void SetUnlock(UnlockParentSO asset)
    {
        UnlockContentDic = new();
        foreach (var c in asset.Contents)
        {
            UnlockContentDic[c.Type] = c;
        }
    }

    public static CharacterBaseInfoSO GetCharacterBaseInfo(ECharacterType type)
    {
        if (CharacterBaseInfoDic.TryGetValue(type, out var info))
            return info;

        HDebug.LogError($"Failed to find characterBase info. {type}");
        return null;
    }

    public static EnemyBaseInfoSO GetEnemyBaseInfo(EEnemyType type)
    {
        if (EnemyBaseInfoDic.TryGetValue(type, out var info))
            return info;

        HDebug.LogError($"Failed to find enemyBase info. {type}");
        return null;
    }

    public static TutorialSO GetTutorial(ETutorialID id)
    {
        if (TutorialDic.TryGetValue(id, out var so))
            return so;

        HDebug.LogError($"Failed to find tutorial SO. {id}");
        return null;
    }

    public static TutorialSO FindTutorialByTrigger(EGameEventType type, string param)
    {
        TutorialTriggerDic.TryGetValue((type, param), out var so);
        return so;
    }

    public static ActorSO GetActor(string id)
    {
        if (ActorDic.TryGetValue(id, out var so))
            return so;

        HDebug.LogError($"Failed to find actor SO. {id}");
        return null;
    }

    public static EndContentSO FindEndContent(string contentID)
    {
        foreach (var content in EndContentList)
        {
            if (content.ContentID == contentID)
                return content;
        }
        return null;
    }

    /// <summary>등록되지 않은 콘텐츠는 해금 대상이 아니므로 null이 정상이다.</summary>
    public static UnlockContentData FindUnlockContent(EContentsType type)
    {
        UnlockContentDic.TryGetValue(type, out var data);
        return data;
    }
}
