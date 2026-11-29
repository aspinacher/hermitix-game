using System.Collections.Generic;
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
    /// v1 → v2 迁移（修仙体系 §4.5 / 存档 §4 T-SV3）：补齐新增的周目/修仙层字段。
    /// 一周目为凡人：无境界、无重天进度、无道痕 → Realm="" / RealmTier=0 / HeavensCleared=[] / DaoMarks=0；
    /// Cycle=1（当前所在周目的 cycle 号，1=一周目）。迁移只补缺失字段，不改写既有进度，绝不丢档。
    /// </summary>
    private static void MigrateToCurrent(SaveData sd)
    {
        if (sd.Cycle < 1) sd.Cycle = 1;
        if (sd.Realm == null) sd.Realm = "";
        if (sd.RealmTier < 0) sd.RealmTier = 0;
        sd.HeavensCleared ??= new List<int>();
        if (sd.DaoMarks < 0) sd.DaoMarks = 0;
        sd.SaveVersion = SaveData.CurrentSaveVersion;
    }
}
