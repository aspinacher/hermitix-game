using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 游戏动作（与具体按键解耦，支持键盘/手柄/自定义重绑定）。
public enum GAct { Up, Down, Left, Right, Confirm, Cancel, Menu, QuickSave, QuickLoad }

/// 单条绑定：键盘按键或手柄按钮。
public class GBinding
{
    public string Kind { get; set; } = "key"; // key | joy
    public int Code { get; set; }
}

/// 输入层：动作 → 绑定列表 → 轮询；绑定持久化于 user://input_bindings.json。
public static class GameInput
{
    private const string BindPath = "user://input_bindings.json";
    private static readonly Dictionary<GAct, List<GBinding>> Map = new();
    private static readonly Dictionary<string, bool> Prev = new();
    private static bool _loaded;

    /// <summary>绑定版本号：Load/Rebind/ResetDefaults 时自增——渲染层按需重绘侦测键位提示变化（P0-1）。</summary>
    public static int BindVersion { get; private set; }

    private static readonly Queue<GAct> Injected = new();
    private static readonly Queue<GAct> Held = new();

    /// 调试 API：程序化注入一次动作（DebugServer 经此驱动游戏，不占用真实键盘）。
    public static void InjectPress(GAct act) { lock (Injected) Injected.Enqueue(act); }

    /// 调试 API：注入 n 帧按住（移动通道——DirHeld/Down 为轮询语义，JustPressed 边沿注不上）[G4 冒烟]
    public static void InjectSteps(GAct act, int steps) { lock (Held) for (int i = 0; i < steps; i++) Held.Enqueue(act); }

    public static string ActName(GAct a) => L.T("act." + a switch
    {
        GAct.Up => "up", GAct.Down => "down", GAct.Left => "left", GAct.Right => "right",
        GAct.Confirm => "confirm", GAct.Cancel => "cancel", GAct.Menu => "menu",
        GAct.QuickSave => "quickSave", GAct.QuickLoad => "quickLoad",
        _ => ""
    });

    public static IReadOnlyList<GBinding> Bindings(GAct a) { if (!_loaded) LoadBindings(); return Map[a]; }

    static GameInput() => LoadBindings();   // 静态构造器：首次访问本类任何成员前绑定必就绪

    public static void LoadBindings()
    {
        if (_loaded) return;
        foreach (var kv in Defaults()) Map[kv.Key] = new List<GBinding>(kv.Value);
        EnsureJoyDefaults();
        if (FileAccess.FileExists(BindPath))
        {
            using var f = FileAccess.Open(BindPath, FileAccess.ModeFlags.Read);
            if (f != null)
            {
                try
                {
                    var saved = JsonSerializer.Deserialize<Dictionary<string, List<GBinding>>>(f.GetAsText());
                    if (saved != null)
                        foreach (var kv in saved)
                            // 第 9 轮打磨：null 值防护（手改/损坏绑定文件的 {"Confirm": null} 形态）——
                            // 旧实现直接 Map[act]=null，静态构造器末尾的 Map[GAct.Menu].Exists 即 NRE →
                            // TypeInitializationException 打崩启动（GameInput 被全场景触摸，无一幸免）。
                            if (System.Enum.TryParse(kv.Key, out GAct act) && kv.Value != null)
                                Map[act] = kv.Value;
                }
                catch (JsonException) { /* 损坏则用默认 */ }
            }
        }
        // 兼容旧绑定文件：Menu 追加 Esc（用户反馈：Esc 打开菜单）
        if (!Map[GAct.Menu].Exists(b2 => b2.Kind == "key" && b2.Code == (int)Key.Escape))
            Map[GAct.Menu].Add(K(Key.Escape));
        EnsureJoyDefaults();
        _loaded = true;
        BindVersion++;   // P0-1：绑定数据变化（含首次加载）→ 版本自增
    }

