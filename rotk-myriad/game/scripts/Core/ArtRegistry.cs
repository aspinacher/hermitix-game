using Godot;
using System.Collections.Generic;

namespace Tstd.Core;

/// 单个素材规格（源网格单元尺寸与帧数，用于校验与切片）
public record ArtSpec(int CellW, int CellH, int Frames, bool Sheet);

/// 素材注册表（docs/18 风格包替换体系）
/// - 规格白名单：不合规拒绝加载并记 report
/// - Draw(category,key,rect,fallback)：有合规图用 png，否则程序化
/// - CurrentStyle 绑定 ArtStyles.Current().Id；Ctrl+R 热重载
public static class ArtRegistry
{
    // ===== 规格白名单（category.key -> 源网格规格）=====
    public static readonly Dictionary<string, ArtSpec> Specs = new()
    {
        ["tiles.floor"] = new(16, 16, 1, false), ["tiles.wall"] = new(16, 16, 1, false), ["tiles.door"] = new(16, 16, 1, false),
        ["tiles.well"] = new(16, 16, 1, false), ["tiles.grass"] = new(16, 16, 1, false), ["tiles.road"] = new(16, 16, 1, false),
        ["tiles.mountain"] = new(16, 16, 1, false), ["tiles.forest"] = new(16, 16, 1, false), ["tiles.water"] = new(16, 16, 1, false),
        ["tiles.bridge"] = new(16, 16, 1, false),
        ["chars.lord"] = new(16, 32, 8, true), ["chars.general"] = new(16, 32, 8, true), ["chars.strategist"] = new(16, 32, 8, true),
        ["chars.civilian"] = new(16, 32, 8, true), ["chars.enemy"] = new(16, 32, 8, true),
        ["chars.smith"] = new(16, 32, 8, true), ["chars.herb"] = new(16, 32, 8, true), ["chars.landlady"] = new(16, 32, 8, true),
        ["chars.trainer"] = new(16, 32, 8, true), ["chars.scholar"] = new(16, 32, 8, true),
        ["furniture.table"] = new(16, 16, 1, false), ["furniture.stool"] = new(16, 16, 1, false), ["furniture.counter"] = new(16, 16, 1, false),
        ["furniture.bed"] = new(16, 16, 1, false), ["furniture.box"] = new(16, 16, 1, false), ["furniture.stove"] = new(16, 16, 1, false),
        ["furniture.weaponrack"] = new(16, 16, 1, false), ["furniture.medbox"] = new(16, 16, 1, false), ["furniture.lantern"] = new(16, 16, 1, false),
        ["effects.hit"] = new(16, 16, 4, true), ["effects.spark"] = new(16, 16, 4, true), ["effects.fire"] = new(16, 16, 4, true), ["effects.heal"] = new(16, 16, 4, true),
        ["ui.window"] = new(16, 16, 1, false), ["ui.menu"] = new(16, 16, 1, false), ["ui.cursor"] = new(16, 16, 1, false),
    };

    private static readonly Dictionary<string, Texture2D> _loaded = new();
    private static readonly Dictionary<string, string> _sha = new();
    private static readonly List<string> _rejected = new();
    private static bool _scanned;

    /// 当前风格包 ID（游戏内切换风格即换包）
    public static string CurrentStyle = "default";

    public static void Scan()
    {
        _loaded.Clear(); _sha.Clear(); _rejected.Clear(); _scanned = true;
        var root = "res://art/packs/";
        if (!DirAccess.DirExistsAbsolute(root)) { WriteReport(); return; }
        using var styles = DirAccess.Open(root);
        if (styles == null) { WriteReport(); return; }
        styles.ListDirBegin();
        string styleDir;
        while ((styleDir = styles.GetNext()) is string sd && sd.Length > 0)
        {
            if (sd.StartsWith(".") || !DirAccess.DirExistsAbsolute(root + sd)) continue;
            foreach (var cat in new[] { "tiles", "chars", "furniture", "effects", "ui", "buildings" })
            {
                string catDir = root + sd + "/" + cat + "/";
                if (!DirAccess.DirExistsAbsolute(catDir)) continue;
                using var d = DirAccess.Open(catDir);
                if (d == null) continue;
                d.ListDirBegin();
                string f;
                while ((f = d.GetNext()) is string fn && fn.Length > 0)
                {
                    if (!fn.EndsWith(".png")) continue;
                    string key = fn[..^4];
                    string full = cat + "." + key;
                    if (!Specs.ContainsKey(full)) { _rejected.Add(sd + "/" + full + " : 键不在白名单"); continue; }
                    var tex = ResourceLoader.Load<Texture2D>(catDir + fn);
                    if (tex == null) { _rejected.Add(sd + "/" + full + " : 加载失败"); continue; }
                    var sp = Specs[full];
                    var img = tex.GetImage();
                    if (img == null) { _rejected.Add(sd + "/" + full + " : 无像素数据"); continue; }
                    int expW = sp.Sheet ? sp.CellW * sp.Frames : sp.CellW;
                    if (img.GetWidth() != expW || img.GetHeight() != sp.CellH)
                    { _rejected.Add(sd + "/" + full + " : 尺寸不符(需 " + expW + "x" + sp.CellH + ")"); continue; }
                    _loaded[sd + "." + full] = tex;
                }
            }
        }
        WriteReport();
    }

    /// 风格切换/热重载
    public static void Reload(string styleId)
    {
        CurrentStyle = styleId;
        Scan();
    }

    /// 有合规图返回纹理（style 优先 -> default 兜底 -> null）
    public static Texture2D? Get(string category, string key)
    {
        if (!_scanned) Scan();
        string full = category + "." + key;
        if (_loaded.TryGetValue(CurrentStyle + "." + full, out var a)) return a;
        if (_loaded.TryGetValue("default." + full, out var b)) return b;
        return null;
    }

    /// 统一绘制入口：有合规图 DrawTextureRectRegion；无图走 fallback
    public static bool Draw(CanvasItem d, string category, string key, Rect2 rect, int frame = 0, System.Action? fallback = null)
    {
        var tex = Get(category, key);
        if (tex == null) { fallback?.Invoke(); return false; }
        var sp = Specs[category + "." + key];
        var src = sp.Sheet
            ? new Rect2(new Vector2(frame * sp.CellW, 0), new Vector2(sp.CellW, sp.CellH))
            : new Rect2(Vector2.Zero, new Vector2(tex.GetWidth(), tex.GetHeight()));
        Color modulate = new Color(1, 1, 1);
        d.DrawTextureRectRegion(tex, rect, src, modulate, false, false);
        return true;
    }

    /// tile 便捷入口
    public static bool Tile(CanvasItem d, Rect2 rect, string key, System.Action fallback)
        => Draw(d, "tiles", key, rect, 0, fallback);

    public static void WriteReport()
    {
        var path = "user://art_report.txt";
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (f == null) return;
        f.StoreLine("# 素材替换报告（不合规项，已回退程序化绘制）");
        foreach (var r in _rejected) f.StoreLine("- " + r);
        if (_rejected.Count == 0) f.StoreLine("(无——全部合规)");
        f.Close();
    }

    /// sha256 摘要（联机握手用）
    public static string? Sha(string category, string key)
    {
        var tex = Get(category, key);
        if (tex == null) return null;
        string full = category + "." + key;
        if (_sha.TryGetValue(full, out var s)) return s;
        var img = tex.GetImage();
        var sum = System.Security.Cryptography.SHA256.HashData(img.GetData());
        var hex = System.Convert.ToHexString(sum);
        _sha[full] = hex;
        return hex;
    }
}
