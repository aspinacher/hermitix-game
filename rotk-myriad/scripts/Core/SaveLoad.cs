using System.IO;
using Godot;

namespace Wanxiang.Core;

/// <summary>原子文本写：先写 .tmp 再替换，崩溃不留半截文件。</summary>
public static class SaveLoad
{
    public static void WriteTextAtomic(string path, string text)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(ProjectSettings.GlobalizePath(tmp), text);
        File.Delete(ProjectSettings.GlobalizePath(path));
        File.Move(ProjectSettings.GlobalizePath(tmp), ProjectSettings.GlobalizePath(path));
    }
}