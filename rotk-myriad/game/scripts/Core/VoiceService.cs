using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 配音条目（voice_manifest.json item）。
public class VoiceEntry
{
    public string Id { get; set; } = "";
    public string Style { get; set; } = "default";
    public string Domain { get; set; } = "";
    public string Text { get; set; } = "";   // 台词原文（文本→id 索引键）
    public string Scene { get; set; } = "";
    public string Speaker { get; set; } = "";
    public string Speech { get; set; } = "";
    public int Priority { get; set; }
    public string Status { get; set; } = "pending";
}

/// 配音引擎抽象层（设置菜单 M3-F6，C1 定稿=预生成语音包查表播放）。
/// - 查表：res://assets/voice/{style}/{id}.ogg，缺文件静音不报错（F6 修正后验收口径）。
/// - 扩展机制（C3 用户要求）：**新增风格零代码**——在 assets/voice/ 下放 {style}/ 目录（含 ogg+manifest 加该 style 条目），
///   ScanStyles 即发现并在设置页出现，无需改代码。
/// - 开关/音量/语速走 Settings（voiceEnabled/voiceVolume/voiceRate），即改即生效。
public static class VoiceService
{
    private static List<VoiceEntry>? _manifest;
    private static AudioStreamPlayer? _player;
    private static readonly List<string> _styles = new();
    private static bool _scanned;

    public static bool Enabled => Settings.Get("voiceEnabled", false);
    public static int Volume => Settings.Get("voiceVolume", 80);      // 0~100
    public static float Rate => Settings.Get("voiceRate", 1.0f);      // 播放 pitch 近似语速
    /// 语音包与文本风格=**多对多**（2026-11-22 用户定稿）：每个文本风格记忆一个语音包，
    /// 多个文本风格可共用同一包；切换文本风格时语音自动跟随该风格的记忆包。
    /// 解析顺序：记忆包(已装) → 同名包 voice/{TextStyle}/ → default 包 → 任一已装 → "default"。
    public static string Style => ResolveStyle();

    private static string ResolveStyle()
    {
        var installed = Styles();
        var has = new HashSet<string>(installed);
        var remembered = Settings.Get("voiceStyleOf_" + Settings.TextStyle, "");
        if (has.Contains(remembered)) return remembered;
        if (has.Contains(Settings.TextStyle)) return Settings.TextStyle;   // 同名包优先
        if (has.Contains("default")) return "default";
        return installed.Count > 0 ? installed[0] : "default";
    }

    /// 为当前文本风格指定语音包（多对多映射的记忆写入）。
    public static void SetVoicePack(string style)
    {
        Settings.Set("voiceStyleOf_" + Settings.TextStyle, style);
    }

    /// 文本→语音条目索引（台词原句精确匹配；manifest 与运行时读同一 JSON，重复台词共享同音）。
    /// 加载清单 + 扫描已安装风格目录（扩展机制入口）。
    public static void Load()
    {
        if (!FileAccess.FileExists("res://data/voice_manifest.json")) return;
        using var f = FileAccess.Open("res://data/voice_manifest.json", FileAccess.ModeFlags.Read);
        if (f == null) return;
        try
        {
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var m = JsonSerializer.Deserialize<VoiceManifest>(f.GetAsText(), opts);
            _manifest = m?.Items ?? new List<VoiceEntry>();
        }
        catch (JsonException) { _manifest = new List<VoiceEntry>(); }
        ScanStyles();
        RebuildTextIndex();
    }

    /// 文本→语音 id 索引（台词原句精确匹配；manifest 与运行时读同一 JSON，同文台词共享同音）。
    private static readonly Dictionary<string, string> _byText = new();

    private static void RebuildTextIndex()
    {
        _byText.Clear();
        if (_manifest == null) return;
        foreach (var v in _manifest)
            if (!string.IsNullOrEmpty(v.Text) && !_byText.ContainsKey(v.Text))
                _byText[v.Text] = v.Id;
    }

    /// 台词条数（清单规模，自检/诊断用）。
    public static int ManifestCount => _manifest?.Count ?? 0;

    /// 是否存在该台词的语音映射（不表示音频文件已生成）。
    public static bool HasMapping(string text) => _byText.ContainsKey(text);

    /// M3-F7：按台词原句查表播放——打字机开始时触发；非台词文本/未映射/缺文件 → 静音不报错。
    public static void SpeakText(string line)
    {
        if (!Enabled || string.IsNullOrEmpty(line) || _byText.Count == 0) return;
        if (!_byText.TryGetValue(line, out var id)) return;
        Speak(id);
    }

    private class VoiceManifest { public int Total { get; set; } public List<VoiceEntry> Items { get; set; } = new(); }

    /// 扫描 assets/voice/ 下的风格目录——扩展机制：新风格目录放入即被识别（零代码）。
    public static void ScanStyles()
    {
        _styles.Clear();
        var dir = DirAccess.Open("res://assets/voice");
        if (dir != null)
        {
            dir.ListDirBegin();
            var n = dir.GetNext();
            while (n != "")
            {
                if (dir.CurrentIsDir() && !n.StartsWith(".")) _styles.Add(n);
                n = dir.GetNext();
            }
            dir.ListDirEnd();
        }
        if (_styles.Count == 0) _styles.Add("default");   // 无资产时保底 default（未安装=静音）
        _scanned = true;
    }

    /// 已安装风格列表（ScanStyles 结果；设置页风格列表自动出现——扩展机制）。
    public static IReadOnlyList<string> Styles() { if (!_scanned) ScanStyles(); return _styles; }

    /// 查表：该条目在当前风格下是否有可用音频文件。
    public static bool HasAudio(string id)
    {
        foreach (var ext in new[] { ".mp3", ".ogg", ".wav" })
            if (FileAccess.FileExists($"res://assets/voice/{Style}/{id}{ext}")) return true;
        return false;
    }

    private static AudioStreamPlayer Player()
    {
        if (_player != null) return _player;
        _player = new AudioStreamPlayer();
        Main.I.AddChild(_player);
        return _player;
    }

    /// 战斗通用喊话（M3-F8）：kind=bat_atk/bat_atk_cri/bat_hurt/bat_skill/bat_flee_ok/bat_flee_fail/bat_win/bat_lose（levelup/join 待接）。
    public static void SpeakBat(string kind) => Speak("vo_default_" + kind);

    /// 播放一条配音（查表；缺文件/开关关/清单空 → 静音不报错）。
    public static void Speak(string id)
    {
        if (!Enabled || _manifest == null) return;
        foreach (var ext in new[] { ".mp3", ".ogg", ".wav" })
        {
            var path = $"res://assets/voice/{Style}/{id}{ext}";
            if (!FileAccess.FileExists(path)) continue;
            var stream = GD.Load<AudioStream>(path);
            if (stream == null) continue;
            var p = Player();
            p.Stream = stream;
            p.VolumeDb = LinearToDb(Volume);
            p.PitchScale = Rate;
            p.Play();
            return;
        }
        p.VolumeDb = LinearToDb(Volume);
        p.PitchScale = Rate;
        p.Play();
    }

    public static void Stop() { _player?.Stop(); }

    private static float LinearToDb(int vol) => vol <= 0 ? -80f : Godot.Mathf.LinearToDb(vol / 100f);
}
