using System.Collections.Generic;
using Godot;

namespace Wanxiang.Core;

/// <summary>游戏动作（与具体按键解耦）。默认键盘：WASD/方向键移动，Z/Enter/Space 确认，X/Esc 取消，C 菜单；CL-41：[ ] 相机视野拉高/降低。</summary>
public enum GAct { Up, Down, Left, Right, Confirm, Cancel, Menu, ZoomOut, ZoomIn }

/// <summary>
/// 动作输入层：每帧 _Process 轮询边沿。注入队列供调试服务驱动（不占用真实键盘）。
/// </summary>
public static class Input
{
    private static readonly Dictionary<string, bool> Prev = new();
    private static readonly Queue<GAct> Injected = new();
    private static readonly Queue<GAct> Held = new();

    public static void InjectPress(GAct act) { lock (Injected) Injected.Enqueue(act); }
    public static void InjectSteps(GAct act, int n) { lock (Held) for (int i = 0; i < n; i++) Held.Enqueue(act); }

    /// <summary>清空按键保持队列（CL-213 QA：脚本走位后丢弃残留，避免残留方向键被菜单当成上下选择）。</summary>
    public static void ClearHeld() { lock (Held) Held.Clear(); }

    /// <summary>原始按下态轮询（无沿检测；供需要自有边沿跟踪的调用方用，如 CL-10 总攻中断）。</summary>
    public static bool Down(GAct act)
    {
        lock (Held)
        {
            if (Held.Count > 0 && Held.Peek() == act) { Held.Dequeue(); return true; }
        }
        return act switch
        {
            GAct.Up => Godot.Input.IsKeyPressed(Key.W) || Godot.Input.IsKeyPressed(Key.Up),
            GAct.Down => Godot.Input.IsKeyPressed(Key.S) || Godot.Input.IsKeyPressed(Key.Down),
            GAct.Left => Godot.Input.IsKeyPressed(Key.A) || Godot.Input.IsKeyPressed(Key.Left),
            GAct.Right => Godot.Input.IsKeyPressed(Key.D) || Godot.Input.IsKeyPressed(Key.Right),
            GAct.Confirm => Godot.Input.IsKeyPressed(Key.Z) || Godot.Input.IsKeyPressed(Key.Enter) || Godot.Input.IsKeyPressed(Key.Space),
            GAct.Cancel => Godot.Input.IsKeyPressed(Key.X) || Godot.Input.IsKeyPressed(Key.Escape),
            GAct.Menu => Godot.Input.IsKeyPressed(Key.C),
            GAct.ZoomOut => Godot.Input.IsKeyPressed(Key.Bracketleft),   // [ = 拉高视野（zoom↓，见更多）
            GAct.ZoomIn => Godot.Input.IsKeyPressed(Key.Bracketright),   // ] = 降低视野（zoom↑，见更少）
            _ => false,
        };
    }

    public static bool JustPressed(GAct act)
    {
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

    public static (int Dx, int Dy) DirHeld()
    {
        int dx = 0, dy = 0;
        if (Down(GAct.Right)) dx = 1;
        else if (Down(GAct.Left)) dx = -1;
        if (Down(GAct.Down)) dy = 1;
        else if (Down(GAct.Up)) dy = -1;
        return (dx, dy);
    }

    public static string Describe(GAct act) => act switch
    {
        GAct.Confirm => T2.T("input.confirm"),
        GAct.Cancel => T2.T("input.cancel"),
        GAct.Menu => T2.T("input.menu"),
        _ => T2.T("input.move"),
    };
}