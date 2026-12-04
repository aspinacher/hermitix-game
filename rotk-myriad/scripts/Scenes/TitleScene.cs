using Godot;
using Wanxiang.Core;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 标题画面（FC 原作实证，boot2/menu1）：黑底 + logo（绿/黄交替呼吸）+ 旋转宝剑装饰（CL-48）
/// +「PUSH START BUTTON」闪烁 +「豪华中文版」/「1994」。副题「三国外传」2026-12-02 用户裁定多余移除。
/// CL-47：logo 版式三方案开关（参数外置 rules.json title.layout；用户参数 --title-scheme=1..3 可覆盖，
/// 供截图对比，用户裁定后瘦身为单一方案）：
///   1=两行式：主名「三国演义」上行呼吸 +「万象书」下行静态；
///   2=错落同行：「·万象书」降位缩小、随主名同相呼吸；
///   3=分色同行：「·万象书」同行同位、固定橙金（NES $27）不随呼吸。
/// CL-48→CL-51：原毛笔笔触横线（title.brush）改为**横置宝剑**（title.sword，CL-49 经用户两轮反馈定稿为
/// 36×240 中式长剑贴图横置——细长直身/中央剑脊/椭圆扁镡/缠绳长茎/圆盘剑首，静止位姿=水平剑锋朝左、
/// 剑柄居右，替代原横线槽位；CL-51 旋转方式改为绕自身中心的有限幅度往复摆动——保持横线位姿、位置不动）。
/// logo 文字走字体渲染，非自绘素材。原作无主菜单：按 START 直接进入登记记录 → 记录码环节。
/// 布局基准=Rules.ViewportW×H（CL-30）。
/// </summary>
public partial class TitleScene : Node2D
{
    // 原作实拍：logo 绿(帧0030)/黄(帧0060) 交替呼吸；PUSH START 约 1Hz 闪烁（CL-30：周期走 rules.title）
    private float _t;

    // 主名描边偏移（四向，同原版式）
    private static readonly Vector2[] Stroke = { new(-6, 0), new(6, 0), new(0, -6), new(0, 6) };

