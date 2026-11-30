using Godot;

namespace Tstd.Core;

/// 常态运行日志（永远启用，user://game.log 追加写）：
/// 启动/数据加载/场景切换/旗标/对话全留痕——任何闪退后可直接查本文件定位，无需 debug 参数。
/// 启动参数 --debug 时追加 [V] verbose 级别（输入事件/逐帧细节）。
public static class GameLog
{
    private static bool _verbose;
    private static string? _path;

    public static void Init(bool verbose)
    {
        _verbose = verbose;
        _path = ProjectSettings.GlobalizePath("user://game.log");
        Log("=== 会话开始 " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (verbose=" + verbose + ") ===");
    }

    public static void Log(string msg)
    {
        try
        {
            if (_path == null) return;
            using var w = System.IO.File.AppendText(_path);
            w.WriteLine(System.DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg);
        }
        catch { /* 日志失败不影响游戏 */ }
    }

    public static void Verbose(string msg) { if (_verbose) Log("[V] " + msg); }
}
