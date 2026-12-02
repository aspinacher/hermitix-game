using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Wanxiang.Core;

/// <summary>
/// 记录码阶梯网格字表（CL-42）：manifest key=record_code → data/assets/record_code.json。
/// 字表=《千字文》前 86 字（格位总数=∑RowWidths=86；原作网格字符表未取证，屏显数字经用户
/// 裁定为渲染错误，汉字选源偏离已登记 docs/06-变更日志.md）。
/// 行主序展平：Chars[i]=第 i 格；CharAt(row,col)/CharAtFlat(flat) 为渲染与管理层取字入口。
/// RecordFlow 零字表依赖（只存格位索引），本类懒加载自足；错误进 Errors（门禁可见）。
/// </summary>
public static class RecordCodeGrid
{
    /// <summary>字表（行主序展平，下标=格位索引）。</summary>
    public static List<string> Chars { get; private set; } = new();
    public static string Source { get; private set; } = "";
    public static int First { get; private set; }
    public static bool Loaded { get; private set; }
    /// <summary>加载/校验错误（非空即门禁 FAIL：条数/单字/重字/区间）。</summary>
    public static List<string> Errors { get; } = new();

    private static readonly JsonSerializerOptions Opt = new()
    { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };

    /// <summary>显式加载（Main._Ready 调，T2.Init 之后）；幂等。</summary>
    public static void Init()
    {
        if (Loaded) return;
        Loaded = true;
        Errors.Clear();
        Chars = new();
        try
        {
            string path = ProjectSettings.GlobalizePath(Assets.Path("record_code"));
            if (!File.Exists(path)) { Errors.Add("记录码字表缺失: " + path); return; }
            var def = JsonSerializer.Deserialize<RecordCodeDef>(File.ReadAllText(path), Opt);
            if (def == null) { Errors.Add("记录码字表解析失败: " + path); return; }
            Source = def.Source;
            First = def.First;
            foreach (var c in def.Chars)
            {
                if (string.IsNullOrEmpty(c) || c.Length != 1) { Errors.Add($"记录码字表条目须单字: [{c}]"); return; }
                Chars.Add(c);
            }
            int total = 0;
            for (int r = 0; r < RecordFlow.GridRows; r++) total += RecordFlow.RowWidth(r);
            if (Chars.Count != total)
            { Errors.Add($"记录码字表须 {total} 字（阶梯格位总数=∑RowWidths），实得 {Chars.Count}"); return; }
            var seen = new HashSet<string>();
            foreach (var c in Chars)
                if (!seen.Add(c)) { Errors.Add($"记录码字表重字: {c}"); return; }
        }
        catch (System.Exception e) { Errors.Add("记录码字表加载失败: " + e.Message); }
    }

    private static void EnsureLoaded() { if (!Loaded) Init(); }

    /// <summary>(row,col) → 格位汉字（阶梯网格渲染入口）。</summary>
    public static string CharAt(int row, int col) => CharAtFlat(RecordFlow.CellIndex(row, col));

    /// <summary>展平格位索引 → 格位汉字（码位回显入口）；越界返回可见占位【?】（不静默吞错）。</summary>
    public static string CharAtFlat(int flat)
    {
        EnsureLoaded();
        if (flat < 0 || flat >= Chars.Count) return "【?】";
        return Chars[flat];
    }
}

/// <summary>record_code.json 条目（"//" 注释键反序列化默认忽略）。</summary>
public sealed class RecordCodeDef
{
    public List<string> Chars { get; set; } = new();
    public string Source { get; set; } = "";
    public int First { get; set; }
}