using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 回合制战斗系统（第一章）——按原版公式实现。文案全部来自 ui_text.json（禁止硬编码）。
/// 数据：battle_data.json v2（ROM 解码 + retro-kouryakujo 攻略页交叉验证）。
/// 公式：str×wp ×(2560/def)÷256 ×兵÷256 ×65÷256 ×剧情倍率 ×乱数(20-30)/256 ×会心段
///       ×(2+(LV-1)×0.025 我方) ÷2 防守 +1；每步 ÷256 取整；def=0 按 4。
/// 会心：段0 乱数≤敏捷/8 升段1；段1-4 按 8 回中 4/2/1/1 升段，失败回 0；倍率 1.0-3.0。
/// 行动序：按敏捷降序。第一章无军师→策略不可用；剧情战撤退不可。
/// </summary>
public partial class BattleSystem : Node2D
{
    private class Unit
    {
        public string Name = "";
        public int Str, Int, Agi, Soldiers, MaxSoldiers;
        public int WeaponPower; // 敌方=AP
        public int Defense;     // 敌方=AC；我方无防具=0(按4计)
        public bool IsAlly;
        public bool Defending;
        public int CritStage;
        public bool Alive => Soldiers > 0;
    }

    private static readonly double[] CritMult = { 1.0, 1.21, 1.4, 1.6, 2.0, 3.0 };
    private static readonly int[] CritAdvance = { 4, 2, 1, 1 }; // 段1-4：8 回中升段次数

    private JsonElement _data;
    private int _armyLevel = 1;
    private List<Unit> _party = new();
    private List<Unit> _enemies = new();
    private List<Unit> _turnOrder = new();
    private int _turnIdx;
    private int _cmdIndex;
    private string _log = "";
    private Node2D? _view;
    private bool _busy;
    private bool _retreatAllowed;
    private double _cooldown;
    private string[] _commands = Array.Empty<string>();
    private string _battleKey = "first_battle";

    [Signal] public delegate void BattleFinishedEventHandler(bool victory);

    /// <summary>指定战斗编成（battles 键名），须在加入场景树前调用。</summary>
    public void SetBattle(string key) { _battleKey = key; }

    public override void _Ready()
    {
        using var f = FileAccess.Open(GameConfig.Str("paths.battle_data"), FileAccess.ModeFlags.Read);
        _data = JsonDocument.Parse(f!.GetAsText()).RootElement;
        _commands = GameConfig.SA("battle.commands").ToArray();
        _armyLevel = _data.GetProperty("army_level").GetInt32();
        SetupBattle(_battleKey);
        Render();
    }

    private void SetupBattle(string key)
    {
        _party.Clear(); _enemies.Clear();
        foreach (var p in _data.GetProperty("party").EnumerateArray())
        {
            _party.Add(new Unit
            {
                Name = p.GetProperty("name").GetString()!,
                Str = p.GetProperty("str").GetInt32(),
                Int = p.GetProperty("int").GetInt32(),
                Agi = p.GetProperty("agi").GetInt32(),
                Soldiers = p.GetProperty("soldiers").GetInt32(),
                WeaponPower = p.GetProperty("weapon").GetInt32(),
                Defense = 0, // 无防具按 4 计（公式规则）
                IsAlly = true,
            });
        }
        var b = _data.GetProperty("battles").GetProperty(key);
        foreach (var e in b.GetProperty("enemies").EnumerateArray())
        {
            _enemies.Add(new Unit
            {
                Name = e.GetProperty("name").GetString()!,
                Str = e.GetProperty("str").GetInt32(),
                Int = e.GetProperty("int").GetInt32(),
                Agi = e.GetProperty("agi").GetInt32(),
                Soldiers = e.GetProperty("soldiers").GetInt32(),
                WeaponPower = e.GetProperty("ap").GetInt32(),
                Defense = e.GetProperty("ac").GetInt32(),
                IsAlly = false,
            });
        }
        foreach (var u in _party) u.MaxSoldiers = u.Soldiers;
        foreach (var u in _enemies) u.MaxSoldiers = u.Soldiers;
        _retreatAllowed = b.GetProperty("retreat_allowed").GetBoolean();
        _log = b.GetProperty("intro").GetString() ?? "";
        BuildTurnOrder();
        _turnIdx = 0; _cmdIndex = 0;
    }

