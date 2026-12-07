using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Godot;
using Wanxiang.Core;

namespace Wanxiang;

/// <summary>
/// 本地调试服务（127.0.0.1:7777）：按键注入/截屏/状态导出——门禁与走查驱动，不占用真实键盘。
/// 协议：每行一个 JSON 命令，逐行应答。网络线程只入队，主线程每帧执行。
/// </summary>
public static class DebugServer
{
    private static TcpListener? _listener;
    private static readonly Queue<Dictionary<string, JsonElement>> Pending = new();
    public static bool Enabled { get; private set; }

    public static void Start(int port = 7777)
    {
        try
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start();
            Enabled = true;
            var t = new System.Threading.Thread(AcceptLoop) { IsBackground = true };
            t.Start();
        }
        catch (Exception) { /* 端口占用：单开 */ }
    }

    private static void AcceptLoop()
    {
        while (true)
        {
            TcpClient client;
            try { client = _listener!.AcceptTcpClient(); } catch { return; }
            try
            {
                using (client)
                using (var s = client.GetStream())
                {
                    var acc = new StringBuilder();
                    var buf = new byte[65536];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        acc.Append(Encoding.UTF8.GetString(buf, 0, n));
                        int idx;
                        while ((idx = acc.ToString().IndexOf('\n')) >= 0)
                        {
                            string line = acc.ToString(0, idx).Trim();
                            acc.Remove(0, idx + 1);
                            if (line.Length == 0) continue;
                            var bytes = Encoding.UTF8.GetBytes(Handle(line) + "\n");
                            s.Write(bytes, 0, bytes.Length);
                        }
                    }
                }
            }
            catch { /* 单连接失败继续 */ }
        }
    }

    private static string Handle(string line)
    {
        try
        {
            var d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(line);
            if (d == null || !d.TryGetValue("cmd", out var c)) return "{\"err\":\"no cmd\"}";
            lock (Pending) Pending.Enqueue(d);
            return "{\"ok\":true}";
        }
        catch (Exception e) { return "{\"err\":\"" + e.Message.Replace("\"", "'") + "\"}"; }
    }

    public static void Apply()
    {
        if (!Enabled) return;
        while (true)
        {
            Dictionary<string, JsonElement>? d;
            lock (Pending) { if (Pending.Count == 0) return; d = Pending.Dequeue(); }
            try
            {
                switch (d["cmd"].GetString())
                {
                    case "key":
                        if (d.TryGetValue("act", out var a) && Enum.TryParse<Wanxiang.Core.GAct>(a.GetString(), out var act))
                            Wanxiang.Core.Input.InjectPress(act);
                        break;
                    case "walk":
                        if (d.TryGetValue("act", out var wa) && Enum.TryParse<Wanxiang.Core.GAct>(wa.GetString(), out var wAct)
                            && d.TryGetValue("steps", out var st2))
                            Wanxiang.Core.Input.InjectSteps(wAct, st2.GetInt32());
                        break;
                    case "screenshot":
                        var path = d.TryGetValue("path", out var p) ? p.GetString()! : "user://shot.png";
                        var img = Main.I.GetViewport().GetTexture()?.GetImage();
                        img?.SavePng(path);
                        GD.Print("[DBG] screenshot → " + path);
                        break;
                    case "state":
                        {
                            var sp = d.TryGetValue("path", out var sp2) ? sp2.GetString()! : "user://state.json";
                            var st = Main.I.State;
                            var dto = new Dictionary<string, object?>
                            {
                                ["map"] = st.Map, ["x"] = st.X, ["y"] = st.Y,
                                ["gold"] = st.Gold,
                                ["party"] = st.Party.ConvertAll(g => g.Name),
                                ["flags"] = new List<string>(st.Flags),
                                ["uiBlocked"] = Main.I.Ui.IsBlocked,
                            };
                            using var f = Godot.FileAccess.Open(sp, Godot.FileAccess.ModeFlags.Write);
                            var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
                            f?.StoreString(json);
                            GD.Print("[DBG] state → " + sp);
                            GD.Print("[DBG] STATEJSON " + json.Replace("\n", " "));
                            break;
                        }
                    case "entermap":
                        {
                            var mid = d.TryGetValue("map", out var m0) ? m0.GetString()! : "xuzhou_palace";
                            int ex = d.TryGetValue("x", out var x0) && x0.TryGetInt32(out var xv) ? xv : -1;
                            int ey = d.TryGetValue("y", out var y0) && y0.TryGetInt32(out var yv) ? yv : -1;
                            Main.I.EnterMap(mid, ex, ey);
                            GD.Print("[DBG] entermap " + mid + " " + ex + "," + ey);
                            break;
                        }
                    case "flush":
                        Wanxiang.Core.Input.ClearHeld();
                        GD.Print("[DBG] flush");
                        break;
                    case "flag":
                        {
                            var fn = d.TryGetValue("name", out var f0) ? f0.GetString()! : "";
                            if (fn.Length > 0) Main.I.State.AddFlag(fn);
                            GD.Print("[DBG] flag " + fn);
                            break;
                        }
                    case "quit":
                        Main.I.GetTree().Quit();
                        break;
                }
            }
            catch (Exception e) { GD.PrintErr("[DBG] " + e.Message); }
        }
    }
}