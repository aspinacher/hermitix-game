using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;
using Tstd.Scenes;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 万相图鉴·角色（用户 2026-11-24 定调）：卡片/列表双展示·自定义分类筛选·预选名单·导入导出·鼠标+键盘。
/// 视图：V 或点击「视图」按钮切 列表↔卡片（卡片 3×2 分页·C/► 翻页）。
/// 键位：↑↓←→ 选择（卡片网格/列表）·Z/Enter 打开角色工坊（详情）·L 预选加入/移出（★）·
/// T 分类编辑·I 导入·E 导出·X 返回。鼠标：单击选中·双击打开·按钮可点。
/// 数据：Gen.Characters（清单）+ user://faces/<Id> 容貌（无则 Id 派生）+ CharCatalogOps 标签/预选。
/// </summary>
public partial class CharacterCatalogUi : Control
{
    private readonly Main _main;
    private readonly UiLayer _layer;
    private readonly Action _onDone;
    private int _view;            // 0 列表 1 卡片
    private int _page;
    private int _sel;
    private string _filter = "全部";
    private readonly List<GeneralDef> _all = new();
    private List<GeneralDef> _view2 = new();
    private readonly List<Label> _rows = new();       // 列表行（复用）
    private readonly List<Panel> _cards = new();      // 卡片底板
    private readonly List<FaceGenLive> _faces = new();
    private readonly List<Label> _cardTexts = new();
    private readonly Label _title;
    private readonly Label _pageLabel;
    private readonly Label _hint;
    private readonly Control _listBody;
    private readonly Control _cardBody;
    private readonly Label _btnView;
    private readonly Label _btnFilter;
    private const int Cols = 3, CardRows = 2, PerPage = Cols * CardRows;
    private const float CardW = 280f, CardH = 250f;
    private const string ExportDir = "user://exports";   // 导出目录（角色 JSON）
    private const string ImportDir = "user://imports";   // 导入目录（读首个 *.json）

