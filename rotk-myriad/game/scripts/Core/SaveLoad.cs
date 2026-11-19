using System.Text.Json;
using Godot;
using Tstd.Core;

namespace Tstd.Core;

/// 存档读写：user://saves/slot1..3.json + quick.json（docs/02 §7）
public static class SaveLoad
{
    private static readonly JsonSerializerOptions WriteOpt = new() { WriteIndented = true };

    public const string QuickPath = "user://saves/quick.json";

    public static string SlotPath(int n) => "user://saves/slot" + n + ".json";

    public static bool Save(SaveData sd, string path)
    {
        DirAccess.MakeDirRecursiveAbsolute("user://saves");
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (f == null) return false;
        f.StoreString(JsonSerializer.Serialize(sd, WriteOpt));
        return true;
    }

    public static bool Has(string path) => FileAccess.FileExists(path);

    public static SaveData? Load(string path)
    {
        if (!FileAccess.FileExists(path)) return null;
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (f == null) return null;
        try { return JsonSerializer.Deserialize<SaveData>(f.GetAsText(), new JsonSerializerOptions { AllowTrailingCommas = true }); }
        catch (JsonException) { return null; }
    }
}
