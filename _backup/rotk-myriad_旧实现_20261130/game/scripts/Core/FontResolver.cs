using System.Collections.Generic;
using Godot;

namespace Tstd.Core;

/// 字体解析器（M1-F3）：场景/窗口级字体覆盖注册表，优先级 局部 > 全局。
/// scope_id 约定："battle"（战斗）/ "dialog"（对话窗）/ "hud"（状态栏）等；
/// 覆盖即生效（Resolve 实时读取），撤销回退全局 FontLibrary.Current()。
public static class FontResolver
{
    private static readonly Dictionary<string, Font> Overrides = new();

    /// 注册/更新 scope 级覆盖（传 null 撤销，回退全局）。
    public static void SetOverride(string scopeId, Font? font)
    {
        if (font == null) Overrides.Remove(scopeId);
        else Overrides[scopeId] = font;
    }

    /// 是否存在 scope 级覆盖。
    public static bool HasOverride(string scopeId) => Overrides.ContainsKey(scopeId);

    /// 解析：局部覆盖 > 全局；全局路径带 FontVariation 缩放变换（C4 四档，单点实现字号缩放，字形+步进同步缩放）。
    public static Font? Resolve(string scopeId)
    {
        if (Overrides.TryGetValue(scopeId, out var f) && f != null) return f;
        var baseFont = FontLibrary.Current();
        if (baseFont == null) return null;
        float s = Settings.FontScale;
        if (_var == null || _varScale != s || !ReferenceEquals(_varBase, baseFont))
        {
            _var = new FontVariation { BaseFont = baseFont };
            _var.VariationTransform = new Transform2D(new Vector2(s, 0), new Vector2(0, s), Vector2.Zero);
            _varScale = s;
            _varBase = baseFont;
        }
        return _var;
    }

    private static FontVariation? _var;      // 全局路径缩放缓存
    private static float _varScale = -1f;
    private static Font? _varBase;

    /// 字号缩放（C4 四档 0.8/1.0/1.25/1.5）：FC 自绘层 draw_string 尺寸由调用方乘此系数。
    public static float Scale => Settings.FontScale;

    /// 清空全部覆盖（恢复默认项用）。
    public static void Clear() => Overrides.Clear();
}
