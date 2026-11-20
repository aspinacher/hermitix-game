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
    private int _cursor;

    // ===== P2-2 演出状态 =====
    private readonly List<(float v, Vector2 pos, float t, bool crit, bool heal)> _dmgs = new();
    private readonly float[] _flash = new float[12];     // 受击闪白计时（前4敌/后8我）
    private readonly float[] _lunge = new float[12];     // 攻击前冲计时
    private int _frameCount;

    /// 敌方受击弹数字
    public void PopupEnemyDamage(int idx, int v, bool crit, bool heal)
    {
        if (idx < 0 || idx >= _enemies.Count) return;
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
    }

    public void SetCursor(int idx) => _cursor = idx;

    public override void _Process(double delta) => QueueRedraw();   // 每帧重绘（伤害数字/闪白/前冲需要）

    public override void _Draw()
    {
        // ===== 战场背景（三型按战名 hash 选：草地/城墙/山道）=====
        int bgKind = (int)((uint)_spec.Name.GetHashCode() % 3);
        var bg = bgKind switch
        {
            0 => new Color(0.34f, 0.55f, 0.32f),
            1 => new Color(0.55f, 0.42f, 0.34f),
            _ => new Color(0.42f, 0.45f, 0.42f)
        };
        DrawRect(new Rect2(0, 0, 960, 460), bg, true);
        // 背景装饰条带（远山/城墙/岩壁，弱对比）
        var band = new Color(1f, 1f, 1f, 0.06f);
        for (int i = 0; i < 6; i++)
            DrawRect(new Rect2(0, 40 + i * 26, 960, 6), band, true);
        // 地平线（地面与信息区分界）
        DrawRect(new Rect2(0, 460, 960, 4), new Color(0.1f, 0.1f, 0.13f), true);

        // ===== 敌人大立绘（右侧，最多 4 个）=====
        for (int i = 0; i < _enemies.Count && i < 4; i++)
        {
            var e = _enemies[i];
            float px = 600 + (i % 2) * 172f;
            float py = 46 + (i / 2) * 186f;
            float s = 2.4f;                       // 像素单位缩放（64x72 -> 205x230）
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

        // ===== 我方横排小兵（左下，FC 式站位）=====
        for (int i = 0; i < _players.Count && i < 7; i++)
        {
            var p = _players[i];
            float px = 60 + i * 64f;
            float py = 400 - (i % 2) * 8f;
            var pal = i == 0 ? FcChar.Lord() : FcChar.Strategist();
            FcChar.Draw(this, new Vector2(px, py), 34f, 0, 0, pal);
        }

        // ===== 顶部标题 FC 窗口 =====
        FcWindow.Box(this, new Rect2(0, 0, 960, 36));
        DrawString(Main.I.CnFont, new Vector2(12, 9), _spec.Name,
            HorizontalAlignment.Left, -1, 15, new Color(0.95f, 0.95f, 1f));
        DrawString(Main.I.CnFont, new Vector2(948, 9), "FC·战斗",
            HorizontalAlignment.Right, -1, 13, new Color(0.55f, 0.65f, 0.9f));

        // ===== P2-2 演出层 =====
        _frameCount++;
        // 1) 我方小兵（重绘以便前冲/闪白，先清除旧位置由背景覆盖）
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
