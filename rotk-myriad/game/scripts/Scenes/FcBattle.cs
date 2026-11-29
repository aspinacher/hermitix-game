using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;

namespace Tstd.Scenes;

/// FC 原版复刻战斗渲染层（docs/13 §7.1）：战场背景三型 + 敌人大立绘 + 我方横排小兵 + FC 标题窗口 + 日志窗口
public partial class FcBattle : Node2D
{
    private BattleSpec _spec = null!;
    private IReadOnlyList<Battler> _enemies = null!;
    private IReadOnlyList<Battler> _players = null!;
    private int _cursor = -1;      // 敌方选靶光标（-1=无：旧默认 0 致开战即敌 0 号常驻 ▼ 假标，第 18 轮修正）
    private int _cursorAlly = -1;  // 友方选靶光标（第 18 轮新增：治疗计策 Lv2 即达/治疗道具必入 targetAlly 态，此前该态无任何视觉反馈）

    /// 出战显示上限（原版口径固定 4；修仙版规则修正器 battleDisplayCap 已随 B1 拆壳回落为常量）。
    private int _displayCap = 4;

    /// 光标可读状态（selftest 断言用；BattleScene.UpdateMarks 经 SetCursor/SetCursorAlly 维护）
    public int Cursor => _cursor;
    public int CursorAlly => _cursorAlly;

    // ===== P2-2 演出状态 =====
    private readonly List<(float v, Vector2 pos, float t, bool crit, bool heal)> _dmgs = new();
    private readonly float[] _flash = new float[12];     // 受击闪白计时（前4敌/后8我）
    private readonly float[] _lunge = new float[12];     // 攻击前冲计时
    private int _frameCount;

    /// 敌方受击弹数字
    public void PopupEnemyDamage(int idx, int v, bool crit, bool heal)
    {
        if (idx < 0 || idx >= 4) return;   // 敌人弹字/闪白只对同屏前 4 个（P2d，idx≥4 时 _flash 会错写我方闪白槽）
        float px = 600 + (idx % 2) * 172f + 77f;
        float py = 46 + (idx / 2) * 186f + 40f;
        _dmgs.Add((v, new Vector2(px, py), 0f, crit, heal));
        _flash[idx] = 0.22f;
    }

    /// 我方受击弹数字（idx 从 0）
    public void PopupPlayerDamage(int idx, int v, bool crit, bool heal)
    {
        if (idx < 0 || idx >= _players.Count) return;
        float px = 60 + idx * 64f + 17f;
        float py = 388f;
        _dmgs.Add((v, new Vector2(px, py), 0f, crit, heal));
        _flash[4 + idx] = 0.22f;
    }

    /// 我方攻击前冲（idx）
    public void Lunge(int idx)
    {
        if (idx >= 0 && idx < _lunge.Length) _lunge[idx] = 0.16f;
    }

    public void Setup(BattleSpec spec, IReadOnlyList<Battler> enemies, IReadOnlyList<Battler> players)
    {
        _spec = spec;
        _enemies = enemies;
        _players = players;
        _displayCap = 4;   // 战斗同屏显示上限（B1 拆壳：原周目规则 battleDisplayCap 回落为固定常量 4，原版口径）
    }

    public void SetCursor(int idx) => _cursor = idx;

    /// 友方选靶光标（idx=-1 清除）
    public void SetCursorAlly(int idx) => _cursorAlly = idx;

    public override void _Process(double delta) => QueueRedraw();   // 每帧重绘（伤害数字/闪白/前冲需要）

