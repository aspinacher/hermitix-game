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
///
/// 两套入口（状态互不干扰）：
/// · 静态成员 = 产品默认表（编辑器用·全局单表·默认目录 user://gen_edit）；
/// · LockTable = 按目录隔离的独立实例（自检/工具用·一个目录一张表·跑完可整体删除）。
/// 两者共用同一份读写/重掷实现（ReadLocks/WriteLocks/ToggleIn/RerollIn）·行为口径一致。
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

    /// 产品默认锁表（静态门面·编辑器每次打开时载入·改动即落盘）。
    private static Dictionary<string, List<string>> _locks = new();

    /// <summary>按目录隔离的锁表实例（自检/工具用）：内存表与目录一一绑定·与静态默认表互不干扰。</summary>
    public sealed class LockTable
    {
        private readonly string _dir;
        private Dictionary<string, List<string>> _locks = new();

        public LockTable(string dir) { _dir = dir; }

        /// 载入锁表（以盘为准·清空后重读替换内存表·文件缺失/为空/损坏 → 空表）。
        public void Load() { _locks = ReadLocks(_dir); }

        /// 落盘（返回是否成功）。
        public bool Save() { return WriteLocks(_dir, _locks); }

        public bool IsLocked(string itemId, string field) => IsLockedIn(_locks, itemId, field);

        /// 切换锁定（返回切换后状态）。可锁字段之外一律 false 不改。
        public bool ToggleLock(Tstd.Core.ItemDef it, string field) => ToggleIn(_locks, it, field);

        public IReadOnlyList<string> LocksOf(string itemId) => _locks.TryGetValue(itemId, out var s) ? s : Array.Empty<string>();

        /// 重掷：未锁数值字段按 ItemGen 同款带重 roll；Price 随值派生；返回改动字段列表。
        public List<string> Reroll(Tstd.Core.ItemDef it, GenRng rng) => RerollIn(_locks, it, rng);
    }

    /// 载入锁表（以盘为准·清空后重读替换内存表·编辑器每次打开时调）。
    public static void Load(string dir = Dir) { _locks = ReadLocks(dir); }

    /// 落盘（返回是否成功）。
    public static bool Save(string dir = Dir) { return WriteLocks(dir, _locks); }

    public static bool IsLocked(string itemId, string field) => IsLockedIn(_locks, itemId, field);

    /// 切换锁定（返回切换后状态）。可锁字段之外一律 false 不改。
    public static bool ToggleLock(Tstd.Core.ItemDef it, string field) => ToggleIn(_locks, it, field);

    public static IReadOnlyList<string> LocksOf(string itemId) => _locks.TryGetValue(itemId, out var s) ? s : Array.Empty<string>();

    /// 重掷：未锁数值字段按 ItemGen 同款带重 roll；Price 随值派生；返回改动字段列表。
    public static List<string> Reroll(Tstd.Core.ItemDef it, GenRng rng) => RerollIn(_locks, it, rng);

    // ===== 内部实现（静态默认表与隔离实例共用·逻辑单点）=====

    private static bool IsLockedIn(Dictionary<string, List<string>> t, string itemId, string field)
        => t.TryGetValue(itemId, out var fs2) && fs2.Contains(field);

    private static bool ToggleIn(Dictionary<string, List<string>> t, Tstd.Core.ItemDef it, string field)
    {
        if (!LockableFields(it).Contains(field)) return false;
        if (!t.TryGetValue(it.Id, out var set)) { set = new List<string>(); t[it.Id] = set; }
        if (set.Contains(field)) { set.Remove(field); if (set.Count == 0) t.Remove(it.Id); return false; }
        set.Add(field);
        return true;
    }

    private static List<string> RerollIn(Dictionary<string, List<string>> t, Tstd.Core.ItemDef it, GenRng rng)
    {
        var changed = new List<string>();
        bool lockAtk = IsLockedIn(t, it.Id, "Atk");
        bool lockDef = IsLockedIn(t, it.Id, "Def");
        bool lockVal = IsLockedIn(t, it.Id, "Value");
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

    /// 读盘（以盘为准）：文件缺失/为空/损坏 → 空表（绝不残留内存旧表·这是往返断言可复现的前提）。
    private static Dictionary<string, List<string>> ReadLocks(string dir)
    {
        var table = new Dictionary<string, List<string>>();
        string path = dir + "/itemlocks.json";
        string text = "";
        if (path.StartsWith("user://", StringComparison.Ordinal))
        {
            if (Godot.FileAccess.FileExists(path))
                using (var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read))
                    text = f?.GetAsText() ?? "";
        }
        else if (System.IO.File.Exists(path)) text = System.IO.File.ReadAllText(path);
        if (text.Length == 0) return table;
        try
        {
            var dto = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(text);
            if (dto != null) table = dto;
        }
        catch (JsonException) { /* 损坏则空表 */ }
        return table;
    }

    /// 写盘（整表覆盖写·返回是否成功）。
    private static bool WriteLocks(string dir, Dictionary<string, List<string>> table)
    {
        try
        {
            if (dir.StartsWith("user://", StringComparison.Ordinal)) Godot.DirAccess.MakeDirRecursiveAbsolute(dir);
            else System.IO.Directory.CreateDirectory(dir);
            string path = dir + "/itemlocks.json";
            var json = JsonSerializer.Serialize(table, new JsonSerializerOptions { WriteIndented = true });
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
}