    public CharacterCatalogUi(Main main, UiLayer layer, Action onDone)
    {
        _main = main; _layer = layer; _onDone = onDone;
        Position = Vector2.Zero;
        Size = new Vector2(960, 720);
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 704), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 3), UiKit.PanelBorder));

        _title = UiKit.Label("万相图鉴 · 角色", 20, new Vector2(24, 18), UiKit.Accent);
        AddChild(_title);
        _btnView = UiKit.Label("[视图: 列表]", 16, new Vector2(700, 20), UiKit.TextMain);
        AddChild(_btnView);
        _btnFilter = UiKit.Label("[筛选: 全部]", 16, new Vector2(830, 20), UiKit.TextMain);
        AddChild(_btnFilter);

        _listBody = new Control { Position = new Vector2(24, 86) };
        AddChild(_listBody);
        for (int i = 0; i < 14; i++)
        {
            var l = UiKit.Label("", 18, new Vector2(8, i * 40));
            _rows.Add(l);
            _listBody.AddChild(l);
        }

        _cardBody = new Control { Position = new Vector2(24, 86) };
        AddChild(_cardBody);
        for (int i = 0; i < PerPage; i++)
        {
            float cx = (i % Cols) * (CardW + 12f), cy = (i / Cols) * (CardH + 12f);
            var panel = new Panel { Position = new Vector2(cx, cy), Size = new Vector2(CardW, CardH) };
            _cards.Add(panel);
            _cardBody.AddChild(panel);
            var face = new FaceGenLive(() => FaceFor(i), 140f);
            face.Position = new Vector2(cx + (CardW - 140f) / 2f, cy + 8);
            _faces.Add(face);
            _cardBody.AddChild(face);
            var txt = UiKit.Label("", 14, new Vector2(cx + 10, cy + 158));
            _cardTexts.Add(txt);
            _cardBody.AddChild(txt);
        }
        _cardBody.Visible = false;

        _pageLabel = UiKit.Label("", 16, new Vector2(24, 656), UiKit.TextMain);
        AddChild(_pageLabel);
        _hint = UiKit.Label("Z 打开详情 · L 预选 · T 分类 · I 导入 · E 导出 · V 视图 · X 返回", 14, new Vector2(24, 688), UiKit.TextDim);
        AddChild(_hint);

        Tstd.Systems.CharCatalogOps.Load();
        Reload();
    }

    private FaceParam FaceFor(int cardIndex)
    {
        int gi = _page * PerPage + cardIndex;
        if (gi < 0 || gi >= _view2.Count) return FaceParam.Random(1, "", "");
        var c = _view2[gi];
        var f = Tstd.Core.FaceLibrary.Load(c.Id, "user://faces") ?? Tstd.Core.FaceParam.Random(c.Id.GetHashCode() & 0x7fffffff, c.Id, c.Name);
        Tstd.Core.FaceParamOps.Random(f, c.Id.GetHashCode() & 0x7fffffff);
        return f;
    }

    private void Reload()
    {
        _all.Clear();
        _all.AddRange(_main.Gen.Characters);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        _view2 = Tstd.Systems.CharCatalogOps.Filter(_all, _filter).ToList();
        _page = 0;
        _sel = Math.Clamp(_sel, 0, Math.Max(0, _view2.Count - 1));
        RefreshAll();
    }

    private int PageCount() => _view == 0 ? Math.Max(1, (_view2.Count + 13) / 14) : Math.Max(1, (_view2.Count + PerPage - 1) / PerPage);
    private int PerPageNow() => _view == 0 ? 14 : PerPage;

    private void RefreshAll()
    {
        _title.Text = "万相图鉴 · 角色（" + _view2.Count + "/" + _all.Count + "·预选 " + Tstd.Systems.CharCatalogOps.Shortlist().Count + "）";
        _btnView.Text = "[视图: " + (_view == 0 ? "列表" : "卡片") + "]";
        _btnFilter.Text = "[筛选: " + _filter + "]";
        _listBody.Visible = _view == 0;
        _cardBody.Visible = _view == 1;
        int pp = PerPageNow();
        _page = Math.Clamp(_page, 0, PageCount() - 1);
        int from = _page * pp;
        if (_view == 0)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                int gi = from + i;
                if (gi >= _view2.Count) { _rows[i].Visible = false; continue; }
                var c = _view2[gi];
                bool sel = gi == _sel;
                string tags = string.Join("/", Tstd.Systems.CharCatalogOps.TagsOf(c.Id));
                string star = Tstd.Systems.CharCatalogOps.IsShortlisted(c.Id) ? "★" : "　";
                _rows[i].Text = (sel ? "▶ " : "　") + star + c.Name + (c.Enemy ? "（敌）" : "") + "　武" + c.Str + " 智" + c.Int + " 速" + c.Speed + " 兵" + c.Hp
                    + "　［" + c.Id + "］" + (tags.Length > 0 ? "　#" + tags : "");
                _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                _rows[i].Visible = true;
            }
        }
        else
        {
            for (int i = 0; i < PerPage; i++)
            {
                int gi = from + i;
                bool has = gi < _view2.Count;
                _cards[i].Visible = has;
                _faces[i].Visible = has;
                _cardTexts[i].Visible = has;
                if (!has) continue;
                var c = _view2[gi];
                bool sel = gi == _sel;
                string star = Tstd.Systems.CharCatalogOps.IsShortlisted(c.Id) ? "★" : "";
                _cardTexts[i].Text = star + c.Name + (c.Enemy ? "（敌）" : "") + " ［" + c.Id + "］\n武" + c.Str + " 智" + c.Int + " 速" + c.Speed + " 兵" + c.Hp;
                _cardTexts[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                var sb = new StyleBoxFlat { BgColor = new Color(0.07f, 0.09f, 0.14f), BorderColor = sel ? UiKit.Accent : new Color(0.25f, 0.3f, 0.42f) };
                sb.SetBorderWidthAll(sel ? 3 : 1);
                sb.SetCornerRadiusAll(6);
                _cards[i].AddThemeStyleboxOverride("panel", sb);
                _faces[i].QueueRedraw();
            }
        }
        _pageLabel.Text = "第 " + (_page + 1) + "/" + PageCount() + " 页" + (_filter != "全部" ? "（筛选 #" + _filter + "）" : "") + "　Z 打开 · L 预选 · T 分类 · I 导入 · E 导出";
    }

    /// 图鉴内打开角色工坊（详情·可微调/保存）。
    private void OpenDetail()
    {
        if (_view2.Count == 0) return;
        var c = _view2[_sel];
        int idx = _main.Gen.Characters.IndexOf(c);
        Tstd.Ui.GenWorkshopUi.OpenCharacterStudio(_main, idx, 0, () => RefreshAll());
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_layer.Top != this) return;   // 顶层弹窗（分类编辑）打开时·本面板不再处理鼠标
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            var p2 = mb.Position;
            // 顶栏按钮
            if (p2.Y < 48)
            {
                if (p2.X > 690 && p2.X < 800) { _view = 1 - _view; _page = 0; RefreshAll(); return; }
                if (p2.X >= 800)
                {
                    var tags = Tstd.Systems.CharCatalogOps.AllTags();
                    var opts = new List<string> { "全部" };
                    opts.AddRange(tags);
                    _layer.ShowMenu("筛选分类", opts, i2 => { _filter = opts[i2]; ApplyFilter(); }, () => { }, pos: new Vector2(560, 120));
                    return;
                }
            }
            // 列表/卡片点选
            int hit = -1;
            if (_view == 0 && p2.Y >= 86 && p2.Y < 86 + 14 * 40) hit = _page * 14 + (int)((p2.Y - 86) / 40);
            if (_view == 1 && p2.Y >= 86 && p2.Y < 86 + CardRows * (CardH + 12))
            {
                int col = (int)((p2.X - 24) / (CardW + 12));
                int row = (int)((p2.Y - 86) / (CardH + 12));
                if (col >= 0 && col < Cols && row >= 0 && row < CardRows) hit = _page * PerPage + row * Cols + col;
            }
            if (hit >= 0 && hit < _view2.Count)
            {
                if (hit == _sel && mb.DoubleClick) { OpenDetail(); return; }
                _sel = hit;
                RefreshAll();
            }
        }
    }

    public override void _Process(double delta)
    {
        // 原始键沿检测：Keys.JustPressed 走全局沿缓存·各键须每帧独立采样（塞进 else-if 链会漏刷新·导致边沿丢失/残留）。
        // 即便本面板非栈顶也采样·避免弹窗开合期间沿缓存过期（否则弹窗关闭瞬间残留按键会被误判为"刚按下"）。
        bool kV = Keys.JustPressed(Key.V);
        bool kL = Keys.JustPressed(Key.L);
        bool kT = Keys.JustPressed(Key.T);
        bool kI = Keys.JustPressed(Key.I);
        bool kE = Keys.JustPressed(Key.E);

        if (_layer.Top != this) return;
        int n = _view2.Count;
        if (n == 0)
        {
            if (GameInput.JustPressed(GAct.Cancel)) { _layer.Pop(); _onDone(); }
            else if (kI) Import();
            return;
        }
        int pp = PerPageNow();
        if (_view == 0)
        {
            if (GameInput.JustPressed(GAct.Up)) { _sel = Math.Clamp(_sel - 1, 0, n - 1); _page = _sel / pp; RefreshAll(); }
            else if (GameInput.JustPressed(GAct.Down)) { _sel = Math.Clamp(_sel + 1, 0, n - 1); _page = _sel / pp; RefreshAll(); }
        }
        else
        {
            if (GameInput.JustPressed(GAct.Left)) { _sel = Math.Clamp(_sel - 1, 0, n - 1); _page = _sel / pp; RefreshAll(); }
            else if (GameInput.JustPressed(GAct.Right)) { _sel = Math.Clamp(_sel + 1, 0, n - 1); _page = _sel / pp; RefreshAll(); }
            else if (GameInput.JustPressed(GAct.Up)) { _sel = Math.Clamp(_sel - Cols, 0, n - 1); _page = _sel / pp; RefreshAll(); }
            else if (GameInput.JustPressed(GAct.Down)) { _sel = Math.Clamp(_sel + Cols, 0, n - 1); _page = _sel / pp; RefreshAll(); }
        }
        if (GameInput.JustPressed(GAct.Menu)) { _page = (_page + 1) % PageCount(); _sel = _page * pp; RefreshAll(); }   // C=翻页
        else if (kV) { _view = 1 - _view; _page = 0; RefreshAll(); }                    // V=切视图
        else if (kL) { Tstd.Systems.CharCatalogOps.ToggleShortlist(_view2[_sel].Id); Tstd.Systems.CharCatalogOps.Save(); RefreshAll(); }
        else if (kT) { OpenTagEditor(); }
        else if (kI) { Import(); }
        else if (kE) { Export(); }
        else if (GameInput.JustPressed(GAct.Confirm)) { OpenDetail(); }
        else if (GameInput.JustPressed(GAct.Cancel)) { _layer.Pop(); _onDone(); }
    }

    private void OpenTagEditor()
    {
        var c = _view2[_sel];
        _layer.Push(new TagEditUi(_layer, c, () => { Tstd.Systems.CharCatalogOps.Save(); RefreshAll(); }));
    }

    private void Export()
    {
        var c = _view2[_sel];
        string dir = ProjectSettings.GlobalizePath(ExportDir);
        DirAccess.MakeDirRecursiveAbsolute(dir);
        string path = dir + "/" + c.Name + ".json";
        if (Tstd.Systems.CharIoOps.ExportTo(path, new List<GeneralDef> { c }))
            _pageLabel.Text = "已导出 " + c.Name + " → " + ExportDir + "/" + c.Name + ".json";
        else _pageLabel.Text = "导出失败";
    }

    private void Import()
    {
        string dir = ProjectSettings.GlobalizePath(ImportDir);
        DirAccess.MakeDirRecursiveAbsolute(dir);
        string? pick = null;
        foreach (var f in DirAccess.GetFilesAt(dir))
            if (f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) { pick = f; break; }   // GetFilesAt 已按字母序
        if (pick == null) { _pageLabel.Text = "导入失败：" + ImportDir + " 内无 *.json"; return; }
        string path = dir + "/" + pick;
        var log = new List<string>();
        int added = Tstd.Systems.CharIoOps.ImportInto(_main.Gen, _main.Db, path, out log);
        _main.Gen.SaveAll("user://gen");
        Reload();
        _pageLabel.Text = "导入完成：入库 " + added + " 名（" + pick + "·详见日志）";
        foreach (var l in log) GameLog.Log("[IMPORT] " + l);
    }
}
