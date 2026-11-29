using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// <summary>
/// 单脸实时预览节点（F3 捏颜台左侧预览）：持 FaceParam 引用，_Draw 内调 FaceGen.Draw（R-DRAW-2：画布命令只允许在 _Draw 内）。
/// 参数变更后调用方 QueueRedraw 即可重绘。尺寸=Size（默认 420×420，u=Size.X/120×? 自动）。
/// </summary>
public partial class FaceGenLive : Node2D
{
    private readonly System.Func<FaceParam> _get;
    private readonly float _cell;

    public FaceGenLive(System.Func<FaceParam> get, float cell = 420f)
    {
        _get = get;
        _cell = cell;
    }

    public override void _Draw()
    {
        var p = _get().Clamp();
        float cell = _cell;                       // 预览格边长（屏上像素）
        // 底板（NES 深底+灰框）
        DrawRect(new Rect2(0, 0, cell, cell), NesPal.FaceBg, true);
        DrawRect(new Rect2(0, 0, cell, cell), NesPal.C00, false, 1.5f);
        // 120 逻辑格居中（120×3.4=408 ≤ 420）
        FaceGen.Draw(this, new Vector2((cell - 120f * 3.4f) / 2f, 4), 3.4f, p);
        // 名字标注（格底居中白字）
        string nm = p.Name.Length > 0 ? p.Name : "未命名配方";
        float lw = nm.Length * 16f;
        DrawString(Main.I.CnFont, new Vector2((cell - lw) / 2f, cell - 12), nm, HorizontalAlignment.Left, -1f, 16, NesPal.C20);
    }
}