    public override void _Draw()
    {
        var font = FontService.Resolve();
        DrawRect(new Rect2(0, 0, Rules.ViewportW, Rules.ViewportH), Pal.Black, true);

        var lay = Rules.TitleLayout;
        int scheme = Main.I.TitleScheme.HasValue ? Main.I.TitleScheme.Value : lay.Scheme;
        string main = T2.T("title.logoMain");
        string sepSub = T2.T("title.logoSep") + T2.T("title.logoSub");
        string sub = T2.T("title.logoSub");

        bool greenPhase = Mathf.FloorToInt(_t / Rules.LogoCycle) % 2 == 0;
        var ink = greenPhase ? Pal.Nes(0x2A) : Pal.Nes(0x28);          // 绿 / 黄 两色交替
        var edge = greenPhase ? Pal.Nes(0x1A) : Pal.Nes(0x16);

        // 段清单：先全部描边、后全部填充（两遍遍历，避免段间描边互相覆盖填充）
        var strokes = new System.Collections.Generic.List<(Vector2 pos, string text, int size, Color ink)>();
        var fills = new System.Collections.Generic.List<(Vector2 pos, string text, int size, Color ink)>();
        int swordTop;

        if (scheme == 1)
        {
            var s1 = lay.S1;
            var mSz = font.GetStringSize(main, HorizontalAlignment.Left, -1, s1.MainSize);
            var sSz = font.GetStringSize(sub, HorizontalAlignment.Left, -1, s1.SubSize);
            var mPos = new Vector2((Rules.ViewportW - mSz.X) / 2f, s1.MainBaseline);
            var sPos = new Vector2((Rules.ViewportW - sSz.X) / 2f, s1.SubBaseline);
            strokes.Add((mPos, main, s1.MainSize, edge));
            fills.Add((mPos, main, s1.MainSize, ink));
            fills.Add((sPos, sub, s1.SubSize, Pal.Nes(s1.SubInk)));   // 副行静态（NES 色码外置）
            swordTop = s1.SwordTop;
        }
        else
        {
            var seg = scheme == 2 ? lay.S2 : lay.S3;
            var aSz = font.GetStringSize(main, HorizontalAlignment.Left, -1, seg.SegASize);
            var bSz = font.GetStringSize(sepSub, HorizontalAlignment.Left, -1, seg.SegBSize);
            float x0 = (Rules.ViewportW - (aSz.X + bSz.X)) / 2f;
            var aPos = new Vector2(x0, seg.SegABaseline);
            var bPos = new Vector2(x0 + aSz.X, seg.SegABaseline + seg.SegBDrop);
            // 副组固定色（方案3）用黑描边；跟随呼吸（方案2）用主题描边
            var bEdge = seg.SubInk.HasValue ? Pal.Black : edge;
            strokes.Add((aPos, main, seg.SegASize, edge));
            strokes.Add((bPos, sepSub, seg.SegBSize, bEdge));
            fills.Add((aPos, main, seg.SegASize, ink));
            fills.Add((bPos, sepSub, seg.SegBSize, seg.SubInk.HasValue ? Pal.Nes(seg.SubInk.Value) : ink));
            swordTop = seg.SwordTop;
        }

        foreach (var s in strokes)
            foreach (var off in Stroke)
                DrawString(font, s.pos + off, s.text, HorizontalAlignment.Left, -1, s.size, s.ink);
        foreach (var f in fills)
            DrawString(font, f.pos, f.text, HorizontalAlignment.Left, -1, f.size, f.ink);

        // ===== 旋转宝剑（CL-49 定稿中式长剑，横置替代原笔触横线；manifest key=title.sword，缺失记 Assets.Missing 不代码自绘）=====
        var swordTex = Assets.Texture(Assets.Path("title.sword"));
        if (swordTex != null)
        {
            // 贴图 36:240（中式长剑）→ 横置：局部矩形=（粗×长），经 -90° 旋转后长轴落屏幕 X 轴（水平）、粗细落 Y 轴
            // 剑柄（剑首）居右（-90°：贴图底朝向 +x）、剑锋朝左；粗细=长×宽高比 36/240
            float thick = lay.Sword.Length * swordTex.GetWidth() / (float)swordTex.GetHeight();
            var center = new Vector2(Rules.ViewportW * 0.5f, swordTop);
            // CL-42-R4（用户指令「横着不动 然后剑旋转」+「以剑身为轴心的原地旋转」，替代 CL-51 往复摆动）：
            // 相位机 = holdSec 横置静止（姿态恒 -90°=水平，剑锋朝左/剑柄居右，位置不动）
            //        + spinSec **绕剑身纵轴滚转**（不是平面翻转）：姿态角恒 -90° 不动，贴图 X（厚度向）按
            //          |cos(2π·进度)| 收缩——满厚度→侧锋一线→满厚度（背面）→侧锋→满厚度，一周两次侧锋，
            //          即剑身原地横向滚动、位置与朝向始终不变。
            float period = lay.Sword.HoldSec + lay.Sword.SpinSec;
            float ph = _t % period;
            float angle = -Mathf.Pi * 0.5f;
            float sx = 1f;
            if (ph >= lay.Sword.HoldSec)
            {
                float th = (ph - lay.Sword.HoldSec) / lay.Sword.SpinSec;      // 0..1 = 一周
                sx = 0.08f + 0.92f * Mathf.Abs(Mathf.Cos(Mathf.Tau * th));     // 厚度余弦收缩（保 8% 不灭）
            }
            DrawSetTransform(center, angle, new Vector2(sx, 1f));
            DrawTextureRect(swordTex, new Rect2(new Vector2(-thick * 0.5f, -lay.Sword.Length * 0.5f),
                                                 new Vector2(thick, lay.Sword.Length)), false);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);   // 复位，后续 PUSH/版本行不受变换影响
        }

        // ===== PUSH START BUTTON（闪烁）=====
        if (Mathf.FloorToInt(_t / Rules.PushCycle) % 2 == 0)
        {
            string push = T2.T("title.push");
            var pushSz = font.GetStringSize(push, HorizontalAlignment.Left, -1, 34);
            DrawString(font, new Vector2((Rules.ViewportW - pushSz.X) / 2f, 640), push,
                HorizontalAlignment.Left, -1, 34, Pal.White);
        }

        // ===== 版本行「豪华中文版」+「1994」=====
        string ver = T2.T("title.ver");
        var verSz = font.GetStringSize(ver, HorizontalAlignment.Left, -1, 26);
        DrawString(font, new Vector2((Rules.ViewportW - verSz.X) / 2f, 800), ver, HorizontalAlignment.Left, -1, 26, Pal.TextDim);
        string year = T2.T("title.year");
        var yearSz = font.GetStringSize(year, HorizontalAlignment.Left, -1, 26);
        DrawString(font, new Vector2((Rules.ViewportW - yearSz.X) / 2f, 842), year, HorizontalAlignment.Left, -1, 26, Pal.TextDim);
    }

    /// CL-42-R4：shot 验收相位覆盖（>0=把动画时钟冻结到该秒）——宝剑「横置静止→旋转」相位机分帧验证用。</summary>
    public float ShotTime = -1f;

    public override void _Process(double delta)
    {
        // CL-45/47：shot 验收模式冻结时间相位（呼吸/blink 确定化），保证跨运行截图逐像素可复现
        _t += Main.I.ShotMode ? 0f : (float)delta;
        if (Main.I.ShotMode && ShotTime >= 0f) _t = ShotTime;   // CL-42-R4：冻结到指定相位
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) return;
        // 原作：标题画面按 START 即进入记录码环节（无主菜单）；本作 START 角色映射 GAct.Menu，A 键兼容
        if (Input.JustPressed(GAct.Confirm) || Input.JustPressed(GAct.Menu)) Main.I.ShowRecordCode();
    }
}