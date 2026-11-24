using System;
using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 地图编辑器（G4·逐格瓦片+POI 双模式）：左网格渲染+右调色板/元信息。
/// 模式：P 切换「瓦片/POI」。
/// 瓦片模式：方向键移动·Z 铺设·X 擦除·E 放出口·N 新建空白图·C/V 翻页·S 保存·Esc 离开。
/// POI 模式（P 切入）：方向键移动·Z 放置所选 POI（NPC/宝箱/固定战/告示·一格一 POI·须可走格）·
/// X 删除该格 POI·C/V 翻页·S 保存（含 POI 校验）·P/Esc 回瓦片模式。
/// 纯域逻辑 Systems/MapEditOps+MapPoiOps（selftest 覆盖）。
/// </summary>
public partial class MapEditorUi : Control
{
    private readonly Main _main;
    private readonly UiLayer _layer;
    private readonly Tstd.Core.MapDef _map;
    private readonly Action _onDone;
    private readonly MapGridLive _grid;
    private readonly List<Label> _rows = new();
    private readonly Label _meta;
    private readonly Label _msg;
    private int _cx, _cy;
    private int _pal;
    private int _mode;   // 0 瓦片 1 POI 2 遭遇
    private bool _draft;  // true=原版图底稿（未入清单·保存时另存为生成图）
    private bool _lPrev, _r2Prev, _uPrev, _dPrev, _xPrev, _ePrev, _cPrev, _vPrev, _nPrev, _sPrev, _pPrev, _tabPrev;

