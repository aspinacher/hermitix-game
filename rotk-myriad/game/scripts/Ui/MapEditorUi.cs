using System;
using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 地图编辑器（G4·用户定调「编辑游戏素材」的地图逐格编辑）：
/// 左=网格渲染（MapGridLive）+右=调色板/元信息/操作。方向键移动光标；
/// Z 铺设所选瓦片 · X 擦除（默认底格）· E 放置回落出口（world1·自动找落点）· N 新建空白图 ·
/// C/V 翻调色板 · S 保存（校验+连通性警告+SaveAll user://gen+合并查表）· Esc 离开。
/// 纯域逻辑在 Systems/MapEditOps（selftest 覆盖）；POI 丰富化（NPC/触发器）另立节点。
/// </summary>
public partial class MapEditorUi : Control
{
    private readonly Main _main;
    private readonly UiLayer _layer;
    private readonly Tstd.Core.MapDef _map;      // 直接编辑 Gen 清单内对象（保存即持久·编辑器只改不增）
    private readonly Action _onDone;
    private readonly MapGridLive _grid;
    private readonly List<Label> _palRows = new();
    private readonly Label _meta;
    private readonly Label _msg;
    private int _cx, _cy;
    private int _pal;
    private bool _sPrev, _enterPrev;

    public MapEditorUi(Main main, UiLayer layer, Tstd.Core.MapDef map, Action onDone)
    {
        _main = main; _layer = layer; _map = map; _onDone = onDone;
        Position = Vector2.Zero;
        Size = new Vector2(960, 720);
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 704), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("地图编辑器 · " + map.Id + "（" + (map.IsWorld ? "世界图" : "秘境/城镇") + "）", 20, new Vector2(24, 18), UiKit.Accent));
        AddChild(UiKit.Label("方向键移动 Z铺设 X擦除 E出口 N新建 C/V翻页 S保存 Esc离开", 14, new Vector2(24, 50), UiKit.TextDim));

        // 左：网格（500×540 区）
        AddChild(UiKit.Panel(new Vector2(24, 86), new Vector2(508, 548), UiKit.PanelBg));
        _grid = new MapGridLive(() => _map, () => (_cx, _cy), 496f, 536f);
        _grid.Position = new Vector2(30, 92);
        AddChild(_grid);

        // 右：调色板（当前图型合法字符）+元信息
        AddChild(UiKit.Panel(new Vector2(548, 86), new Vector2(388, 400), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(548, 86), new Vector2(388, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("调色板（C/V 翻页）", 16, new Vector2(566, 96), UiKit.Accent));
        var pal = MapEditOps.PaletteFor(_map.IsWorld);
        for (int i = 0; i < pal.Length; i++)
        {
            var l = UiKit.Label("", 15, new Vector2(566, 128 + i * 26));
            _palRows.Add(l);
            AddChild(l);
        }
        // 元信息
        AddChild(UiKit.Panel(new Vector2(548, 500), new Vector2(388, 196), UiKit.PanelBg));
        _meta = UiKit.Label("", 15, new Vector2(566, 512), UiKit.TextMain);
        AddChild(_meta);
        _msg = UiKit.Label("", 14, new Vector2(566, 640), UiKit.TextDim);
        AddChild(_msg);
        ClampCursor();
        RefreshAll();
    }

    private void ClampCursor()
    {
        _cx = Math.Clamp(_cx, 0, _map.W - 1);
        _cy = Math.Clamp(_cy, 0, _map.H - 1);
        var pal = MapEditOps.PaletteFor(_map.IsWorld);
        _pal = Math.Clamp(_pal, 0, pal.Length - 1);
    }

    private void RefreshAll()
    {
        var pal = MapEditOps.PaletteFor(_map.IsWorld);
        for (int i = 0; i < _palRows.Count; i++)
        {
            if (i < pal.Length)
            {
                bool sel = i == _pal;
                _palRows[i].Text = (sel ? "▶ " : "　") + "'" + pal[i].Ch + "' " + pal[i].Label;
                _palRows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                _palRows[i].Visible = true;
            }
            else _palRows[i].Visible = false;
        }
        _meta.Text = "图名：" + _map.Name + "（Z 在图名行不可改·用保存前元信息面板）\n"
            + "尺寸：" + _map.W + "×" + _map.H + " 出口 " + _map.Exits.Count + " 处，NPC " + _map.Npcs.Count + " 名\n"
            + "光标：(" + _cx + "," + _cy + ") 当前格 '" + MapEditOps.At(_map, _cx, _cy) + "'\n"
            + "新建图：N（" + _map.W + "×" + _map.H + " 空白·非世界图墙环）";
        _grid.QueueRedraw();
    }

    private static bool KeyEdge(Key k, ref bool prev)
    {
        bool now = Input.IsKeyPressed(k);
        bool edge = now && !prev;
        prev = now;
        return edge;
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        var pal = MapEditOps.PaletteFor(_map.IsWorld);

        if (KeyEdge(Key.Left, ref _lPrev)) { _cx = Math.Clamp(_cx - 1, 0, _map.W - 1); RefreshAll(); }
        else if (KeyEdge(Key.Right, ref _r2Prev)) { _cx = Math.Clamp(_cx + 1, 0, _map.W - 1); RefreshAll(); }
        else if (KeyEdge(Key.Up, ref _uPrev)) { _cy = Math.Clamp(_cy - 1, 0, _map.H - 1); RefreshAll(); }
        else if (KeyEdge(Key.Down, ref _dPrev)) { _cy = Math.Clamp(_cy + 1, 0, _map.H - 1); RefreshAll(); }
        else if (GameInput.JustPressed(GAct.Confirm))   // Z=铺设
        {
            char c = pal[_pal].Ch;
            _msg.Text = MapEditOps.Set(_map, _cx, _cy, c) ? "已铺 '" + c + "'" : "铺设失败（非法字符/越界）";
            RefreshAll();
        }
        else if (KeyEdge(Key.X, ref _xPrev))   // 擦除
        {
            MapEditOps.Set(_map, _cx, _cy, MapEditOps.DefaultTile(_map.IsWorld));
            _msg.Text = "已擦除为默认底格";
            RefreshAll();
        }
        else if (KeyEdge(Key.E, ref _ePrev))   // 放置出口
        {
            _msg.Text = MapEditOps.PlaceExit(_map, _main.Db, _cx, _cy) ? "出口已放置（回落 world1 中心可走格）" : "出口放置失败（光标格不可走或 world1 缺失）";
            RefreshAll();
        }
        else if (KeyEdge(Key.C, ref _cPrev)) { _pal = (_pal - 1 + pal.Length) % pal.Length; RefreshAll(); }
        else if (KeyEdge(Key.V, ref _vPrev)) { _pal = (_pal + 1) % pal.Length; RefreshAll(); }
        else if (KeyEdge(Key.N, ref _nPrev)) { NewBlank(); }
        else if (KeyEdge(Key.S, ref _sPrev)) { Save(); }
        else if (GameInput.JustPressed(GAct.Cancel)) { _layer.Pop(); _onDone(); }
    }

    private void NewBlank()
    {
        string id = _main.Gen.NextFreeMapId();
        var m = MapEditOps.NewBlank(id, _map.Name.Length > 0 ? _map.Name : "新图", _map.W, _map.H, _map.IsWorld);
        _main.Gen.Maps.Add(m);          // 立即入清单（保存即持久·防重复添加）
        _layer.Pop();
        _main.Ui.Push(new MapEditorUi(_main, _layer, m, _onDone));   // 同尺寸空白图续编辑
        GameLog.Log("[MAPEDIT] 新建空白图 " + id);
    }

    private void Save()
    {
        string err = MapEditOps.Validate(_map);
        if (err.Length > 0) { _msg.Text = "校验未过：" + err; RefreshAll(); return; }
        string warn = MapEditOps.ConnectivityWarning(_map);   // 图必已在 Gen.Maps（编辑器只改不增）
        bool ok = _main.Gen.SaveAll("user://gen");
        if (ok)
        {
            _main.Gen.MergeToData(_main.Db);
            foreach (var l in GenRuntime.InjectRealmEntries(_main.Db, _main.Gen)) GameLog.Log("[MAPEDIT] " + l);
        }
        _msg.Text = (ok ? "已保存（user://gen·合并查表" + (ok ? "+入口注入" : "") + "）" : "保存失败：user://gen 不可写") + (warn.Length > 0 ? "｜警告：" + warn : "");
        GameLog.Log("[MAPEDIT] " + _msg.Text);
        RefreshAll();
    }

    private bool _lPrev, _r2Prev, _uPrev, _dPrev, _xPrev, _ePrev, _cPrev, _vPrev, _nPrev;
}
