using System;
using Field = Tstd.Core.FaceParamOps.Field;   // 字段类型统一走 Core（角色工坊合并·2026-11-23）
using FKind = Tstd.Core.FaceParamOps.Kind;

namespace Tstd.Systems;

/// <summary>
/// 素材编辑台域逻辑（用户 2026-11-23 定调：要的是「能编辑游戏素材数据」的工具，不是玩法）：
/// 四类素材字段表（角色/装备坐骑/建筑/陈设）+ 逐字段调整（Int 钳制/Enum 循环/Bool 翻转/Text 直改）+ 落盘前校验。
/// 与 UI 分离可 selftest；保存动作由调用方（UI/工具）执行 GenManager.SaveAll(user://gen)。
/// 地图网格级编辑（Tiles 逐格）另立节点（本版仅元字段），防与生成器回流冲突。
/// </summary>
public static class AssetEditOps
{
    // ===== 字段表（显式列出防漂移；Min/Max=Int/Enum 值域，Step=Int 步长）=====
    public static readonly Field[] CharFields =
    {
        new("Name",  "姓名",   FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("Str",   "武力",   FKind.Int, 0, 255, 5, Array.Empty<string>()),
        new("Int",   "智力",   FKind.Int, 0, 255, 5, Array.Empty<string>()),
        new("Speed", "速度",   FKind.Int, 1, 180, 5, Array.Empty<string>()),
        new("Hp",    "兵力",   FKind.Int, 1, 99999, 50, Array.Empty<string>()),
        new("GrowHp",  "成长·兵", FKind.Int, 0, 99, 1, Array.Empty<string>()),
        new("GrowStr", "成长·武", FKind.Int, 0, 9, 1, Array.Empty<string>()),
        new("GrowInt", "成长·智", FKind.Int, 0, 9, 1, Array.Empty<string>()),
        new("Leader", "主将",   FKind.Bool, 0, 1, 1, Array.Empty<string>()),
        new("Enemy",  "敌将",   FKind.Bool, 0, 1, 1, Array.Empty<string>()),
        new("Weapon", "手持兵器(Id)", FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("Armor",  "身着铠甲(Id)", FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("Bio",    "生平",   FKind.Text, 0, 0, 0, Array.Empty<string>()),
    };

    public static readonly Field[] ItemFields =
    {
        new("Name",  "名称",   FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("Type",  "类别",   FKind.Enum, 0, 4, 1, new[]{ "weapon", "armor", "accessory", "consume", "mount" }),
        new("Atk",   "攻击",   FKind.Int, 0, 999, 5, Array.Empty<string>()),
        new("Def",   "防御",   FKind.Int, 0, 999, 5, Array.Empty<string>()),
        new("Value", "特效值", FKind.Int, 0, 999, 5, Array.Empty<string>()),
        new("Effect","特效",   FKind.Enum, 0, 6, 1, new[]{ "", "heal", "revive", "crit", "teleport", "provision", "speed" }),
        new("Price", "售价",   FKind.Int, 0, 99999, 100, Array.Empty<string>()),
        new("Tier",  "品级",   FKind.Enum, 0, 4, 1, new[]{ "1 凡", "2 良", "3 精", "4 绝", "5 神" }),
        new("ExclusiveFor", "专武绑定(角色Id)", FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("Desc",  "描述",   FKind.Text, 0, 0, 0, Array.Empty<string>()),
    };

    public static readonly Field[] BuildFields =
    {
        new("Name",    "名称",   FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("KindName","形制",   FKind.Enum, 0, 7, 1, new[]{ "palace", "shop", "inn", "blacksmith", "depot", "office", "house", "watchtower" }),
        new("W",       "占地宽", FKind.Int, 1, 9, 1, Array.Empty<string>()),
        new("H",       "占地方", FKind.Int, 1, 9, 1, Array.Empty<string>()),
    };

    public static readonly Field[] PropFields =
    {
        new("Name",    "名称",   FKind.Text, 0, 0, 0, Array.Empty<string>()),
        new("KindName","种类",   FKind.Enum, 0, 6, 1, new[]{ "well", "sign", "lamp", "tree", "rock", "statue", "barrel" }),
        new("Tile",    "瓦面字符", FKind.Enum, 0, 5, 1, new[]{ "r", "W", "h", "R", "G" }),
        new("Blocked", "阻挡",   FKind.Bool, 0, 1, 1, Array.Empty<string>()),
    };

    // ===== 读（显示值）=====
    public static string Show(Field f, Tstd.Core.GeneralDef c) => f.Name switch
    {
        "Name" => c.Name, "Str" => c.Str.ToString(), "Int" => c.Int.ToString(), "Speed" => c.Speed.ToString(),
        "Hp" => c.Hp.ToString(), "GrowHp" => c.GrowHp.ToString(), "GrowStr" => c.GrowStr.ToString(), "GrowInt" => c.GrowInt.ToString(),
        "Leader" => c.Leader ? "是" : "否", "Enemy" => c.Enemy ? "是" : "否",
        "Weapon" => c.Weapon, "Armor" => c.Armor, "Bio" => c.Bio, _ => "",
    };
    public static string Show(Field f, Tstd.Core.ItemDef it) => f.Name switch
    {
        "Name" => it.Name, "Type" => it.Type, "Atk" => it.Atk.ToString(), "Def" => it.Def.ToString(),
        "Value" => it.Value.ToString(), "Effect" => it.Effect, "Price" => it.Price.ToString(),
        "Tier" => it.Tier.ToString(), "ExclusiveFor" => it.ExclusiveFor, "Desc" => it.Desc, _ => "",
    };
    public static string Show(Field f, BuildingGen.BuildingDef b) => f.Name switch
    {
        "Name" => b.Name, "KindName" => b.KindName, "W" => b.W.ToString(), "H" => b.H.ToString(), _ => "",
    };
    public static string Show(Field f, BuildingGen.PropDef p) => f.Name switch
    {
        "Name" => p.Name, "KindName" => p.KindName, "Tile" => p.Tile.ToString(), "Blocked" => p.Blocked ? "是" : "否", _ => "",
    };

    // ===== 读（原值：Int 数值/Bool/Enum 索引；Text 恒 0）=====
    public static int Raw(Field f, Tstd.Core.GeneralDef c) => f.Name switch
    {
        "Str" => c.Str, "Int" => c.Int, "Speed" => c.Speed, "Hp" => c.Hp,
        "GrowHp" => c.GrowHp, "GrowStr" => c.GrowStr, "GrowInt" => c.GrowInt,
        "Leader" => c.Leader ? 1 : 0, "Enemy" => c.Enemy ? 1 : 0, _ => 0,
    };
    public static int Raw(Field f, Tstd.Core.ItemDef it) => f.Name switch
    {
        "Atk" => it.Atk, "Def" => it.Def, "Value" => it.Value, "Price" => it.Price, "Tier" => it.Tier - 1,
        "Type" => Array.IndexOf(f.Options, it.Type), "Effect" => Array.IndexOf(f.Options, it.Effect), _ => 0,
    };
    public static int Raw(Field f, BuildingGen.BuildingDef b) => f.Name switch
    {
        "W" => b.W, "H" => b.H, "KindName" => Array.IndexOf(f.Options, b.KindName), _ => 0,
    };
    public static int Raw(Field f, BuildingGen.PropDef p) => f.Name switch
    {
        "KindName" => Array.IndexOf(f.Options, p.KindName), "Tile" => Array.IndexOf(f.Options, p.Tile.ToString()),
        "Blocked" => p.Blocked ? 1 : 0, _ => 0,
    };

    // ===== 写（调整：Int ±Step 钳制 / Enum 循环 / Bool 翻转 / Text 忽略返回 false）=====
    public static bool Adjust(ref Tstd.Core.GeneralDef c, Field f, int dir)
    {
        switch (f.Kind)
        {
            case FKind.Int:
                int iv = Raw(f, c);
                Set(ref c, f.Name, Math.Clamp(iv + dir * f.Step, f.Min, f.Max));
                return true;
            case FKind.Bool: Set(ref c, f.Name, Raw(f, c) == 0 ? 1 : 0); return true;
            case FKind.Enum:
                int n = f.Options.Length;
                int ei = (Raw(f, c) + dir + n) % n;
                SetText(ref c, f.Name, f.Options[ei]);
                return true;
            default: return false;
        }
    }
    public static bool Adjust(ref Tstd.Core.ItemDef it, Field f, int dir)
    {
        switch (f.Kind)
        {
            case FKind.Int:
                int iv = Raw(f, it);
                Set(ref it, f.Name, Math.Clamp(iv + dir * f.Step, f.Min, f.Max));
                return true;
            case FKind.Bool: Set(ref it, f.Name, Raw(f, it) == 0 ? 1 : 0); return true;
            case FKind.Enum:
                int n = f.Options.Length;
                int ei = (Raw(f, it) + dir + n) % n;
                if (f.Name == "Tier") Set(ref it, "Tier", ei);   // Tier 显示 0..4 ↔ 存档 1..5（Set 内 +1）
                else SetText(ref it, f.Name, f.Options[ei]);
                return true;
            default: return false;
        }
    }
    public static bool Adjust(ref BuildingGen.BuildingDef b, Field f, int dir)
    {
        switch (f.Kind)
        {
            case FKind.Int:
                int iv = Raw(f, b);
                Set(ref b, f.Name, Math.Clamp(iv + dir * f.Step, f.Min, f.Max));
                return true;
            case FKind.Enum:
                int n = f.Options.Length;
                SetText(ref b, f.Name, f.Options[(Raw(f, b) + dir + n) % n]);
                return true;
            default: return false;
        }
    }
    public static bool Adjust(ref BuildingGen.PropDef p, Field f, int dir)
    {
        switch (f.Kind)
        {
            case FKind.Int: return true;   // 陈设无 Int 字段
            case FKind.Bool: p.Blocked = !p.Blocked; return true;
            case FKind.Enum:
                int n = f.Options.Length;
                string v = f.Options[(Raw(f, p) + dir + n) % n];
                if (f.Name == "Tile") p.Tile = v.Length > 0 ? v[0] : 'r';
                else p.KindName = v;
                return true;
            default: return false;
        }
    }

    // ===== 写（Int/Bool 数值；Text 文本）=====
    public static void Set(ref Tstd.Core.GeneralDef c, string name, int v)
    {
        switch (name)
        {
            case "Str": c.Str = v; break;
            case "Int": c.Int = v; break;
            case "Speed": c.Speed = v; break;
            case "Hp": c.Hp = v; break;
            case "GrowHp": c.GrowHp = v; break;
            case "GrowStr": c.GrowStr = v; break;
            case "GrowInt": c.GrowInt = v; break;
            case "Leader": c.Leader = v != 0; break;
            case "Enemy": c.Enemy = v != 0; break;
        }
    }
    public static void Set(ref Tstd.Core.ItemDef it, string name, int v)
    {
        switch (name)
        {
            case "Atk": it.Atk = v; break;
            case "Def": it.Def = v; break;
            case "Value": it.Value = v; break;
            case "Price": it.Price = v; break;
            case "Tier": it.Tier = v + 1; break;   // Tier 显示 0..4 → 存档 1..5
        }
    }
    public static void Set(ref BuildingGen.BuildingDef b, string name, int v)
    {
        if (name == "W") b.W = v;
        else if (name == "H") b.H = v;
    }
    public static void SetText(ref Tstd.Core.GeneralDef c, string name, string v)
    {
        switch (name)
        {
            case "Name": c.Name = v; break;
            case "Type": break;
            case "Weapon": c.Weapon = v; break;
            case "Armor": c.Armor = v; break;
            case "Bio": c.Bio = v; break;
            default:
                // Enum 回落：Type/Effect
                if (name == "Type") { }
                break;
        }
    }
    public static void SetText(ref Tstd.Core.ItemDef it, string name, string v)
    {
        switch (name)
        {
            case "Name": it.Name = v; break;
            case "Type": it.Type = v; break;
            case "Effect": it.Effect = v; break;
            case "ExclusiveFor": it.ExclusiveFor = v; break;
            case "Desc": it.Desc = v; break;
        }
    }
    public static void SetText(ref BuildingGen.BuildingDef b, string name, string v)
    {
        if (name == "Name") b.Name = v;
        else if (name == "KindName") b.KindName = v;
    }
    public static void SetText(ref BuildingGen.PropDef p, string name, string v)
    {
        if (name == "Name") p.Name = v;
        else if (name == "KindName") p.KindName = v;
    }

    // ===== 校验（落盘前；空串=通过）=====
    public static string Validate(Tstd.Core.GeneralDef c)
    {
        if (c.Name.Length == 0) return "姓名不能为空";
        if (c.Str is < 0 or > 255) return "武力须在 0..255";
        if (c.Int is < 0 or > 255) return "智力须在 0..255";
        if (c.Speed is < 1 or > 180) return "速度须在 1..180（原版口径）";
        if (c.Hp <= 0) return "兵力须为正";
        return "";
    }
    public static string Validate(Tstd.Core.ItemDef it)
    {
        if (it.Name.Length == 0) return "名称不能为空";
        if (it.Type.Length == 0) return "类别不能为空";
        if (it.Type != "mount" && it.Tier is < 1 or > 5) return "品级须在 1..5";
        if (it.Price < 0) return "售价不能为负";
        return "";
    }
    public static string Validate(BuildingGen.BuildingDef b)
    {
        if (b.Name.Length == 0) return "名称不能为空";
        if (b.W is < 1 or > 9 || b.H is < 1 or > 9) return "占地须在 1..9";
        return "";
    }
    public static string Validate(BuildingGen.PropDef p)
    {
        if (p.Name.Length == 0) return "名称不能为空";
        return "";
    }
}
