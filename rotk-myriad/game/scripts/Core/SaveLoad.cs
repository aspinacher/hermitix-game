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
        try
        {
            var sd = JsonSerializer.Deserialize<SaveData>(f.GetAsText(), new JsonSerializerOptions { AllowTrailingCommas = true });
            if (sd == null) return null;
            if (sd.SaveVersion < SaveData.CurrentSaveVersion) MigrateToCurrent(sd);
            else if (sd.SaveVersion > SaveData.CurrentSaveVersion)
                // 高版本存档：按现状忽略（宽松读入，多余字段由 System.Text.Json 丢弃）——
                // 拒绝读入会直接丢掉玩家存档，代价远大于"读到的字段稍旧"，故不拦截只留诊断。
                GD.Print("[SAVELOAD] 存档版本 v" + sd.SaveVersion + " 高于当前 v" + SaveData.CurrentSaveVersion + "：按已知字段宽松读入");
            return sd;
        }
        catch (JsonException) { return null; }
    }

/// <summary>
/// 低版本存档迁移兜底（版本迁移机制框架保留以应对后续演进，D-09 §5）。
/// 一周目为唯一基线：修仙 v1→v2 迁移链（补 Cycle/Realm/RealmTier/HeavensCleared/DaoMarks）
/// 已随 B1 拆壳删除；旧 v2 存档（拆除前产生）含未知字段，由 System.Text.Json
/// 宽松读入已知字段、未知字段自然丢弃，回存为 v1（D-09 §6 用例 3：不得把旧字段值搬进新结构）。
/// </summary>
private static void MigrateToCurrent(SaveData sd)
{
    sd.SaveVersion = SaveData.CurrentSaveVersion;
}
}