    private void BuildTurnOrder()
    {
        _turnOrder = new List<Unit>();
        _turnOrder.AddRange(_party);
        _turnOrder.AddRange(_enemies);
        _turnOrder.RemoveAll(u => !u.Alive);
        _turnOrder.Sort((a, b) => b.Agi.CompareTo(a.Agi)); // 敏捷降序
    }

    // ---- 原版伤害公式（每步 ÷256 取整）----
    private int CalcDamage(Unit atk, Unit def, int multiplier)
    {
        int d = atk.Str * atk.WeaponPower;
        int effDef = def.Defense == 0 ? 4 : def.Defense;
        if (!atk.IsAlly) effDef = def.Defense == 0 ? 4 : def.Defense + _armyLevel; // 敌攻我：守备+军LV
        d = d * (2560 / effDef) / 256;
        d = d * atk.Soldiers / 256;
        d = d * 65 / 256;
        d = d * multiplier;
        d = d * (int)(20 + GD.Randi() % 11) / 256; // 乱数 20-30/256
        d = (int)Math.Round(d * CritMult[atk.CritStage]);
        if (atk.IsAlly) d = (int)(d * (2.0 + (_armyLevel - 1) * 0.025));
        if (def.Defending) d /= 2;
        return d + 1;
    }

    // ---- 会心段状态机 ----
    private void AdvanceCrit(Unit u)
    {
        int roll = (int)(GD.Randi() % 256);
        if (u.CritStage == 0)
        {
            if (roll <= u.Agi / 8) u.CritStage = 1;
        }
        else if (u.CritStage <= 4)
        {
            if (roll % 8 < CritAdvance[u.CritStage - 1]) u.CritStage++;
            else u.CritStage = 0;
        }
    }

    private Unit? CurrentActor()
    {
        for (int i = 0; i < _turnOrder.Count; i++)
        {
            var u = _turnOrder[(_turnIdx + i) % _turnOrder.Count];
            if (u.Alive) { _turnIdx = (_turnIdx + i) % _turnOrder.Count; return u; }
        }
        return null;
    }

