using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 全局配置与素材注册表（单例）——禁止硬编码的架构核心。
/// game_config.json → ui_text / map_config / asset_manifest 按路径懒加载。
/// 素材更换：asset_manifest.json 改路径即换皮；mods 目录覆盖链已预留。
/// </summary>
public static class GameConfig
{
    private static JsonDocument? _cfgDoc;
    private static JsonElement _cfg;
    private static JsonDocument? _uiDoc;
    private static JsonElement _ui;
    private static JsonDocument? _mapDoc;
    private static JsonElement _map;
    private static Dictionary<string, string>? _manifest;
    private static readonly Dictionary<string, Texture2D> _texCache = new();

    private static void EnsureCfg()
    {
        if (_cfgDoc is not null) return;
        _cfgDoc = JsonDocument.Parse(FileAccess.Open("res://config/game_config.json", FileAccess.ModeFlags.Read)!.GetAsText());
        _cfg = _cfgDoc.RootElement;
    }

    public static int Num(string path)
    {
        EnsureCfg();
        var cur = _cfg;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        return cur.GetInt32();
    }

    public static double NumF(string path)
    {
        EnsureCfg();
        var cur = _cfg;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        return cur.GetSingle();
    }

    public static string Str(string path)
    {
        EnsureCfg();
        var cur = _cfg;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        return cur.GetString() ?? "";
    }

    private static void EnsureUi()
    {
        if (_uiDoc is not null) return;
        _uiDoc = JsonDocument.Parse(FileAccess.Open(Str("paths.ui_text"), FileAccess.ModeFlags.Read)!.GetAsText());
        _ui = _uiDoc.RootElement;
    }

    /// <summary>玩家可见文案：S("battle.msg_victory")。</summary>
    public static string S(string path)
    {
        EnsureUi();
        var cur = _ui;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        return cur.GetString() ?? "";
    }

    /// <summary>文案数组：SA("menu.items")。</summary>
    public static List<string> SA(string path)
    {
        EnsureUi();
        var cur = _ui;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        var outp = new List<string>();
        foreach (var v in cur.EnumerateArray()) outp.Add(v.GetString() ?? "");
        return outp;
    }

    private static void EnsureMap()
    {
        if (_mapDoc is not null) return;
        _mapDoc = JsonDocument.Parse(FileAccess.Open(Str("paths.map_config"), FileAccess.ModeFlags.Read)!.GetAsText());
        _map = _mapDoc.RootElement;
    }

    /// <summary>地图配置节点：M("battle_triggers.jiling")。</summary>
    public static JsonElement M(string path)
    {
        EnsureMap();
        var cur = _map;
        foreach (var seg in path.Split('.')) cur = cur.GetProperty(seg);
        return cur;
    }

    /// <summary>地图配置内的字符串。</summary>
    public static string MS(string path)
    {
        return M(path).GetString() ?? "";
    }

    private static void EnsureManifest()
    {
        if (_manifest is not null) return;
        _manifest = new Dictionary<string, string>();
        var doc = JsonDocument.Parse(FileAccess.Open(Str("paths.asset_manifest"), FileAccess.ModeFlags.Read)!.GetAsText());
        foreach (var p in doc.RootElement.EnumerateObject())
            _manifest[p.Name] = p.Value.GetString() ?? "";
        // 素材更换挂点：mods 覆盖链（设计见 docs/设计文档/01-资源配置架构.md §三）
        // 后续实现：user://mods/<active>/asset_manifest.json 的同键条目覆盖此表
    }

    /// <summary>素材路径：AssetPath("player_sprite")。</summary>
    public static string AssetPath(string id)
    {
        EnsureManifest();
        return _manifest!.TryGetValue(id, out var p) ? (p ?? "") : "";
    }

    /// <summary>纹理（带缓存）：Tex("player_sprite")。</summary>
    public static Texture2D Tex(string id)
    {
        EnsureManifest();
        if (_texCache.TryGetValue(id, out var t)) return t;
        var path = AssetPath(id);
        var tex = GD.Load<Texture2D>(path);
        if (tex is not null) _texCache[id] = tex;
        return tex!;
    }

    /// <summary>文案模板填参：Fmt("{a} 攻 {b}", new[]{"劉備","袁術"})。</summary>
    public static string Fmt(string tmpl, params string[] args)
    {
        var s = tmpl;
        for (int i = 0; i < args.Length; i++) s = s.Replace("{" + i + "}", args[i]);
        return s;
    }

    /// <summary>命名占位符填参：FmtN("{a} 攻 {b}", new Dictionary{["a"]="劉備"})。</summary>
    public static string FmtN(string tmpl, Dictionary<string, string> args)
    {
        var s = tmpl;
        foreach (var kv in args) s = s.Replace("{" + kv.Key + "}", kv.Value);
        return s;
    }
}