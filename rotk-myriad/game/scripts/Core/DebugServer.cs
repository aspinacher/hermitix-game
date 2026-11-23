using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 本地调试服务（仅 127.0.0.1:7777）：外部脚本经 TCP 注入按键/截屏/查状态——不占用真实键盘。
/// 协议：每行一个 JSON 命令，逐行应答。
///   {"cmd":"key","act":"Confirm"}          注入一次动作（Up/Down/Left/Right/Confirm/Cancel/Menu）
///   {"cmd":"walk","act":"Up","steps":8}    注入 n 帧按住（移动通道）
///   {"cmd":"screenshot","path":"user://x.png"}  主线程截屏落盘
///   {"cmd":"state","path":"user://state.json"}  导出当前状态（Map/Chapter/Gold/Flags/Party）
///   {"cmd":"quit"}                          退出游戏
/// 网络线程只收命令入队；执行由主线程每帧 Apply() 完成（场景树操作必须主线程）。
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
            GameLog.Log("DebugServer 监听 127.0.0.1:" + port);
        }
        catch (System.Exception e) { GameLog.Log("DebugServer 启动失败: " + e.Message); }
    }

    private static void AcceptLoop()
    {
        var buf = new byte[65536];
        while (true)
        {
            TcpClient client;
            try { client = _listener!.AcceptTcpClient(); }
            catch { return; }
            try
            {
                using (client)
                using (var s = client.GetStream())
                {
                    var sb = new StringBuilder();
                    var buf2 = new byte[65536];
                    int n;
                    while ((n = s.Read(buf2, 0, buf2.Length)) > 0)
                    {
                        sb.Append(Encoding.UTF8.GetString(buf2, 0, n));
                        string acc = sb.ToString();
                        int idx;
                        while ((idx = acc.IndexOf('\n')) >= 0)
                        {
                            var line = acc.Substring(0, idx).Trim();
                            acc = acc.Substring(idx + 1);
                            if (line.Length == 0) continue;
                            var bytes = Encoding.UTF8.GetBytes(Handle(line) + "\n");
                            s.Write(bytes, 0, bytes.Length);
                        }
                        sb.Clear().Append(acc);
                    }
                }
            }
            catch { /* 单连接失败继续下一轮 */ }
        }
    }

    private static string Handle(string line)
    {
        try
        {
            var d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(line);
            if (d == null || !d.TryGetValue("cmd", out var c)) return "{\"err\":\"no cmd\"}";
            lock (Pending) Pending.Enqueue(d);
            return "{\"ok\":true,\"queued\":" + JsonSerializer.Serialize(c.GetString() ?? "") + "}";
        }
        catch (System.Exception e) { return "{\"err\":\"" + e.Message.Replace("\"", "'") + "\"}"; }
    }

    /// 主线程每帧调用：执行已入队命令（场景树操作安全）。
    public static void Apply()
    {
        if (!Enabled) return;
        while (true)
        {
            Dictionary<string, JsonElement>? d;
            lock (Pending) { if (Pending.Count == 0) return; d = Pending.Dequeue(); }
            try
            {
                var cmd = d["cmd"].GetString();
                switch (cmd)
                {
                    case "key":
                        if (d.TryGetValue("act", out var a) && System.Enum.TryParse(a.GetString(), out GAct act))
                        {
                            GameInput.InjectPress(act);
                            GameLog.Verbose("DBG key " + act);
                        }
                        break;
                    case "walk":
                        if (d.TryGetValue("act", out var wa) && System.Enum.TryParse(wa.GetString(), out GAct wAct)
                            && d.TryGetValue("steps", out var st2))
                        {
                            GameInput.InjectSteps(wAct, st2.GetInt32());
                            GameLog.Verbose("DBG walk " + wAct + " x" + st2.GetInt32());
                        }
                        break;
                    case "screenshot":
                    {
                        var path = d.TryGetValue("path", out var p) ? p.GetString()! : "user://shot_api.png";
                        var img = Main.I.GetViewport().GetTexture().GetImage();
                        img.SavePng(path);
                        GameLog.Log("DBG screenshot → " + path);
                        break;
                    }
                    case "state":
                    {
                        var path = d.TryGetValue("path", out var p) ? p.GetString()! : "user://state.json";
                        var st = Main.I.State;
                        var dto = new Dictionary<string, object?>
                        {
                            ["map"] = st.Map, ["x"] = st.X, ["y"] = st.Y,
                            ["chapter"] = st.Chapter, ["gold"] = st.Gold,
                            ["party"] = st.Party.ConvertAll(g => g.Def.Name),
                            ["flags"] = new List<string>(st.Flags),
                        };
                        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
                        f?.StoreString(JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true }));
                        GameLog.Log("DBG state → " + path);
                        break;
                    }
                    case "quit":
                        GameLog.Log("DBG quit（API 请求）");
                        Main.I.GetTree().Quit();
                        break;
                }
            }
            catch (System.Exception e) { GameLog.Log("DBG 命令执行失败: " + e.Message); }
        }
    }
}
