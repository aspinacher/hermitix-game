using Godot;
using System;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 第一章主菜单（等价 NES Start 菜单）。全部文案来自 ui_text.json；数据适配 battle_data v2 party 数组。
/// </summary>
public partial class MenuSystem : Node2D
{
    private string[] _items = Array.Empty<string>();
    private int _index;
    private bool _statusPage;
    private Node2D? _view;
    private double _cooldown;
    private JsonElement? _party;

    public Action<string>? OnCommand;

    public override void _Ready()
    {
        _items = GameConfig.SA("menu.items").ToArray();
        LoadParty();
        _cooldown = 0.15;
        Render();
    }

    private void LoadParty()
    {
        try
        {
            using var f = FileAccess.Open(GameConfig.Str("paths.battle_data"), FileAccess.ModeFlags.Read);
            _party = JsonDocument.Parse(f!.GetAsText()).RootElement.GetProperty("party");
        }
        catch { _party = null; }
    }

    public override void _Process(double delta)
    {
        if (_cooldown > 0) { _cooldown -= delta; return; }

        if (_statusPage)
        {
            if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter))
            { _statusPage = false; _cooldown = 0.25; Render(); }
            return;
        }

        if (Input.IsKeyPressed(Key.Up)) { _index = (_index + _items.Length - 1) % _items.Length; _cooldown = 0.15; Render(); }
        if (Input.IsKeyPressed(Key.Down)) { _index = (_index + 1) % _items.Length; _cooldown = 0.15; Render(); }

        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter))
        {
            _cooldown = 0.3;
            if (_index == 0) { _statusPage = true; Render(); }
            else OnCommand?.Invoke(_index switch { 1 => "save", 2 => "load", _ => "close" });
        }
    }

    private void Render()
    {
        _view?.QueueFree();
        _view = new Node2D();
        AddChild(_view);

        var border = new ColorRect { Color = new Color(0.9f, 0.9f, 0.9f), Position = new Vector2(174, 8), Size = new Vector2(74, 66) };
        var panel = new ColorRect { Color = new Color(0.08f, 0.08f, 0.25f), Position = new Vector2(176, 10), Size = new Vector2(70, 62) };
        _view.AddChild(border);
        _view.AddChild(panel);

        for (int i = 0; i < _items.Length; i++)
        {
            var c = i == _index ? new Color(1, 1, 0.3f) : new Color(0.85f, 0.85f, 0.85f);
            RomFont.DrawText(_view, (i == _index ? ">" : " ") + _items[i], 180, 14 + i * 13, 1f, c, RomData.CharToIdx);
        }

        if (_statusPage) RenderStatus();
    }

    private void RenderStatus()
    {
        var border = new ColorRect { Color = new Color(0.9f, 0.9f, 0.9f), Position = new Vector2(8, 82), Size = new Vector2(240, 104) };
        var panel = new ColorRect { Color = new Color(0.08f, 0.08f, 0.25f), Position = new Vector2(10, 84), Size = new Vector2(236, 100) };
        _view!.AddChild(border);
        _view.AddChild(panel);

        float y = 90;
        RomFont.DrawText(_view, GameConfig.S("menu.status_title"), 14, y, 1f, new Color(1f, 0.85f, 0.3f), RomData.CharToIdx);
        y += 15;
        if (_party is JsonElement party && party.ValueKind == JsonValueKind.Array)
        {
            foreach (var o in party.EnumerateArray())
            {
                string line = o.GetProperty("name").GetString() + " "
                            + GameConfig.S("battle.label_soldiers") + o.GetProperty("soldiers").GetInt32() + " "
                            + GameConfig.S("menu.stat_str") + o.GetProperty("str").GetInt32() + " "
                            + GameConfig.S("menu.stat_int") + o.GetProperty("int").GetInt32() + " "
                            + GameConfig.S("menu.stat_agi") + o.GetProperty("agi").GetInt32();
                RomFont.DrawText(_view, line, 14, y, 1f, new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 226f);
                y += 13;
            }
        }
        RomFont.DrawText(_view, GameConfig.S("menu.status_back"), 14, y + 6, 1f, new Color(0.6f, 0.6f, 0.7f), RomData.CharToIdx);
    }
}