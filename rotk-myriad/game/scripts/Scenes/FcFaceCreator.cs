using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Ui;

namespace Tstd.Scenes;

/// <summary>
/// 捏颜台（F3 捏脸 UI）：左实时预览（FaceGenLive）+ 右分页参数（16 维·6 页）。
/// 键位（键盘优先·PC 默认）：↑↓ 选行；←→ 调整（第 0 行页签=翻页）；R 随机配方；Z/Enter 保存配方；X 离开。
/// 纯域逻辑在 Core/FaceParamOps（selftest 覆盖）；配方持久化走 Core/FaceLibrary（user://faces）。
/// 设计基准：docs/05-方案/捏脸系统设计方案.md v1.1 §5 F3。视觉=FC 文本面板链（UiKit.Panel/Label，无自造控件）。
/// </summary>
public partial class FcFaceCreator : Control
{
    private readonly UiLayer _layer;
    private readonly System.Action _onDone;
    private readonly FaceParam _p;
    private readonly FaceGenLive _preview;
    private readonly List<Label> _rows = new();
    private int _page;
    private int _row;
    private bool _rPrev, _enterPrev, _lPrev;

    // 最近一次随机种子（消息回显+可复现）
    private int _lastSeed;

    public FcFaceCreator(UiLayer layer, FaceParam start, System.Action onDone)
    {
        _layer = layer;
        _p = start.Clamp();
        _onDone = onDone;
        Position = Vector2.Zero;
        Size = new Vector2(960, 720);
        // 全屏底+左右分栏面板
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 704), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("捏颜台 · 角色配方", 20, new Vector2(24, 20), UiKit.Accent));
        AddChild(UiKit.Label("←→调整 ↑↓选行 R随机 L载入 Z保存 X离开", 14, new Vector2(24, 52), UiKit.TextDim));

        // 左：实时预览
        _preview = new FaceGenLive(() => _p);
        _preview.Position = new Vector2(24, 88);
        AddChild(_preview);

        // 右：分页参数
        AddChild(UiKit.Panel(new Vector2(470, 88), new Vector2(466, 500), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(470, 88), new Vector2(466, 3), UiKit.PanelBorder));
        for (int i = 0; i < 6; i++)
        {
            var l = UiKit.Label("", 18, new Vector2(496, 108 + i * 40));
            _rows.Add(l);
            AddChild(l);
        }
        AddChild(UiKit.Label("配方入库 user://faces（重启不丢；名家种子可由 R 探索近似）", 13, new Vector2(24, 688), UiKit.TextDim));
        Refresh();
    }

    private void Refresh()
    {
        string[] pageFields = FaceParamOps.Pages[_page];
        int rowCount = pageFields.Length + 1;   // 第 0 行=页签
        if (_row >= rowCount) _row = rowCount - 1;
        _rows[0].Text = (_row == 0 ? "▶ " : "　") + "〈 " + FaceParamOps.PageNames[_page] + " · " + (_page + 1) + "/" + FaceParamOps.Pages.Length + " 〉";
        _rows[0].AddThemeColorOverride("font_color", _row == 0 ? UiKit.Accent : UiKit.TextMain);
        for (int i = 0; i < _rows.Count; i++)
        {
            if (i == 0) continue;
            int fi = i - 1;
            if (fi < pageFields.Length)
            {
                var f = FaceParamOps.FieldOf(pageFields[fi]);
                int v = FaceParamOps.Get(_p, f.Name);
                bool sel = i == _row;
                string tag = f.Kind == FaceParamOps.Kind.Enum ? ("［" + f.Min + "~" + f.Max + "］") : "";
                _rows[i].Text = (sel ? "▶ " : "　") + f.Name + "：" + FaceParamOps.Display(f, v) + tag;
                _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                _rows[i].Visible = true;
            }
            else _rows[i].Visible = false;
        }
        _preview.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        string[] pageFields = FaceParamOps.Pages[_page];
        int rowCount = pageFields.Length + 1;

        if (GameInput.JustPressed(GAct.Up))
        {
            _row = (_row - 1 + rowCount) % rowCount;
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Down))
        {
            _row = (_row + 1) % rowCount;
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Left) || GameInput.JustPressed(GAct.Right))
        {
            int dir = GameInput.JustPressed(GAct.Right) ? 1 : -1;
            if (_row == 0)
            {
                _page = (_page + dir + FaceParamOps.Pages.Length) % FaceParamOps.Pages.Length;
                _row = 0;
            }
            else FaceParamOps.Adjust(_p, pageFields[_row - 1], dir);
            Refresh();
        }
        else if (KeyEdge(Key.R, ref _rPrev))   // 随机配方（键盘快捷键·不在可重绑定动作集）
        {
            _lastSeed = (int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff;
            FaceParamOps.Random(_p, _lastSeed);
            Refresh();
            GameLog.Log("[FACE] 随机配方 seed=" + _lastSeed);
        }
        else if (KeyEdge(Key.L, ref _lPrev))   // 载入配方（名家种子+user://faces 已存配方）
        {
            OpenLoad();
        }
        else if (KeyEdge(Key.Enter, ref _enterPrev) || GameInput.JustPressed(GAct.Confirm))   // 保存配方
        {
            Save();
        }
        else if (GameInput.JustPressed(GAct.Cancel))   // 离开
        {
            _layer.Pop();
            _onDone();
        }
    }

    /// 原始按键边沿检测（Godot 4 C# 无 Input.IsKeyJustPressed；同 Keys.JustPressed 手工边沿模式）
    private static bool KeyEdge(Key k, ref bool prev)
    {
        bool now = Input.IsKeyPressed(k);
        bool edge = now && !prev;
        prev = now;
        return edge;
    }

    private void Save()
    {
        string id = FaceLibrary.Save(_p, _p.Name.Length > 0 ? _p.Name : "配方", "user://faces");
        if (id.Length == 0)
            _layer.ShowMessages(new List<string> { "保存失败：user://faces 不可写。" });
        else
        {
            _p.Id = id;
            _layer.ShowMessages(new List<string> { "配方已存入捏颜台图鉴：" + id + "（user://faces）" });
            GameLog.Log("[FACE] 配方保存 " + id);
        }
        _preview.QueueRedraw();
    }

    /// <summary>载入配方：名家种子（代码内建）+ user://faces 已存配方；分节标题行选中给提示。选中后 CopyFrom 覆盖当前参数并重绘。</summary>
    public void OpenLoad()
    {
        var builtins = Tstd.Core.FaceLibrary.BuiltinIds();
        var saved = Tstd.Core.FaceLibrary.ListIds("user://faces");
        if (builtins.Count == 0 && saved.Count == 0)
        {
            _layer.ShowMessages(new List<string> { "图鉴暂无配方（按 R 随机造一个，或 Z 保存）。" });
            return;
        }
        var items = new List<string> { "—— 名家种子 ——" };
        items.AddRange(builtins);
        items.Add("—— 我的配方 ——");
        items.AddRange(saved);
        _layer.ShowMenu("载入配方 · 捏颜台图鉴", items, i =>
        {
            // 下标 → 配方来源（0=种节标题；1..builtins=名家；builtins+1=用户节标题；其余=已存 Id）
            int bi = builtins.Count;
            if (i == 0 || i == bi + 1)
            {
                _layer.ShowMessages(new List<string> { "这是分组标题，请选下一行的具体配方。" });
                return;
            }
            Tstd.Core.FaceParam? loaded = i < bi + 1
                ? Tstd.Core.FaceParam.Seed(builtins[i - 1])
                : Tstd.Core.FaceLibrary.Load(saved[i - bi - 2], "user://faces");
            if (loaded == null)
            {
                _layer.ShowMessages(new List<string> { "配方读取失败（文件损坏？）。" });
                return;
            }
            _p.CopyFrom(loaded);
            _p.Clamp();
            GameLog.Log("[FACE] 载入配方 " + _p.Id + " " + _p.Name);
            Refresh();
        }, null, new Vector2(300, 120), new Vector2(360, 60 + 30 * items.Count));
    }
}
