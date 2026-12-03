using Godot;
using System;
using System.Collections.Generic;
using FileAccess = Godot.FileAccess;

namespace Wanxiang.Core;

/// <summary>
/// res:// 感知的统一 IO（CL-53 发版链前置：pck 自包含）。
///
/// 背景：裸盘 <see cref="System.IO.File"/> / <see cref="System.IO.Directory"/> 对
/// ProjectSettings.GlobalizePath("res://…") 只在编辑器有效——导出构建（.pck）里 res://
/// 资源打进包内，盘上无对应文件，裸盘读必然失败；表现为「编辑器四门禁全绿、导出包
/// 启动即素材/数据全缺」。Godot FileAccess/DirAccess 在编辑器与导出构建下行为一致，
/// 故启动链全部 res:// 读写一律经本类，禁止在游戏运行路径再用裸盘 System.IO 读 res://。
///
/// 适用范围：manifest/rules/text/record_code/characters/npc_roles/tiles/palette/maps 等
/// 启动数据读与存在性校验。user:// 存档（SaveLoad）与编辑器期源码扫描（SelfTest F-11）
/// 不经此类。
/// </summary>
public static class Io
{
    /// <summary>res:// 文件存在性（编辑器/导出构建一致；.pck 内资源可判）。</summary>
    public static bool FileExists(string resPath) => FileAccess.FileExists(resPath);

    /// <summary>res:// 目录存在性（.pck 内目录可判）。</summary>
    public static bool DirExists(string resPath) => DirAccess.DirExistsAbsolute(resPath);

    /// <summary>文件或目录任一存在（manifest 校验用：两类资源条目并存）。</summary>
    public static bool AnyExists(string resPath) => FileExists(resPath) || DirExists(resPath);

    /// <summary>读 res:// 文本（UTF-8）。不存在或打开失败抛异常（缺必填配置显式失败，不兜底空串）。</summary>
    public static string ReadAllText(string resPath)
    {
        using var f = FileAccess.Open(resPath, FileAccess.ModeFlags.Read);
        if (f == null)
            throw new System.IO.FileNotFoundException($"res 读取失败: {resPath}（FileAccess error={FileAccess.GetOpenError()}）");
        return f.GetAsText();
    }

    /// <summary>列 res:// 目录下指定后缀文件名（返回完整 res:// 路径；编辑器/导出构建一致）。空目录/不存在=空表。</summary>
    public static List<string> ListFiles(string resDir, string suffix)
    {
        var list = new List<string>();
        using var dir = DirAccess.Open(resDir);
        if (dir == null) return list;
        string prefix = resDir.EndsWith("/", StringComparison.Ordinal) ? resDir : resDir + "/";
        foreach (var name in dir.GetFiles())
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                list.Add(prefix + name);
        return list;
    }
}