using System.Collections.Generic;
using System.Linq;

namespace Tstd.Core;

/// 外观奖励（纯装饰，零战斗力加成）。
public class CosmeticDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Slot { get; set; } = "aura";   // title / frame / aura
    public string ColorHex { get; set; } = "#ffffff";
}

/// 成就定义（含奇人任务台词）。
public class AchievementDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Desc { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public int Value { get; set; } = 1;
    public string RewardId { get; set; } = "";
    public string QuestIntro { get; set; } = "";
    public string QuestHint { get; set; } = "";
}

/// 成就运行时状态（三态：达成 Unlocked → 领取 Claimed；Accepted 为可选接取标记）。
public class AchieveState
{
    public List<string> Unlocked { get; } = new();
    public List<string> Claimed { get; } = new();
    public List<string> Accepted { get; } = new();
    public List<string> Cosmetics { get; } = new();
    public Dictionary<string, string> Equipped { get; } = new();
    public Dictionary<string, int> Stats { get; } = new();

    public void Bump(string stat, int by = 1)
    {
        Stats.TryGetValue(stat, out int v);
        Stats[stat] = v + by;
    }

    public bool HasClaimable => Unlocked.Exists(u => !Claimed.Contains(u));
}

/// 成就服务：判定达成（后台自动）与奇人领取（外观发放）。外观零战斗力加成。
public static class AchievementService
{
    public static List<string> Check(GameState st, Data db)
    {
        var msgs = new List<string>();
        foreach (var a in db.Achievements.Values)
        {
            if (st.Ach.Unlocked.Contains(a.Id)) continue;
            bool met = a.Kind switch
            {
                "flag" => st.Flags.Contains(a.Key),
                "battlesWon" => Stat(st, "battlesWon") >= a.Value,
                "generalsJoined" => st.Party.Count + st.Reserve.Count >= a.Value,
                "tacticsLearned" => st.LearnedTactics.Count >= a.Value,
                "gold" => st.Gold >= a.Value,
                "level" => st.Party.Concat(st.Reserve).Any(g => g.Level >= a.Value),
                "item" => st.CountItem(a.Key) >= a.Value,
                _ => false
            };
            if (met)
            {
                st.Ach.Unlocked.Add(a.Id);
                msgs.Add(L.T("ach.unlockedPlain", a.Name));
            }
        }
        return msgs;
    }

    /// 奇人处领取全部已达成未领取的成就奖励。
    public static List<string> ClaimAll(GameState st, Data db)
    {
        var msgs = new List<string>();
        foreach (var a in db.Achievements.Values)
        {
            if (!st.Ach.Unlocked.Contains(a.Id) || st.Ach.Claimed.Contains(a.Id)) continue;
            st.Ach.Claimed.Add(a.Id);
            var reward = db.GetCosmetic(a.RewardId);
            if (reward != null && !st.Ach.Cosmetics.Contains(reward.Id))
            {
                st.Ach.Cosmetics.Add(reward.Id);
                msgs.Add(L.T("ach.unlocked", a.Name, reward.Name));
            }
            else msgs.Add(L.T("ach.unlockedPlain", a.Name));
        }
        return msgs;
    }

    public static bool HasWork(GameState st, Data db)
    {
        if (st.Ach.HasClaimable) return true;
        foreach (var a in db.Achievements.Values)
            if (!st.Ach.Unlocked.Contains(a.Id)) return true;
        return false;
    }

    public static AchievementDef? Suggest(GameState st, Data db)
    {
        foreach (var a in db.Achievements.Values)
            if (!st.Ach.Unlocked.Contains(a.Id)) return a;
        return null;
    }

    private static int Stat(GameState st, string key) => st.Ach.Stats.TryGetValue(key, out int v) ? v : 0;
}
