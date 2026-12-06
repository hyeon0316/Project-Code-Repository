using System;
using System.Text.RegularExpressions;

public static class TextTokenResolver
{
    private static readonly Regex regexToken = new Regex(@"\{(char|dungeon|enemy|npc|item):([\w\-]+)\}");

    public static string Resolve(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return raw;

        return regexToken.Replace(raw, ResolveToken);
    }

    public static string Format(string key, params object[] args)
    {
        return string.Format(Resolve(Localize.Get(key)), args);
    }

    private static string ResolveToken(Match match)
    {
        string category = match.Groups[1].Value;
        string id = match.Groups[2].Value;

        switch (category)
        {
            case "char":
                return ResolveCharacter(id, match.Value);
            case "dungeon":
                return ResolveDungeon(id, match.Value);
            case "enemy":
                return ResolveEnemy(id, match.Value);
            case "npc":
                return ResolveNpc(id, match.Value);
            case "item":
                return ResolveItem(id, match.Value);
            default:
                return match.Value;
        }
    }

    private static string ResolveCharacter(string id, string original)
    {
        if (!Enum.TryParse<ECharacterType>(id, out var type))
        {
            HDebug.LogError($"[DialogueTokenResolver] Unknown char token: {id}");
            return original;
        }

        var baseInfo = SODatabase.GetCharacterBaseInfo(type);
        if (baseInfo == null)
        {
            HDebug.LogError($"[DialogueTokenResolver] CharacterBaseInfo not found: {id}");
            return original;
        }

        return baseInfo.Name;
    }

    private static string ResolveDungeon(string id, string original)
    {
        var dungeon = SODatabase.DungeonList?.Find(d => d.ID == id);
        if (dungeon == null)
        {
            HDebug.LogError($"[DialogueTokenResolver] DungeonSO not found: {id}");
            return original;
        }

        return dungeon.DungeonName;
    }

    private static string ResolveEnemy(string id, string original)
    {
        if (!Enum.TryParse<EEnemyType>(id, out var type))
        {
            HDebug.LogError($"[DialogueTokenResolver] Unknown enemy token: {id}");
            return original;
        }

        var baseInfo = SODatabase.GetEnemyBaseInfo(type);
        if (baseInfo == null)
        {
            HDebug.LogError($"[DialogueTokenResolver] EnemyBaseInfo not found: {id}");
            return original;
        }

        return baseInfo.Name;
    }

    private static string ResolveItem(string id, string original)
    {
        if (!int.TryParse(id, out int itemID))
        {
            HDebug.LogError($"[DialogueTokenResolver] Unknown item token: {id}");
            return original;
        }

        if (!BDatabase.ItemTable.ItemDataDic.TryGetValue(itemID, out var itemData))
        {
            HDebug.LogError($"[DialogueTokenResolver] ItemData not found: {id}");
            return original;
        }

        return itemData.GetName();
    }

    private static string ResolveNpc(string id, string original)
    {
        var actor = SODatabase.GetActor(id);
        if (actor == null)
        {
            HDebug.LogError($"[DialogueTokenResolver] ActorSO not found: {id}");
            return original;
        }

        return actor.Name;
    }
}