    public override void _Process(double delta)
    {
        if (_cooldown > 0) { _cooldown -= delta; return; }
        if (_busy) return;
        var actor = CurrentActor();
        if (actor is null) return;

        if (!actor.IsAlly)
        {
            EnemyAct(actor);
            _cooldown = 0.45;
            return;
        }

        if (Input.IsKeyPressed(Key.Up)) { _cmdIndex = (_cmdIndex + _commands.Length - 1) % _commands.Length; Render(); _cooldown = 0.15; }
        if (Input.IsKeyPressed(Key.Down)) { _cmdIndex = (_cmdIndex + 1) % _commands.Length; Render(); _cooldown = 0.15; }
        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter))
        {
            _cooldown = 0.3;
            Execute(actor, _cmdIndex);
        }
    }

    private void Execute(Unit actor, int cmd)
    {
        switch (cmd)
        {
            case 0:
                AllyAttack(actor);
                break;
            case 1: // 計策：第一章无军师，不可用
                _log = GameConfig.S("battle.msg_tactics_unavailable");
                Render();
                return;
            case 2:
                actor.Defending = true;
                _log = GameConfig.FmtN(GameConfig.S("battle.fmt_defend"), new() { ["a"] = actor.Name });
                break;
            case 3:
                if (!_retreatAllowed) { _log = GameConfig.S("battle.msg_retreat_banned"); Render(); return; }
                _log = GameConfig.S("battle.msg_retreat_ok");
                EmitSignal(SignalName.BattleFinished, false);
                QueueFree();
                return;
        }
        if (CheckEnd()) return;
        NextTurn();
        Render();
    }

    private void AllyAttack(Unit actor)
    {
        var target = _enemies.Find(e => e.Alive);
        if (target is null) return;
        AdvanceCrit(actor);
        int dmg = CalcDamage(actor, target, 1);
        target.Soldiers = Math.Max(0, target.Soldiers - dmg);
        _log = GameConfig.FmtN(GameConfig.S("battle.fmt_attack"), new()
        {
            ["a"] = actor.Name, ["b"] = target.Name, ["d"] = dmg.ToString(),
        }) + (actor.CritStage >= 2 ? GameConfig.S("battle.fmt_crit_suffix") : "");
    }

    private void EnemyAct(Unit actor)
    {
        var targets = _party.FindAll(p => p.Alive);
        if (targets.Count == 0) return;
        var t = targets[(int)(GD.Randi() % (uint)targets.Count)];
        AdvanceCrit(actor);
        int dmg = CalcDamage(actor, t, 1);
        t.Soldiers = Math.Max(0, t.Soldiers - dmg);
        t.Defending = false;
        _log = GameConfig.FmtN(GameConfig.S("battle.fmt_attack"), new()
        {
            ["a"] = actor.Name, ["b"] = t.Name, ["d"] = dmg.ToString(),
        });
        if (CheckEnd()) return;
        NextTurn();
        Render();
    }

    private bool CheckEnd()
    {
        if (_enemies.TrueForAll(e => !e.Alive))
        {
            _log = GameConfig.S("battle.msg_victory");
            EmitSignal(SignalName.BattleFinished, true);
            Render();
            _busy = true;
            return true;
        }
        if (_party.TrueForAll(p => !p.Alive))
        {
            _log = GameConfig.S("battle.msg_wipe");
            Render();
            _busy = true;
            return true;
        }
        return false;
    }

    private void NextTurn()
    {
        _turnIdx = (_turnIdx + 1) % Math.Max(1, _turnOrder.Count);
        _cmdIndex = 0;
        if (_turnIdx == 0) BuildTurnOrder();
    }

    private void Render()
    {
        _view?.QueueFree();
        _view = new Node2D();
        AddChild(_view);

        var bg = new ColorRect { Color = new Color(0.03f, 0.04f, 0.12f), Size = new Vector2(256, 240) };
        _view.AddChild(bg);

        string lSol = GameConfig.S("battle.label_soldiers");
        string lDead = GameConfig.S("battle.label_dead");

        float ey = 12;
        foreach (var e in _enemies)
        {
            string s = e.Name + " " + lSol + Mathf.Max(0, e.Soldiers);
            RomFont.DrawText(_view, e.Alive ? s : e.Name + " " + lDead, 130, ey, 1f,
                             e.Alive ? new Color(1, 0.6f, 0.5f) : new Color(0.5f, 0.5f, 0.5f), RomData.CharToIdx, maxWidth: 120f);
            ey += 16;
        }

        float py = 12;
        foreach (var p in _party)
        {
            string s = p.Name + " " + lSol + Mathf.Max(0, p.Soldiers);
            RomFont.DrawText(_view, p.Alive ? s : p.Name + " " + lDead, 6, py, 1f,
                             p.Alive ? new Color(0.6f, 1, 0.7f) : new Color(0.5f, 0.5f, 0.5f), RomData.CharToIdx, maxWidth: 120f);
            py += 16;
        }

        var actor = _busy ? null : CurrentActor();
        if (actor is not null && actor.IsAlly)
        {
            float cy = 100;
            for (int i = 0; i < _commands.Length; i++)
            {
                var c = i == _cmdIndex ? new Color(1, 1, 0.3f) : new Color(0.75f, 0.75f, 0.75f);
                RomFont.DrawText(_view, (i == _cmdIndex ? ">" : " ") + _commands[i], 6, cy + i * 13, 1f, c, RomData.CharToIdx);
            }
            RomFont.DrawText(_view, ">" + actor.Name, 100, 100, 1f, new Color(1f, 0.85f, 0.3f), RomData.CharToIdx);
        }

        RomFont.DrawText(_view, _log, 6, 165, 1f, new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 244f);
    }
}