using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Wanxiang.Core;

namespace Wanxiang;

/// <summary>行军武将实例（定义 + 运行时状态）。</summary>
public sealed class GeneralInst
{
    public GeneralDef Def = null!;
    public int Level = 1;
    public int Hp;
    public int Mp;
    public int Exp;

    public string Id => Def.Id;
    public string Name => Def.Name;
    public int MaxHp => HpMaxFor();
    public int MaxMp => MpMaxFor();
    public bool Alive => Hp > 0;

    // 成长公式（数值原创）：HP = 16 + Lv*10 + Str*3；MP = 4 + Lv*2 + Int*2
    private int HpMaxFor() => 16 + Level * 10 + Def.Str * 3;
    private int MpMaxFor() => 4 + Level * 2 + Def.Int * 2;

    public void FullRestore() { Hp = MaxHp; Mp = MaxMp; }
    public void LevelUp() { Level++; Exp = 0; Hp = Math.Min(MaxHp, Hp + 10); }
}

public enum BattleOutcome { Fight, Fled, Lost }

/// <summary>全局玩家状态：编队/行囊/金钱/旗标/章节/地图坐标。</summary>
public sealed class GameState
{
    public List<GeneralInst> Party { get; } = new();
    public List<GeneralInst> Reserve { get; } = new();
    public Dictionary<string, int> Bag { get; } = new();
    public HashSet<string> Flags { get; } = new();
    public HashSet<string> LearnedTactics { get; } = new();
    public int Gold { get; set; } = 100;
    public string Chapter { get; set; } = "ch1";
    public string Map { get; set; } = "world1";
    public int X { get; set; } = 2;
    public int Y { get; set; } = 2;
    public HashSet<string> VisitedTowns { get; } = new();
    public HashSet<string> ShownTownNames { get; } = new();
    public string TownReturnMap { get; set; } = "";
    public int TownReturnX { get; set; }
    public int TownReturnY { get; set; }
    /// <summary>装备栏：武将 id → 道具 id（武器店购得即装备，数值原创）。</summary>
    public Dictionary<string, string> Equip { get; } = new();

    public bool HasFlag(string f) => Flags.Contains(f);
    public void AddFlag(string f) => Flags.Add(f);
    public bool HasGeneral(string id) => Party.Any(g => g.Id == id) || Reserve.Any(g => g.Id == id);
    public GeneralInst? FindGeneral(string id) => Party.FirstOrDefault(g => g.Id == id) ?? Reserve.FirstOrDefault(g => g.Id == id);

    public void AddGeneral(Data db, string id)
    {
        var def = db.GetGeneral(id);
        if (def == null || HasGeneral(id)) return;
        var inst = new GeneralInst { Def = def, Level = def.Lv, Hp = 0, Mp = 0 };
        inst.FullRestore();
        if (Party.Count < 4) Party.Add(inst); else Reserve.Add(inst);
    }

    /// <summary>
    /// 离队（CL-04，与 AddGeneral 对偶）：Party 优先移除，Reserve 兜底；不在队为幂等 no-op 返回 false。
    /// Q-05（离队点与行李处置）未取证前只清队不动装备——CL-13 役所預かり所落地时补齐寄存。
    /// </summary>
    public bool RemoveGeneral(string id)
    {
        var g = Party.FirstOrDefault(x => x.Id == id);
        if (g != null) { Party.Remove(g); return true; }
        g = Reserve.FirstOrDefault(x => x.Id == id);
        if (g != null) { Reserve.Remove(g); return true; }
        return false;
    }

    public void AddItem(string id, int n)
    {
        if (n <= 0) n = 1;
        Bag[id] = Bag.GetValueOrDefault(id) + n;
    }

    public bool RemoveItem(string id, int n = 1)
    {
        if (!Bag.TryGetValue(id, out var has) || has < n) return false;
        if (has == n) Bag.Remove(id); else Bag[id] = has - n;
        return true;
    }

    public void LearnTactic(string id) => LearnedTactics.Add(id);

    public void HealAll()
    {
        foreach (var g in Party.Concat(Reserve)) g.FullRestore();
    }

    public int PartyMaxLevel => Party.Count == 0 ? 1 : Party.Max(g => g.Level);

