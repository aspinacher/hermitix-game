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

    /// 解析：局部覆盖 > 全局（FontLibrary.Current()=字体三选一 + ThemeDB 同源）。
    public static Font? Resolve(string scopeId)
    {
        return Overrides.TryGetValue(scopeId, out var f) && f != null ? f : FontLibrary.Current();
    }

    /// 字号缩放（C4 四档 0.8/1.0/1.25/1.5）：FC 自绘层 draw_string 尺寸由调用方乘此系数。
    public static float Scale => Settings.FontScale;

    /// 清空全部覆盖（恢复默认项用）。
    public static void Clear() => Overrides.Clear();
}
