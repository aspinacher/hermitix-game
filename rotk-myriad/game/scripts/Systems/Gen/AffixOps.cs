using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// 装备词条重掷/锁定（G6·工位状态 §3）：
/// 重掷=按 ItemGen 同款基础带+品级乘区重 roll 未锁数值字段（锁定的原样保留）；
/// 价随值走（Price 派生·不单锁）；品级不重掷（创建时定级）。
/// 锁存储=user://gen_edit/itemlocks.json（Id→字段名数组）·零 schema 变更（不塞 ItemDef）。
/// </summary>
public static class AffixOps
{
    private const string Dir = "user://gen_edit";
    private const string File = "user://gen_edit/itemlocks.json";

    // 可锁/可重掷字段（按类型）：武器 Atk·防具 Def·饰品 Atk+Def·消耗 Value
    public static string[] LockableFields(Tstd.Core.ItemDef it) => it.Type switch
    {
        "weapon" => new[] { "Atk" },
        "armor" => new[] { "Def" },
        "accessory" => new[] { "Atk", "Def" },
        "consume" => new[] { "Value" },
        _ => Array.Empty<string>(),
    };

    private static Dictionary<string, List<string>> _locks = new();
    private static bool _loaded;

    /// 载入锁表（以盘为准·每次调用重读替换内存表·编辑器每次打开时调）。
    public static void Load(string dir = Dir)
    {
        string path = dir + "/itemlocks.json";
        string text = "";
        if (path.StartsWith("user://", StringComparison.Ordinal))
        {
            if (Godot.FileAccess.FileExists(path))
                using (var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read))
                    text = f?.GetAsText() ?? "";
        }
        else if (System.IO.File.Exists(path)) text = System.IO.File.ReadAllText(path);
        if (text.Length == 0) return;
        try
        {
            var dto = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(text);
            if (dto != null) _locks = dto;
        }
        catch (JsonException) { /* 损坏则空表 */ }
    }

    /// 落盘（返回是否成功）。
    public static bool Save(string dir = Dir)
    {
        try
        {
            if (dir.StartsWith("user://", StringComparison.Ordinal)) Godot.DirAccess.MakeDirRecursiveAbsolute(dir);
            else System.IO.Directory.CreateDirectory(dir);
            string path = dir + "/itemlocks.json";
            var json = JsonSerializer.Serialize(_locks, new JsonSerializerOptions { WriteIndented = true });
            if (path.StartsWith("user://", StringComparison.Ordinal))
            {
                using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
                if (f == null) return false;
                f.StoreString(json);
                return true;
            }
            System.IO.File.WriteAllText(path, json);
            return true;
        }
        catch (System.Exception) { return false; }
    }

    public static bool IsLocked(string itemId, string field) => _locks.TryGetValue(itemId, out var fs2) && fs2.Contains(field);

    /// 切换锁定（返回切换后状态）。可锁字段之外一律 false 不改。
    public static bool ToggleLock(Tstd.Core.ItemDef it, string field)
    {
        if (!LockableFields(it).Contains(field)) return false;
        if (!_locks.TryGetValue(it.Id, out var set)) { set = new List<string>(); _locks[it.Id] = set; }
        if (set.Contains(field)) { set.Remove(field); if (set.Count == 0) _locks.Remove(it.Id); return false; }
        set.Add(field);
        return true;
    }

    public static IReadOnlyList<string> LocksOf(string itemId) => _locks.TryGetValue(itemId, out var s) ? s : Array.Empty<string>();

    /// 重掷：未锁数值字段按 ItemGen 同款带重 roll；Price 随值派生；返回改动字段列表。
    public static List<string> Reroll(Tstd.Core.ItemDef it, GenRng rng)
    {
        var changed = new List<string>();
        bool lockAtk = IsLocked(it.Id, "Atk");
        bool lockDef = IsLocked(it.Id, "Def");
        bool lockVal = IsLocked(it.Id, "Value");
        int tier = Math.Clamp(it.Tier, 1, 5);
        switch (it.Type)
        {
            case "weapon":
                if (!lockAtk)
                {
                    int baseAtk = rng.Range(8, 30);
                    it.Atk = Formulas.TierAtk(baseAtk, tier);
                    changed.Add("Atk");
                }
                it.Price = 20 + it.Atk * 6;   // 价随值走
                break;
            case "armor":
                if (!lockDef)
                {
                    int baseDef = rng.Range(15, 45);
                    it.Def = Formulas.TierDef(baseDef, tier);
                    changed.Add("Def");
                }
                it.Price = 15 + it.Def * 5;
                break;
            case "accessory":
                if (!lockAtk || !lockDef)
                {
                    int baseV = rng.Range(5, 20);
                    if (!lockAtk) { it.Atk = Formulas.TierAtk(baseV / 2, tier); changed.Add("Atk"); }
                    if (!lockDef) { it.Def = Formulas.TierDef(baseV / 2, tier); changed.Add("Def"); }
                }
                it.Price = 50 + (it.Atk + it.Def) * 8;
                break;
            case "consume":
                if (!lockVal)
                {
                    it.Value = it.Effect switch
                    {
                        "heal" => rng.Range(200, 900),
                        "revive" => rng.Range(30, 60),
                        _ => 0,
                    };
                    changed.Add("Value");
                }
                it.Price = 30 + it.Value / 4;
                break;
        }
        return changed;
    }
}
