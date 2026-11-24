using System;
using System.Collections.Generic;
using System.Linq;

namespace Tstd.Systems;

/// <summary>
/// 遭遇战区编辑器域逻辑（G4·EncounterDef 按瓦片字符触发·无坐标）：
/// 一个 EncounterDef = 一组触发字符 + 敌组 + 概率/经验/赏金；字符必须可走（踩得上才遇敌）。
/// 域逻辑与 UI 分离可 selftest；UI=Ui/MapEditorUi 遭遇模式 + Ui/EncounterEditUi。
/// </summary>
public static class MapEncounterOps
{
    /// 光标格字符所属的遭遇（无返回 null）。
    public static Tstd.Core.EncounterDef? Of(Tstd.Core.MapDef m, char c)
        => m.Encounters.FirstOrDefault(e => e.Chars.Contains(c.ToString()));

    public static int Count(Tstd.Core.MapDef m) => m.Encounters.Count;

    /// 图上出现过的可走字符集（遭遇模式调色板用·按字符序）。
    public static List<char> WalkableChars(Tstd.Core.MapDef m)
    {
        var set = new SortedSet<char>();
        foreach (var row in m.Tiles)
            foreach (var ch in row)
                if (Tstd.Core.Data.Walkable(m, ch)) set.Add(ch);
        return set.ToList();
    }

    /// 新建/更新某字符的遭遇（同字符已存在则改配置·不重复条目）。
    public static Tstd.Core.EncounterDef Upsert(Tstd.Core.MapDef m, char c, string name, List<string> enemies, int rate, int exp, int gold)
    {
        var e = Of(m, c);
        if (e == null)
        {
            e = new Tstd.Core.EncounterDef { Chars = new List<string> { c.ToString() } };
            m.Encounters.Add(e);
        }
        e.Name = name;
        e.Enemies = enemies;
        e.Rate = Math.Clamp(rate, 1, 100);
        e.Exp = Math.Max(0, exp);
        e.Gold = Math.Max(0, gold);
        return e;
    }

    /// 把更多字符并入同一遭遇（批量同遇·如整片草地 '.'）。
    public static bool AddChar(Tstd.Core.MapDef m, Tstd.Core.EncounterDef e, char c)
    {
        if (!Tstd.Core.Data.Walkable(m, c)) return false;                       // 不可走字符入不了遭遇（踩不上）
        if (Of(m, c) != null && !ReferenceEquals(Of(m, c), e)) return false;   // 该字符已属别的遭遇
        if (!e.Chars.Contains(c.ToString())) e.Chars.Add(c.ToString());
        return true;
    }

    /// 从遭遇中摘掉一个字符（只剩 0 字符则删除该遭遇）。
    public static bool RemoveChar(Tstd.Core.MapDef m, char c)
    {
        var e = Of(m, c);
        if (e == null) return false;
        e.Chars.Remove(c.ToString());
        if (e.Chars.Count == 0) m.Encounters.Remove(e);
        return true;
    }

    /// 校验：字符可走·敌组非空·概率 1..100·跨遭遇字符不重复。
    public static string Validate(Tstd.Core.MapDef m)
    {
        var seen = new HashSet<string>();
        foreach (var e in m.Encounters)
        {
            if (e.Chars.Count == 0) return "遭遇「" + e.Name + "」字符集为空";
            if (e.Name.Length == 0) return "遭遇名为空（字符集 " + string.Join("/", e.Chars) + "）";
            if (e.Enemies == null || e.Enemies.Count == 0) return "遭遇「" + e.Name + "」敌组为空";
            if (e.Rate is < 1 or > 100) return "遭遇「" + e.Name + "」概率越界 " + e.Rate;
            foreach (var cs in e.Chars)
            {
                if (!seen.Add(cs)) return "字符 '" + cs + "' 被多个遭遇占用";
                if (cs.Length != 1) return "字符集条目非法：" + cs;
                if (!Tstd.Core.Data.Walkable(m, cs[0])) return "遭遇字符不可走：'" + cs + "'";
            }
        }
        return "";
    }
}
