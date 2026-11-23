using System.Collections.Generic;
using System.Text.Json;
using Godot;
using Tstd.Core;

namespace Tstd.Core;

/// <summary>
/// 捏脸配方库（F3·管理系统）：user://faces/*.json 存/读/删/清单 + 名家种子（FaceParam.SeedIds）只读内建。
/// 落位规范：运行时产物一律 user://（res:// 导出后只读→design §7 红线）；res://data/faces 仅未来作者期种子库预留。
/// selftest 用独立基目录（dir 参数可注入），不碰 player 数据。
/// </summary>
public static class FaceLibrary
{
    private const string Dir = "user://faces";

    /// <summary>安全文件名：去路径分隔符/控制符，空则回落 face；超长截断（中文名保留，FileAccess UTF-8 通路无碍）。</summary>
    public static string Sanitize(string name)
    {
        var bad = new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|', '\n', '\r', '\t' };
        var sb = new System.Text.StringBuilder();
        foreach (char ch in name.Trim())
        {
            bool skip = false;
            foreach (var b in bad) if (ch == b) { skip = true; break; }
            if (!skip && !char.IsControl(ch)) sb.Append(ch);
        }
        string s = sb.ToString().Trim();
        if (s.Length == 0) s = "face";
        if (s.Length > 40) s = s.Substring(0, 40);
        return s;
    }

    private static string PathOf(string dir, string id) => dir + "/" + id + ".json";

    /// <summary>保存配方。id 空=用 Sanitize(name) 生成；重名叠加 _2/_3 后缀。返回落盘 Id（失败返回空串）。</summary>
    public static string Save(FaceParam p, string name, string dir = Dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir);
        string id = Sanitize(name);   // 文件名一律取展示名（Id 同步为文件 Id·防种子 Id 残留）
        if (Exists(dir, id))
        {
            int n = 2;
            while (Exists(dir, id + "_" + n)) n++;
            id = id + "_" + n;
        }
        var toSave = new FaceParam(p) { Id = id, Name = name };
        using var f = FileAccess.Open(PathOf(dir, id), FileAccess.ModeFlags.Write);
        if (f == null) return "";
        f.StoreString(toSave.ToJson());
        return id;
    }

    public static bool Exists(string dir, string id) => FileAccess.FileExists(PathOf(dir, id));

    /// <summary>读回配方（不存在/坏 JSON 返回 null）。</summary>
    public static FaceParam? Load(string id, string dir = Dir)
    {
        if (!Exists(dir, id)) return null;
        using var f = FileAccess.Open(PathOf(dir, id), FileAccess.ModeFlags.Read);
        if (f == null) return null;
        return FaceParam.FromJson(f.GetAsText());
    }

    /// <summary>删除配方文件。返回是否删除了至少一个文件。</summary>
    public static bool Delete(string id, string dir = Dir)
    {
        if (!Exists(dir, id)) return false;
        DirAccess.RemoveAbsolute(PathOf(dir, id));
        return !Exists(dir, id);
    }

    /// <summary>清单：user 配方 Id 列表（名称序）。</summary>
    public static List<string> ListIds(string dir = Dir)
    {
        var ids = new List<string>();
        using var d = DirAccess.Open(dir);
        if (d == null) return ids;
        foreach (var f in d.GetFiles())
            if (f.EndsWith(".json")) ids.Add(f.Substring(0, f.Length - 5));
        ids.Sort();
        return ids;
    }

    /// <summary>名家种子 Id 列表（代码内建·只读，F4 配方入库的文件形态预留 res://data/faces）。</summary>
    public static List<string> BuiltinIds() => new(FaceParam.SeedIds);
}