    public void NewGame(Data db)
    {
        Party.Clear(); Reserve.Clear(); Bag.Clear(); Flags.Clear(); LearnedTactics.Clear();
        VisitedTowns.Clear(); ShownTownNames.Clear();
        Gold = 100;
        Chapter = "ch1";
        var ch = db.Chapters.Find(c => c.Id == "ch1");
        Map = ch?.StartMap ?? "xuzhou_palace";
        X = ch?.StartX ?? 11; Y = ch?.StartY ?? 12;
        TownReturnMap = ""; TownReturnX = 0; TownReturnY = 0;
        Equip.Clear();
        // 原作实证开局：宫殿内仅刘备；朱灵+路昭（对话曹操后）、关羽（宫门口）、张飞（桥头）依次加入
        AddGeneral(db, "liuBei");
        Bag["huiYao"] = 3;
        LearnTactic("huoLian");   // 刘备初始兵法：火炼（数值原创）
    }

    // ===== 存档（民居设施）：user://save.json，原子写 =====

    private sealed class GenSave { public string Id { get; set; } = ""; public int Lv { get; set; } public int Hp { get; set; } public int Mp { get; set; } public int Exp { get; set; } }

    private sealed class SaveDto
    {
        public int Version { get; set; } = 1;
        public string Chapter { get; set; } = "";
        public string Map { get; set; } = "";
        public int X { get; set; } public int Y { get; set; }
        public int Gold { get; set; }
        public List<string> Party { get; set; } = new();
        public List<string> Reserve { get; set; } = new();
        public List<GenSave> Generals { get; set; } = new();
        public Dictionary<string, int> Bag { get; set; } = new();
        public List<string> Flags { get; set; } = new();
        public List<string> LearnedTactics { get; set; } = new();
        public List<string> VisitedTowns { get; set; } = new();
        public List<string> ShownTownNames { get; set; } = new();
        public Dictionary<string, string> Equip { get; set; } = new();
    }

    public string Serialize()
    {
        var dto = new SaveDto
        {
            Chapter = Chapter, Map = Map, X = X, Y = Y, Gold = Gold,
            Party = Party.ConvertAll(g => g.Id), Reserve = Reserve.ConvertAll(g => g.Id),
            Generals = Party.Concat(Reserve).ToList().ConvertAll(g => new GenSave { Id = g.Id, Lv = g.Level, Hp = g.Hp, Mp = g.Mp, Exp = g.Exp }),
            Bag = new Dictionary<string, int>(Bag),
            Flags = new List<string>(Flags),
            LearnedTactics = new List<string>(LearnedTactics),
            VisitedTowns = new List<string>(VisitedTowns),
            ShownTownNames = new List<string>(ShownTownNames),
            Equip = new Dictionary<string, string>(Equip),
        };
        return JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
    }

    public static GameState? Deserialize(Data db, string json)
    {
        var dto = JsonSerializer.Deserialize<SaveDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (dto == null || string.IsNullOrEmpty(dto.Map)) return null;
        var st = new GameState
        {
            Chapter = dto.Chapter.Length > 0 ? dto.Chapter : "ch1",
            Map = dto.Map, X = dto.X, Y = dto.Y, Gold = dto.Gold,
        };
        foreach (var gs in dto.Generals)
        {
            var def = db.GetGeneral(gs.Id);
            if (def == null) continue;
            var inst = new GeneralInst { Def = def, Level = Math.Max(1, gs.Lv), Exp = gs.Exp };
            inst.Hp = Math.Clamp(gs.Hp, 1, inst.MaxHp);
            inst.Mp = Math.Clamp(gs.Mp, 0, inst.MaxMp);
            if (dto.Party.Contains(gs.Id) && st.Party.Count < 4) st.Party.Add(inst);
            else st.Reserve.Add(inst);
        }
        // 缺员兜底：编队为空则回标题名单三人
        if (st.Party.Count == 0)
        {
            foreach (var id in new[] { "liuBei", "guanYu", "zhangFei" })
            {
                var def = db.GetGeneral(id);
                if (def != null && !st.HasGeneral(id))
                {
                    var inst = new GeneralInst { Def = def, Level = def.Lv, Exp = 0 };
                    inst.FullRestore();
                    st.Party.Add(inst);
                }
            }
        }
        foreach (var kv in dto.Bag) st.Bag[kv.Key] = kv.Value;
        foreach (var f in dto.Flags) st.Flags.Add(f);
        foreach (var t in dto.LearnedTactics) st.LearnedTactics.Add(t);
        foreach (var t in dto.VisitedTowns) st.VisitedTowns.Add(t);
        foreach (var t in dto.ShownTownNames) st.ShownTownNames.Add(t);
        foreach (var kv in dto.Equip) if (db.GetItem(kv.Value) != null) st.Equip[kv.Key] = kv.Value;
        return st;
    }
}