using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 回合制战斗系统（第一章）。
/// 数据流：battle_data.json（武将/敌人数值） + ROM 字库渲染。
/// 指令：攻击 / 计策 / 防御 / 逃跑（方向键选择，Z 确认）。
/// </summary>
public partial class BattleSystem : Node2D
{
    private class Unit
    {
        public string Name = "";
        public int Hp, MaxHp, Atk, Def, Spd;
        public bool Defending;
        public bool Alive => Hp > 0;
    }

    private JsonElement _data;
    private List<Unit> _party = new();
    private List<Unit> _enemies = new();
    private int _cmdIndex;
    private int _actorIndex;
    private string _log = "";
    private Node2D? _view;
    private bool _busy;
    private double _cooldown;
    private static readonly string[] Commands = { "攻", "計策", "防禦", "逃跑" }; // 攻擊的「擊」待字庫擴展後補全

    [Signal] public delegate void BattleFinishedEventHandler(bool victory);

    public override void _Ready()
    {
        using var f = FileAccess.Open("res://assets/battle_data.json", FileAccess.ModeFlags.Read);
        _data = JsonDocument.Parse(f!.GetAsText()).RootElement;
        SetupBattle();
        Render();
    }

    private void SetupBattle()
    {
        var officers = _data.GetProperty("officers");
        foreach (var name in new[] { "劉備", "關羽", "張飛" })
            _party.Add(LoadUnit(officers.GetProperty(name), name));

        var enemies = _data.GetProperty("enemies");
        var first = _data.GetProperty("first_battle");
        foreach (var en in first.GetProperty("enemies").EnumerateArray())
        {
            var n = en.GetString()!;
            _enemies.Add(LoadUnit(enemies.GetProperty(n), n));
        }
        _log = first.GetProperty("story").GetString() ?? "";
        _actorIndex = 0;
        _cmdIndex = 0;
    }

    private static Unit LoadUnit(JsonElement j, string name) => new()
    {
        Name = name,
        Hp = j.GetProperty("hp").GetInt32(),
        MaxHp = j.GetProperty("hp").GetInt32(),
        Atk = j.GetProperty("atk").GetInt32(),
        Def = j.GetProperty("def").GetInt32(),
        Spd = j.GetProperty("spd").GetInt32(),
    };

    public override void _Process(double delta)
    {
        if (_cooldown > 0) _cooldown -= delta;
        if (_busy || _cooldown > 0) return;

        if (Input.IsKeyPressed(Key.Up)) { _cmdIndex = (_cmdIndex + Commands.Length - 1) % Commands.Length; Render(); _cooldown = 0.15; }
        if (Input.IsKeyPressed(Key.Down)) { _cmdIndex = (_cmdIndex + 1) % Commands.Length; Render(); _cooldown = 0.15; }

        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter))
        {
            _cooldown = 0.2;
            ExecuteCommand(_cmdIndex);
        }
    }

    private void ExecuteCommand(int cmd)
    {
        if (_actorIndex >= _party.Count || !_party[_actorIndex].Alive) { NextActor(); return; }
        var actor = _party[_actorIndex];
        switch (cmd)
        {
            case 0: // 攻擊
                var target = _enemies.Find(e => e.Alive);
                if (target is null) { Win(); return; }
                int dmg = Mathf.Max(1, actor.Atk - target.Def / 2 + (int)(GD.Randi() % 8));
                target.Hp -= dmg;
                _log = $"{actor.Name} 攻 {target.Name}，{dmg} 傷害！";
                break;
            case 1: // 計策（簡化：全敵傷害）
                foreach (var e in _enemies) if (e.Alive) e.Hp -= Mathf.Max(1, actor.Atk / 2 - e.Def / 4);
                _log = $"{actor.Name} 施放計策，敵全體受損！";
                break;
            case 2: // 防禦
                actor.Defending = true;
                _log = $"{actor.Name} 採取防禦！";
                break;
            case 3: // 逃跑
                _log = "成功撤退！";
                EmitSignal(SignalName.BattleFinished, false);
                QueueFree();
                return;
        }

        // 檢查勝利
        if (_enemies.TrueForAll(e => !e.Alive)) { Win(); return; }

        // 敵方回合（存活敵人各攻擊一次）
        foreach (var e in _enemies)
        {
            if (!e.Alive) continue;
            var t = _party.Find(p => p.Alive);
            if (t is null) break;
            int edmg = Mathf.Max(1, e.Atk - (t.Defending ? t.Def : t.Def / 2) + (int)(GD.Randi() % 6));
            t.Hp -= edmg;
            _log += $"\n{e.Name} 攻 {t.Name}，{edmg} 傷害！";
            t.Defending = false;
        }
        if (_party.TrueForAll(p => !p.Alive))
        {
            _log += "\n我軍全滅！";
            Render();
            _busy = true;
            return;
        }
        NextActor();
        Render();
    }

    private void NextActor()
    {
        _actorIndex = (_actorIndex + 1) % _party.Count;
        for (int i = 0; i < _party.Count; i++)
        {
            int idx = (_actorIndex + i) % _party.Count;
            if (_party[idx].Alive) { _actorIndex = idx; break; }
        }
        _cmdIndex = 0;
    }

    private void Win()
    {
        _log = "戰鬥勝利！獲得經驗值！";
        EmitSignal(SignalName.BattleFinished, true);
        Render();
        _busy = true;
    }

    private void Render()
    {
        _view?.QueueFree();
        _view = new Node2D();
        AddChild(_view);

        var bg = new ColorRect { Color = new Color(0.03f, 0.04f, 0.12f), Size = new Vector2(256, 240) };
        _view.AddChild(bg);

        // 敌人列表（右上，1x 原生字）
        float ey = 12;
        foreach (var e in _enemies)
        {
            string s = $"{e.Name} 兵力{Mathf.Max(0, e.Hp)}";
            RomFont.DrawText(_view, e.Alive ? s : $"{e.Name} 陣亡", 130, ey, 1f,
                             e.Alive ? new Color(1, 0.6f, 0.5f) : new Color(0.5f, 0.5f, 0.5f), RomData.CharToIdx, maxWidth: 120f);
            ey += 16;
        }

        // 我方列表（左上）
        float py = 12;
        foreach (var p in _party)
        {
            string s = $"{p.Name} 兵力{Mathf.Max(0, p.Hp)}";
            RomFont.DrawText(_view, s, 6, py, 1f,
                             p.Alive ? new Color(0.6f, 1, 0.7f) : new Color(0.5f, 0.5f, 0.5f), RomData.CharToIdx, maxWidth: 120f);
            py += 16;
        }

        // 指令菜单（左中）
        float cy = 100;
        for (int i = 0; i < Commands.Length; i++)
        {
            var c = i == _cmdIndex ? new Color(1, 1, 0.3f) : new Color(0.75f, 0.75f, 0.75f);
            RomFont.DrawText(_view, (i == _cmdIndex ? ">" : " ") + Commands[i], 6, cy + i * 13, 1f, c, RomData.CharToIdx);
        }

        // 战斗日志（底部）
        RomFont.DrawText(_view, _log, 6, 165, 1f, new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 244f);
    }
}