    public static void SaveBindings()
    {
        var dto = new Dictionary<string, List<GBinding>>();
        foreach (var kv in Map) dto[kv.Key.ToString()] = kv.Value;
        // 第 9 轮打磨：改走 SaveLoad.WriteTextAtomic——旧实现直接截断 input_bindings.json 且不查错：
        // 磁盘满/IO 失效时静默丢键位（下次启动回落默认），原文件已无从恢复。
        SaveLoad.WriteTextAtomic(BindPath, JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static void Rebind(GAct act, GBinding binding)
    {
        Map[act] = new List<GBinding> { binding };
        // 单键独占：把同一按键/手柄按钮从其他动作解绑——否则一处按键会触发多个动作，
        // 且同一帧内按代码判定顺序后者被永久饿死（例：把「菜单」绑到确认默认键 Z，
        // 地图上 Menu 先于 Confirm 判定 → 确认交互/NPC 对话永久失效，对话框内却又正常，极难排查）。
        // 例外：若解绑会使对方动作只剩零绑定则保留共享（设置内仍可改，避免制造无键可用的动作）。
        foreach (var kv in Map)
        {
            if (kv.Key == act) continue;
            int shared = kv.Value.FindAll(b => b.Kind == binding.Kind && b.Code == binding.Code).Count;
            if (shared == 0) continue;
            if (kv.Value.Count - shared >= 1)
                kv.Value.RemoveAll(b => b.Kind == binding.Kind && b.Code == binding.Code);
        }
        SaveBindings();
        BindVersion++;   // P0-1：设置内改键位后地图 HUD 提示即时刷新
    }

    public static void ResetDefaults()
    {
        foreach (var kv in Defaults()) Map[kv.Key] = new List<GBinding>(kv.Value);
        EnsureJoyDefaults();
        SaveBindings();
        BindVersion++;   // P0-1
    }

    public static string Describe(GAct act)
    {
        var parts = new List<string>();
        foreach (var b in Map[act])
        {
            if (b.Kind == "key")
            {
                var k = (Key)b.Code;
                parts.Add(k == Key.Enter ? "Enter" : k.ToString());
            }
            else parts.Add(L.T("act.joy", ((JoyButton)b.Code).ToString()));
        }
        return string.Join(" / ", parts);
    }

    private static GBinding K(Key k) => new() { Kind = "key", Code = (int)k };
    private static GBinding J(JoyButton j) => new() { Kind = "joy", Code = (int)j };

    private static Dictionary<GAct, List<GBinding>> Defaults() => new()
    {
        { GAct.Up, new List<GBinding> { K(Key.W), K(Key.Up) } },
        { GAct.Down, new List<GBinding> { K(Key.S), K(Key.Down) } },
        { GAct.Left, new List<GBinding> { K(Key.A), K(Key.Left) } },
        { GAct.Right, new List<GBinding> { K(Key.D), K(Key.Right) } },
        { GAct.Confirm, new List<GBinding> { K(Key.Z), K(Key.Enter), K(Key.Space) } },
        { GAct.Cancel, new List<GBinding> { K(Key.X), K(Key.Escape) } },
        { GAct.Menu, new List<GBinding> { K(Key.C) } },
        { GAct.QuickSave, new List<GBinding> { K(Key.F5) } },
        { GAct.QuickLoad, new List<GBinding> { K(Key.F9) } },
    };

    private static void EnsureJoyDefaults()
    {
        // PC 默认键盘；识别到手柄插入时才启用手柄绑定 [用户规则]
        if (Input.GetConnectedJoypads().Count == 0) return;
        void Ensure(GAct act, JoyButton jb)
        {
            bool has = false;
            foreach (var b in Map[act]) if (b.Kind == "joy") has = true;
            if (!has) Map[act].Add(J(jb));
        }
        Ensure(GAct.Up, JoyButton.DpadUp);
        Ensure(GAct.Down, JoyButton.DpadDown);
        Ensure(GAct.Left, JoyButton.DpadLeft);
        Ensure(GAct.Right, JoyButton.DpadRight);
        Ensure(GAct.Confirm, JoyButton.A);
        Ensure(GAct.Cancel, JoyButton.B);
        Ensure(GAct.Menu, JoyButton.Start);
        Ensure(GAct.QuickSave, JoyButton.LeftShoulder);
        Ensure(GAct.QuickLoad, JoyButton.RightShoulder);
    }

    private static bool BindingDown(GBinding b)
    {
        if (b.Kind == "key") return Input.IsKeyPressed((Key)b.Code);
        foreach (int dev in Input.GetConnectedJoypads())
            if (Input.IsJoyButtonPressed(dev, (JoyButton)b.Code)) return true;
        return false;
    }

    /// 动作是否按住（方向类动作额外合并摇杆轴）。
    public static bool Down(GAct act)
    {
        if (!_loaded) LoadBindings();   // 惰性初始化：任意入口先加载绑定
        lock (Held)
        {
            if (Held.Count > 0 && Held.Peek() == act) { Held.Dequeue(); return true; }   // 注入按住：队头匹配即按住一帧 [G4 冒烟]
        }
        foreach (var b in Map[act]) if (BindingDown(b)) return true;
        if (act == GAct.Left && Axis(0, JoyAxis.LeftX) < -0.5f) return true;
        if (act == GAct.Right && Axis(0, JoyAxis.LeftX) > 0.5f) return true;
        if (act == GAct.Up && Axis(0, JoyAxis.LeftY) < -0.5f) return true;
        if (act == GAct.Down && Axis(0, JoyAxis.LeftY) > 0.5f) return true;
        return false;
    }

    private static float Axis(int dev, JoyAxis axis)
    {
        var pads = Input.GetConnectedJoypads();
        if (pads.Count == 0) return 0f;
        return Input.GetJoyAxis(pads[0], axis);
    }

    /// 动作是否刚按下（沿检测）。
    public static bool JustPressed(GAct act)
    {
        // 注入优先：队头若为当前动作则消费为"刚按下"（沿成立）；其余动作照常走真实输入。
        lock (Injected)
        {
            if (Injected.Count > 0 && Injected.Peek() == act)
            {
                Injected.Dequeue();
                Prev[act.ToString()] = false;
                return true;
            }
        }
        bool now = Down(act);
        Prev.TryGetValue(act.ToString(), out bool was);
        Prev[act.ToString()] = now;
        return now && !was;
    }

    /// 移动方向（键盘 + 十字键 + 左摇杆），四方向归一。
    public static (int Dx, int Dy) DirHeld()
    {
        int dx = 0, dy = 0;
        if (Down(GAct.Right)) dx = 1;
        else if (Down(GAct.Left)) dx = -1;
        else if (Down(GAct.Down)) dy = 1;
        else if (Down(GAct.Up)) dy = -1;
        return (dx, dy);
    }
}
