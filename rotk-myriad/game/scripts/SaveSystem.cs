using Godot;
using System;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 存档系统：等价原 ROM 的电池存档（flags6 battery=true）。
/// 用 Godot user:// 持久化，保存剧情进度/战斗结果/玩家位置。
/// </summary>
public static class SaveSystem
{
    private const string SavePath = "user://rotk_ch1.save";

    [Serializable]
    public class SaveData
    {
        public bool storyFinished;
        public bool battleWon;
        public int battleStage; // 0=纪灵战未打 1=袁术战未打 2=章节点完成
        public float playerX;
        public float playerY;
        public int liubeiHp;
    }

    public static void Save(bool storyFinished, bool battleWon, Vector2 pos, int hp, int battleStage = 0)
    {
        var d = new SaveData
        {
            storyFinished = storyFinished, battleWon = battleWon, battleStage = battleStage,
            playerX = pos.X, playerY = pos.Y, liubeiHp = hp,
        };
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        if (f is null) { GD.PushError("存档写入失败"); return; }
        f.StoreString(JsonSerializer.Serialize(d));
        GD.Print("存档成功");
    }

    public static SaveData? Load()
    {
        if (!FileAccess.FileExists(SavePath)) return null;
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
        if (f is null) return null;
        try { return JsonSerializer.Deserialize<SaveData>(f.GetAsText()); }
        catch { return null; }
    }

    public static bool HasSave() => FileAccess.FileExists(SavePath);
}
