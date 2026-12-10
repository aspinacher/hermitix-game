using Godot;
using System;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 第一章主菜单（等价 NES Start 菜单）。
/// 由 Chapter1Map 用 ESC/M 开关；方向键选择，Z/Enter 确认。
/// 项目：状态（队伍兵力/武力/防御） / 存档 / 读档 / 关闭。
/// </summary>
public partial class MenuSystem : Node2D
{
    private static readonly string[] Items = { "狀態", "存檔", "讀檔", "結束" }; // ROM 字库为繁体
    private int _index;
    private bool _statusPage;
    private Node2D? _view;
    private double _cooldown;
    private JsonElement? _officers;

    /// <summary>命令回调：save / load / close。</summary>
    public Action<string>? OnCommand;

    public override void _Ready()
    {
        LoadOfficers();
        _cooldown = 0.15; // 防止打开菜单的同一按键立即触发选择
        Render();
    }

    private void LoadOfficers()
    {
        try
        {
            using var f = FileAccess.Open("res://assets/battle_data.json", FileAccess.ModeFlags.Read);
            _officers = JsonDocument.Parse(f!.GetAsText()).RootElement.GetProperty("officers");
        }
        catch { _officers = null; }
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

        if (Input.IsKeyPressed(Key.Up)) { _index = (_index + Items.Length - 1) % Items.Length; _cooldown = 0.15; Render(); }
        if (Input.IsKeyPressed(Key.Down)) { _index = (_index + 1) % Items.Length; _cooldown = 0.15; Render(); }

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

        // NES 风格框（右上）：白边 + 深底（后续可替换为 dialog_box_truth 原版框图）
        var border = new ColorRect { Color = new Color(0.9f, 0.9f, 0.9f), Position = new Vector2(174, 8), Size = new Vector2(74, 66) };
        var panel = new ColorRect { Color = new Color(0.08f, 0.08f, 0.25f), Position = new Vector2(176, 10), Size = new Vector2(70, 62) };
        _view.AddChild(border);
        _view.AddChild(panel);

        for (int i = 0; i < Items.Length; i++)
        {
            var c = i == _index ? new Color(1, 1, 0.3f) : new Color(0.85f, 0.85f, 0.85f);
            RomFont.DrawText(_view, (i == _index ? ">" : " ") + Items[i], 180, 14 + i * 13, 1f, c, RomData.CharToIdx);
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
        RomFont.DrawText(_view, "隊伍狀態", 14, y, 1f, new Color(1f, 0.85f, 0.3f), RomData.CharToIdx);
        y += 15;
        if (_officers is JsonElement off && off.ValueKind == JsonValueKind.Object)
        {
            foreach (var o in off.EnumerateObject())
            {
                var v = o.Value;
                string line = o.Name + " 兵力" + v.GetProperty("hp").GetInt32()
                            + " 武力" + v.GetProperty("atk").GetInt32()
                            + " 防禦" + v.GetProperty("def").GetInt32();
                RomFont.DrawText(_view, line, 14, y, 1f, new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 226f);
                y += 13;
            }
        }
        RomFont.DrawText(_view, "確認返回", 14, y + 6, 1f, new Color(0.6f, 0.6f, 0.7f), RomData.CharToIdx);
    }
}
