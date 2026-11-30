using Godot;
using Tstd.Scenes;

namespace Tstd.Ui;

/// FC 原版复刻面板（ColorRect 子类）：自动绘制 FcWindow 双线边框窗口替代纯色底
public partial class FcPanel : ColorRect
{
    private string _title = "";

    /// 设置标题栏（空=无标题栏）
    public FcPanel SetTitle(string title)
    {
        _title = title;
        QueueRedraw();
        return this;
    }

    public override void _Draw()
    {
        if (Size.X < 12 || Size.Y < 12) return;
        var r = new Rect2(Vector2.Zero, Size);
        if (string.IsNullOrEmpty(_title))
            FcWindow.Box(this, r);
        else
            FcWindow.BoxWithTitle(this, r, _title, Main.I.CnFont);
        // 光标呼吸等动态元素由子类/调用方每帧 QueueRedraw
    }

    public override void _Process(double delta)
    {
        // 仅标题栏/光标需要呼吸时启用（默认静态不重绘）
    }
}
