using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;

namespace Tstd.Scenes;

/// FC 原版复刻战斗渲染层（docs/13 §7.1）：战场背景三型 + 敌人大立绘 + 我方横排小兵 + FC 标题窗口 + 日志窗口
public partial class FcBattle : Node2D
{
    private BattleSpec _spec = null!;
    private IReadOnlyList<GeneralState> _enemies = null!;
    private IReadOnlyList<GeneralState> _players = null!;
    private int _cursor;

    public void Setup(BattleSpec spec, IReadOnlyList<GeneralState> enemies, IReadOnlyList<GeneralState> players)
    {
        _spec = spec;
        _enemies = enemies;
        _players = players;
    }

    public void SetCursor(int idx) => _cursor = idx;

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
            float px = 560 + (i % 2) * 190f;
            float py = 60 + (i / 2) * 210f;
            float s = 3.2f;                       // 像素单位缩放（64x72 -> 205x230）
            bool dead = e.Hp <= 0;
            FcPortrait.Draw(this, new Vector2(px, py), s, e.Id, dead);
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

        // ===== 底部日志 FC 窗口（文字由 BattleScene 的 Label 绘制，保持打字机）=====
        FcWindow.Box(this, new Rect2(0, 640, 960, 80));
    }
}