    public MapEditorUi(Main main, UiLayer layer, Tstd.Core.MapDef map, Action onDone)
    {
        _main = main; _layer = layer; _map = map; _onDone = onDone;
        _draft = !main.Gen.Maps.Contains(map);   // 底稿判定：不在生成清单=原版图仿绘稿
        Position = Vector2.Zero;
        Size = new Vector2(960, 720);
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 704), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("地图编辑器 · " + map.Id + (_draft ? "（底稿仿绘·保存即另存为）" : "（" + (map.IsWorld ? "世界图" : "秘境/城镇") + "）"), 20, new Vector2(24, 18), UiKit.Accent));
        AddChild(UiKit.Label("方向键移动 Z操作 X删除 E出口 N新建 P切模式(瓦片/POI/遭遇) C/V翻页 Tab精修POI S保存 Esc离开", 13, new Vector2(24, 50), UiKit.TextDim));

        // 左：网格（500×540 区）
        AddChild(UiKit.Panel(new Vector2(24, 86), new Vector2(508, 548), UiKit.PanelBg));
        _grid = new MapGridLive(() => _map, () => (_cx, _cy), 496f, 536f);
        _grid.Position = new Vector2(30, 92);
        AddChild(_grid);

        // 右：调色板（随模式切换）+元信息
        AddChild(UiKit.Panel(new Vector2(548, 86), new Vector2(388, 400), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(548, 86), new Vector2(388, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("调色板（C/V 翻页）", 16, new Vector2(566, 96), UiKit.Accent));
        for (int i = 0; i < 24; i++)
        {
            var l = UiKit.Label("", 15, new Vector2(566, 128 + i * 24));
            _rows.Add(l);
            AddChild(l);
        }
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
        _pal = Math.Clamp(_pal, 0, RowCount() - 1);
    }

    private int RowCount() => _mode == 1 ? MapPoiOps.PoiPalette.Length : _mode == 2 ? MapEncounterOps.WalkableChars(_map).Count : MapEditOps.PaletteFor(_map.IsWorld).Length;

    private void RefreshAll()
    {
        var tiles = MapEditOps.PaletteFor(_map.IsWorld);
        var pois = MapPoiOps.PoiPalette;
        var encChars = MapEncounterOps.WalkableChars(_map);
        for (int i = 0; i < _rows.Count; i++)
        {
            if (i < RowCount())
            {
                bool sel = i == _pal;
                if (_mode == 1) _rows[i].Text = (sel ? "▶ " : "　") + pois[i].Label + "（" + pois[i].Hint + "）";
                else if (_mode == 2) _rows[i].Text = (sel ? "▶ " : "　") + "'" + encChars[i] + "'" + (MapEncounterOps.Of(_map, encChars[i]) != null ? " ★已配遭遇" : " 未配置");
                else _rows[i].Text = (sel ? "▶ " : "　") + "'" + tiles[i].Ch + "' " + tiles[i].Label;
                _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                _rows[i].Visible = true;
            }
            else _rows[i].Visible = false;
        }
        string poiHere = MapPoiOps.PoiAt(_map, _cx, _cy)?.ToString() ?? "无";
        string modeName = _mode == 1 ? "【POI 模式】P 下一模式" : _mode == 2 ? "【遭遇模式】P 下一模式" : "【瓦片模式】P 下一模式";
        _meta.Text = modeName + "\n"
            + "图名：" + _map.Name + "  尺寸：" + _map.W + "×" + _map.H + "\n"
            + "出口 " + _map.Exits.Count + " 处 · POI " + MapPoiOps.Count(_map) + " 处（本格：" + poiHere + "）· 遭遇区 " + MapEncounterOps.Count(_map) + " 组\n"
            + "光标：(" + _cx + "," + _cy + ") 当前格 '" + MapEditOps.At(_map, _cx, _cy) + "'\n"
            + (_draft ? "底稿仿绘：S 保存=另存为生成图（原版图不动）" : _mode == 1 ? "Z 放置（须可走格·一格一 POI）·X 删本格 POI" : _mode == 2 ? "Z 配/改本格字符遭遇 · X 移除该字符遭遇" : "Z 铺瓦 · X 擦除 · E 放出口 · N 新建空白图");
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

        if (KeyEdge(Key.Left, ref _lPrev)) { _cx = Math.Clamp(_cx - 1, 0, _map.W - 1); RefreshAll(); }
        else if (KeyEdge(Key.Right, ref _r2Prev)) { _cx = Math.Clamp(_cx + 1, 0, _map.W - 1); RefreshAll(); }
        else if (KeyEdge(Key.Up, ref _uPrev)) { _cy = Math.Clamp(_cy - 1, 0, _map.H - 1); RefreshAll(); }
        else if (KeyEdge(Key.Down, ref _dPrev)) { _cy = Math.Clamp(_cy + 1, 0, _map.H - 1); RefreshAll(); }
        else if (KeyEdge(Key.P, ref _pPrev)) { _mode = (_mode + 1) % 3; _pal = 0; ClampCursor(); RefreshAll(); }
        else if (KeyEdge(Key.C, ref _cPrev)) { _pal = (_pal - 1 + RowCount()) % RowCount(); RefreshAll(); }
        else if (KeyEdge(Key.Tab, ref _tabPrev))   // Tab=精修本格 POI（POI 模式）
        {
            if (_mode != 1) { _msg.Text = "请先按 P 切到 POI 模式"; RefreshAll(); return; }
            var det = MapPoiDetailOps.Get(_map, _main.Db, _cx, _cy);
            if (det == null) { _msg.Text = "本格无 POI（先用 Z 放置）"; RefreshAll(); return; }
            _main.Ui.Push(new PoiEditUi(_layer, det.Value, () => RefreshAll()));
            _msg.Text = "已开 POI 精修面板";
            RefreshAll();
        }
        else if (KeyEdge(Key.V, ref _vPrev)) { _pal = (_pal + 1) % RowCount(); RefreshAll(); }
        else if (GameInput.JustPressed(GAct.Confirm))   // Z=放置
        {
            if (_mode == 1)
            {
                var kind = MapPoiOps.PoiPalette[_pal].Kind;
                string? desc = MapPoiOps.Place(_map, _main.Db, kind, _cx, _cy, out var fail);
                _msg.Text = desc != null ? "已放置 " + desc : "放置失败：" + fail;
            }
            else if (_mode == 2)
            {
                char curCh = MapEditOps.At(_map, _cx, _cy);
                if (!Tstd.Core.Data.Walkable(_map, curCh)) { _msg.Text = "遭遇只能配在可走字符上（当前 '" + curCh + "'）"; RefreshAll(); return; }
                _main.Ui.Push(new EncounterEditUi(_layer, _map, curCh, () => RefreshAll()));
                _msg.Text = "已开遭遇区精修（字符 '" + curCh + "'）";
            }
            else
            {
                char c = MapEditOps.PaletteFor(_map.IsWorld)[_pal].Ch;
                _msg.Text = MapEditOps.Set(_map, _cx, _cy, c) ? "已铺 '" + c + "'" : "铺设失败（非法字符/越界）";
            }
            RefreshAll();
        }
        else if (KeyEdge(Key.X, ref _xPrev))   // 删除
        {
            if (_mode == 1)
            {
                int n = MapPoiOps.ClearAt(_map, _cx, _cy);
                _msg.Text = n > 0 ? "已删除本格 POI（" + n + " 条）" : "本格无 POI";
            }
            else if (_mode == 2)
            {
                char curCh2 = MapEditOps.At(_map, _cx, _cy);
                _msg.Text = MapEncounterOps.RemoveChar(_map, curCh2) ? "已移除字符 '" + curCh2 + "' 的遭遇" : "该字符未配遭遇";
            }
            else
            {
                MapEditOps.Set(_map, _cx, _cy, MapEditOps.DefaultTile(_map.IsWorld));
                _msg.Text = "已擦除为默认底格";
            }
            RefreshAll();
        }
        else if (_mode == 0 && KeyEdge(Key.E, ref _ePrev))   // 出口（瓦片模式）
        {
            _msg.Text = MapEditOps.PlaceExit(_map, _main.Db, _cx, _cy) ? "出口已放置（回落 world1 中心可走格）" : "出口放置失败（光标格不可走或 world1 缺失）";
            RefreshAll();
        }
        else if (_mode == 0 && KeyEdge(Key.N, ref _nPrev)) { NewBlank(); }
        else if (KeyEdge(Key.S, ref _sPrev)) { Save(); }
        else if (GameInput.JustPressed(GAct.Cancel)) { if (_mode > 0) { _mode = 0; _pal = 0; ClampCursor(); RefreshAll(); } else { _layer.Pop(); _onDone(); } }
    }

    private void NewBlank()
    {
        string id = _main.Gen.NextFreeMapId();
        var m = MapEditOps.NewBlank(id, _map.Name.Length > 0 ? _map.Name : "新图", _map.W, _map.H, _map.IsWorld);
        _main.Gen.Maps.Add(m);
        _layer.Pop();
        _main.Ui.Push(new MapEditorUi(_main, _layer, m, _onDone));
        GameLog.Log("[MAPEDIT] 新建空白图 " + id);
    }

    private void Save()
    {
        string err = MapEditOps.Validate(_map);
        if (err.Length == 0) err = MapPoiOps.Validate(_map);
        if (err.Length == 0) err = MapEncounterOps.Validate(_map);
        if (err.Length > 0) { _msg.Text = "校验未过：" + err; RefreshAll(); return; }
        if (_draft)
        {
            // 底稿另存为：新 Id + 去重名 + 入清单（原版图零改动·JSON 深拷贝已在打开时完成）
            _map.Id = _main.Gen.NextFreeMapId();
            string baseName = _map.Name + "·仿";
            string nm = baseName;
            int k = 2;
            var taken = new HashSet<string>();
            foreach (var w in _main.Db.Maps.Values) if (w.Name.Length > 0) taken.Add(w.Name);
            foreach (var w in _main.Gen.Maps) if (w.Name.Length > 0) taken.Add(w.Name);
            while (taken.Contains(nm)) { nm = baseName + k; k++; }
            _map.Name = nm;
            _main.Gen.Maps.Add(_map);
            _draft = false;
            GameLog.Log("[MAPEDIT] 底稿另存为 " + _map.Id + " " + _map.Name);
        }
        string warn = MapEditOps.ConnectivityWarning(_map);
        bool ok = _main.Gen.SaveAll("user://gen");
        if (ok)
        {
            _main.Gen.MergeToData(_main.Db);
            foreach (var l in GenRuntime.InjectRealmEntries(_main.Db, _main.Gen)) GameLog.Log("[MAPEDIT] " + l);
        }
        _msg.Text = (ok ? "已保存（user://gen·合并查表+入口注入）" : "保存失败：user://gen 不可写") + (warn.Length > 0 ? "｜警告：" + warn : "");
        GameLog.Log("[MAPEDIT] " + _msg.Text);
        RefreshAll();
    }
}
