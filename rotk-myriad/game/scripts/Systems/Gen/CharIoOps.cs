using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// 角色导入导出（用户 2026-11-24 追加需求）：纯文件域逻辑（对话框只负责选路径）。
/// 导出=GeneralDef 数组 JSON（含容貌配方可选并附）；导入=解析+字段校验+重名/重 Id 处理由调用方决定。
/// v1 口径：仅角色本体（容貌配方随 Id 联动另存 user://faces·导入后用 Id 派生兜底容貌）。
/// </summary>
public static class CharIoOps
{
    public class ImportResult
    {
        public List<GeneralDef> Ok = new();
        public List<string> Errors = new();
    }

    /// 导出到路径（返回是否成功）。
    public static bool ExportTo(string path, IEnumerable<GeneralDef> chars)
    {
        try
        {
            var json = JsonSerializer.Serialize(chars.ToList(), new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            });
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path.GetFullPath(path))!);
            System.IO.File.WriteAllText(path, json);
            return true;
        }
        catch (System.Exception) { return false; }
    }

    /// 从路径导入（解析+校验；不重复项进 Ok·坏行/缺字段进 Errors）。
    public static ImportResult ImportFrom(string path)
    {
        var r = new ImportResult();
        string json;
        try { json = System.IO.File.ReadAllText(path); }
        catch (System.Exception e) { r.Errors.Add("读取失败: " + e.Message); return r; }
        List<GeneralDef>? list;
        try { list = JsonSerializer.Deserialize<List<GeneralDef>>(json); }
        catch (JsonException e) { r.Errors.Add("JSON 解析失败: " + e.Message); return r; }
        if (list == null) { r.Errors.Add("顶层不是角色数组"); return r; }
        foreach (var g in list)
        {
            if (g == null) { r.Errors.Add("空条目"); continue; }
            if (g.Name.Length == 0) { r.Errors.Add("缺姓名（Id=" + g.Id + "）"); continue; }
            if (g.Hp <= 0) { r.Errors.Add(g.Name + " 兵力非正"); continue; }
            if (g.Str is < 0 or > 255 || g.Int is < 0 or > 255 || g.Speed is < 1 or > 180) { r.Errors.Add(g.Name + " 数值越界"); continue; }
            r.Ok.Add(g);
        }
        return r;
    }

    /// 导入落地（调用方传入 db∪gen 已占用名/Id）：重名加「·导」后缀·重 Id 重新分配·返回实际入库数。
    public static int ImportInto(GenManager gen, Tstd.Core.Data db, string path, out List<string> log)
    {
        log = new List<string>();
        var res = ImportFrom(path);
        foreach (var e in res.Errors) log.Add("跳过: " + e);
        int added = 0;
        foreach (var g in res.Ok)
        {
            var taken = GenManager.BuildTakenNames(db);
            string nm = g.Name;
            int k = 2;
            while (taken.Contains(nm)) { nm = g.Name + "·导" + k; k++; }
            g.Name = nm;
            if (gen.Characters.Any(c2 => c2.Id == g.Id) || db.Generals.ContainsKey(g.Id))
                g.Id = gen.NextFreeCharacterId();   // 重 Id 重新分配（gen_ch_ 流水）
            gen.Characters.Add(g);
            db.Generals[g.Id] = g;   // 直接入查表（导入即可用）
            added++;
            log.Add("入库: " + g.Name + "（" + g.Id + "）");
        }
        return added;
    }
}
