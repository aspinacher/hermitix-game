using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// <summary>
/// 捏脸渲染器预览宫格（FaceGen 验收·未来捏脸 UI 复用）：N 张 FaceParam 网格布阵+名字标注。
/// 落位规范：Files/位置规范 §1.3 场景渲染节点。设计基准：docs/05-方案/捏脸系统设计方案.md v1.0。
/// 用法：Main ShotFlow「facegen」分支 AddChild(new FaceGenPreview().Add(param, label))。
/// </summary>
public partial class FaceGenPreview : Node2D
{
    public List<(FaceParam p, string label)> Items { get; } = new();

    private const float Cell = 300f;    // 960×720 视口内 3×2 宫格
    private const float U = 2.4f;       // FaceGen.Grid=120 逻辑格 → 288px（屏上像素/逻辑格）

    public FaceGenPreview Add(FaceParam p, string label)
    {
        Items.Add((p.Clamp(), label));
        return this;
    }

    public override void _Draw()
    {
        const int cols = 3;
        int n = Items.Count;
        if (n == 0) return;
        int rows = (n + cols - 1) / cols;
        float ox = (960f - cols * Cell) / 2f, oy = (720f - rows * Cell) / 2f;
        for (int i = 0; i < n; i++)
        {
            float cx = ox + (i % cols) * Cell, cy = oy + (i / cols) * Cell;
            // 底板（NES 深底+灰框）
            DrawRect(new Rect2(cx + 4, cy + 4, Cell - 8, Cell - 8), NesPal.FaceBg, true);
            DrawRect(new Rect2(cx + 4, cy + 4, Cell - 8, Cell - 8), NesPal.C00, false, 1.5f);
            // 120 逻辑格（120×2.4=288 ≤ Cell-8；下留标注位）
            FaceGen.Draw(this, new Vector2(cx + (Cell - 288f) / 2f, cy + 8), U, Items[i].p);
            // 名字标注（白字居中于格底）
            string lb = Items[i].label;
            float lw = lb.Length * 16f;
            DrawString(Main.I.CnFont, new Vector2(cx + (Cell - lw) / 2f, cy + Cell - 16), lb, HorizontalAlignment.Left, -1f, 16, NesPal.C20);
        }
    }
}
