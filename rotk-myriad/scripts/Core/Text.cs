using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Wanxiang.Core;

/// <summary>
/// 字体服务：全局唯一中文字体（Q 版风格）。优先 manifest 登记的自带字型 fonts/cjk.ttf（key=font.cjk），
/// 缺失回落系统 CJK 字体（微软雅黑 / Noto Sans CJK），保证任何机器可渲染。
/// CL-24：路径改经 Assets 清单解析，不再硬编码。
/// </summary>
public static class FontService
{
    private static Font? _cached;

    public static Font Resolve()
    {
        if (_cached != null) return _cached;
        string path = Assets.Path("font.cjk");
        if (ResourceLoader.Exists(path))
        {
            var f = ResourceLoader.Load<FontFile>(path);
            if (f != null) { _cached = f; return _cached; }
        }
        var sys = new SystemFont();
        sys.FontNames = new[] { "Microsoft YaHei" };
        _cached = sys;
        return _cached;
    }

    /// <summary>全局字体引用变化侦测（设置内换字体/字号时重绘用）。</summary>
    public static int Version { get; private set; }
    public static void Invalidate() { _cached = null; Version++; }
}

/// <summary>
/// 文本层：界面/对白统一走本表，文案数据经 Assets 清单解析（manifest key=text.zh_cn，可维护配置层）。
/// 缺失键返回【key】占位标记（截图与门禁可见），不写死在业务代码中。
/// </summary>
public static class T2
{
    private static Dictionary<string, string> _zh = new();
    private static readonly HashSet<string> _missing = new();

    public static int MissingCount => _missing.Count;

    /// <summary>全量键枚举（供 --selftest 门禁遍历校验文本表完整性）。</summary>
    public static ICollection<string> Keys => _zh.Keys;

    public static void Init()
    {
        _missing.Clear();
        _zh = new Dictionary<string, string>();
        string path = Assets.Path("text.zh_cn");   // CL-53：res:// 直读（Io 层）
        try
        {
            if (Io.FileExists(path))
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(Io.ReadAllText(path));
                if (dict != null)
                    foreach (var kv in dict)
                        if (!kv.Key.StartsWith("//")) _zh[kv.Key] = kv.Value;
            }
            else GD.PrintErr("[T2] 文本表缺失: " + path);
        }
        catch (System.Exception e) { GD.PrintErr("[T2] 文本表加载失败: " + e.Message); }
    }

    /// <summary>
    /// 文本表命中探测（CL-221）：用于「键或直写文案」并存的数据源。
    /// 命中不污染 _missing（探测不是缺失）；不命中也不记缺失。
    /// </summary>
    public static bool Has(string key) => key != null && _zh.ContainsKey(key);

    public static string T(string key)
    {
        if (_zh.TryGetValue(key, out var v)) return v;
        _missing.Add(key);
        return "【" + key + "】";
    }

    /// <summary>带占位符取值：T("k", a0, a1...) → string.Format。调用面禁止再拼字符串。</summary>
    public static string T(string key, params object[] args)
    {
        string raw = T(key);
        if (args.Length == 0) return raw;
        try { return string.Format(raw, args); }
        catch (FormatException) { return raw; }
    }
}