    public override void _Draw()
    {
        // ===== 决斗擂台（有限小地图：战斗区+围栏边界+观众席；2026-11-21 路线图 P0-3）=====
        int bgKind = (int)(FcPortrait.Hash(_spec.Name) % 3);   // 稳定哈希：string.GetHashCode() 按进程随机化 → 同战斗每次启动背景三选一结果不稳（P2-7）
        var ground = bgKind switch
        {
            0 => new Color(0.34f, 0.55f, 0.32f),   // 草地
            1 => new Color(0.55f, 0.42f, 0.34f),   // 城墙土
            _ => new Color(0.42f, 0.45f, 0.42f)    // 山道岩
        };
        // 擂台区外（暗色禁区）
        DrawRect(new Rect2(0, 0, 960, 460), new Color(0.07f, 0.08f, 0.11f), true);
        // 战斗区（有限小地图，格线）
        var arena = new Rect2(64, 96, 640, 348);
        DrawRect(arena, ground, true);
        var grid = new Color(1f, 1f, 1f, 0.05f);
        for (float gx = arena.Position.X; gx <= arena.End.X; gx += 64f) DrawRect(new Rect2(gx, arena.Position.Y, 1, arena.Size.Y), grid, true);
        for (float gy = arena.Position.Y; gy <= arena.End.Y; gy += 58f) DrawRect(new Rect2(arena.Position.X, gy, arena.Size.X, 1), grid, true);
        // 围栏边界（木桩：深褐柱+顶部浅沿）
        for (float fx = arena.Position.X; fx <= arena.End.X; fx += 80f)
        {
            DrawRect(new Rect2(fx, arena.Position.Y - 6f, 10f, 12f), new Color(0.36f, 0.24f, 0.13f), true);
            DrawRect(new Rect2(fx, arena.End.Y - 6f, 10f, 12f), new Color(0.36f, 0.24f, 0.13f), true);
        }
        for (float fy = arena.Position.Y; fy <= arena.End.Y; fy += 80f)
        {
            DrawRect(new Rect2(arena.Position.X - 6f, fy, 12f, 10f), new Color(0.36f, 0.24f, 0.13f), true);
            DrawRect(new Rect2(arena.End.X - 6f, fy, 12f, 10f), new Color(0.36f, 0.24f, 0.13f), true);
        }
        // 观众席（上侧一排小人，帧计数跳动鼓掌）
        float cheerBob = (_frameCount / 8 % 2) * 3f;
        for (int ai = 0; ai < 12; ai++)
        {
            float ax = arena.Position.X + 24f + ai * 53f;
            float ay = 44f + (ai % 2 == 0 ? cheerBob : -cheerBob);
            var apal = ai % 3 == 0 ? FcChar.Lord() : (ai % 3 == 1 ? FcChar.Strategist() : FcChar.Civilian());
            FcChar.Draw(this, new Vector2(ax, ay), 20f, 0, ai % 2, apal);
        }
        // 地平线（地面与信息区分界）
        DrawRect(new Rect2(0, 460, 960, 4), new Color(0.1f, 0.1f, 0.13f), true);

        // ===== 敌人大立绘（右侧，最多 _displayCap 个；上限为固定常量 4，原版口径）=====
        for (int i = 0; i < _enemies.Count && i < _displayCap; i++)
        {
            var e = _enemies[i];
            float px = 600 + (i % 2) * 172f;
            float py = 46 + (i / 2) * 186f;
            float s = 2.4f;                       // 像素单位缩放（64x72 → 154x173@2.4；旧注释 205x230 为 3.2 系笔误）
            bool dead = e.Gen.Hp <= 0;
            FcPortrait.Draw(this, new Vector2(px, py), s, e.Gen.Id, dead);
            // 选中光标
            if (i == _cursor)
            {
                float t = (float)Time.GetTicksMsec() / 300f;
                float bob = (t % 1f) * 6f;
                DrawString(Main.I.CnFont, new Vector2(px + 90, py - 14 + bob), "▼",
                    HorizontalAlignment.Center, -1, 20, new Color(1f, 0.85f, 0.3f));
            }
        }

        // ===== 我方横排小兵（左下，FC 式站位）——唯一定位绘制在演出层（前冲/闪白/友方光标同处）；
        // 旧实现在此另有基础位循环，前冲 0.16s 内同帧双画 → 原位残留重影（P3，第 18 轮删冗余）=====

        // ===== 顶部标题 FC 窗口 =====
        FcWindow.Box(this, new Rect2(0, 0, 960, 36));
        DrawString(Main.I.CnFont, new Vector2(12, 9), _spec.Name,
            HorizontalAlignment.Left, -1, 15, new Color(0.95f, 0.95f, 1f));
        DrawString(Main.I.CnFont, new Vector2(948, 9), L.T("fc.battleTag"),
            HorizontalAlignment.Right, -1, 13, new Color(0.55f, 0.65f, 0.9f));

        // ===== P2-2 演出层 =====
        _frameCount++;
        // 1) 我方小兵（唯一定位绘制：前冲偏移+受击闪白+友方选靶光标）
        for (int i = 0; i < _players.Count && i < 7; i++)
        {
            var p = _players[i];
            float lungeX = _lunge[i] > 0f ? 14f : 0f;
            float px = 60 + i * 64f + lungeX;
            float py = 400 - (i % 2) * 8f;
            var pal = i == 0 ? FcChar.Lord() : FcChar.Strategist();
            FcChar.Draw(this, new Vector2(px, py), 34f, 0, 0, pal);
            if (_flash[4 + i] > 0f)
            {
                // 受击闪白：角色区域白块
                DrawRect(new Rect2(px - 2, py - 22, 38, 40), new Color(1f, 1f, 1f, 0.32f), true);
            }
            if (i == _cursorAlly)
            {
                // 友方选靶光标（▼ 置于小兵下方、伤害数字上浮区之外）
                float t = (float)Time.GetTicksMsec() / 300f;
                float bob = (t % 1f) * 6f;
                DrawString(Main.I.CnFont, new Vector2(px + 17, py + 36 + bob), "▼",
                    HorizontalAlignment.Center, -1, 16, new Color(1f, 0.85f, 0.3f));
            }
        }
        // 2) 伤害数字（上浮渐隐）
        for (int di = _dmgs.Count - 1; di >= 0; di--)
        {
            var dp = _dmgs[di];
            float age = dp.t;
            if (age > 0.8f) { _dmgs.RemoveAt(di); continue; }
            float rise = age * 34f;
            float alpha = age < 0.6f ? 1f : 1f - (age - 0.6f) / 0.2f;
            var col = dp.heal ? new Color(0.35f, 1f, 0.45f) : dp.crit ? new Color(1f, 0.82f, 0.25f) : new Color(1f, 0.95f, 0.95f);
            string txt = (dp.heal ? "+" : "") + dp.v.ToString();
            DrawString(Main.I.CnFont, dp.pos - new Vector2(0, rise), txt,
                HorizontalAlignment.Center, -1, dp.crit ? 26 : 20, new Color(col, alpha));
            _dmgs[di] = (dp.v, dp.pos, dp.t + (float)GetProcessDeltaTime(), dp.crit, dp.heal);
        }
        // 3) 计时器衰减
        for (int k = 0; k < _flash.Length; k++) if (_flash[k] > 0f) _flash[k] -= (float)GetProcessDeltaTime();
        for (int k = 0; k < _lunge.Length; k++) if (_lunge[k] > 0f) _lunge[k] -= (float)GetProcessDeltaTime();

        // ===== 底部日志 FC 窗口（文字由 BattleScene 的 Label 绘制，保持打字机）=====
        FcWindow.Box(this, new Rect2(0, 640, 960, 80));
    }
}
