// MesenCapture — CL-167 ROM 资产采集器（成熟模拟器 Mesen2 内核驱动）
//
// 纪律（用户 2026-12-07 指令）：不复用自研 nesemu 的渲染/状态模型（已被指出有误），
// 一律以 MesenCore.dll（Mesen2 高精度 NES 内核）为权威真值源；所有素材由脚本从
// 本工具产出物转换，禁止手改。接口来源：Mesen2 源码 InteropDLL（__stdcall C ABI）。
//
// 用法：
//   dotnet run --project tools/mesen_capture -- --scene palace-spawn --out .tmp/mesen_out/palace
//
// 产出（与既存 nesemu dump 同格式，extract_rom_tiles.py / rom_fidelity_check.py 直接消费）：
//   chr.bin(8K) pal.txt nt0.csv nt1.csv nt0_attr.txt nt1_attr.txt oam.bin wram.bin meta.txt
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;

unsafe class Program
{
    const string Dll = "MesenCore.dll";
    const int CpuNes = 8;            // CpuType::Nes
    const int PpuFrameDone = 7;      // ConsoleNotificationType::PpuFrameDone
    // enum 值按 MesenCore.dll 2.1.1 实测内存尺寸签名定案（.tmp/mesen_sig 探针，2026-12-10）：
    // 46=0x800(6502内部RAM) 49=0x800(NT RAM/2KB) 51=0x100(OAM) 52=0x20(调色板) 54=0x2000(CHR-RAM)
    // 旧值 47 实测无效（GetMemorySize<=0），wram.bin 取错内存 ⇒ 修正为 46。
    const int MemNesWorkRam = 46;       // NesInternalRam（6502 $0000-$07FF），实测 0x800
    const int MemNesNametableRam = 49;  // NesSaveRam=48 之后
    const int MemNesSpriteRam = 51;     // NesMapperRam=50 之后
    const int MemNesPaletteRam = 53;    // NesSecondarySpriteRam=52 之后
    const int MemNesChrRam = 54;

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern uint GetMesenVersion();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void InitDll();
    [DllImport("kernel32.dll")] static extern nint GetConsoleWindow();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    static extern void InitializeEmu([MarshalAs(UnmanagedType.LPStr)] string homeFolder, nint windowHandle, nint viewerHandle,
        bool softwareRenderer, bool noAudio, bool noVideo, bool noInput);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    static extern bool LoadRom([MarshalAs(UnmanagedType.LPStr)] string filename, [MarshalAs(UnmanagedType.LPStr)] string? patchFile);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern bool IsRunning();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void Stop();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void LoadStateFile([MarshalAs(UnmanagedType.LPUTF8Str)] string filepath);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void SetKeyState(ushort scanCode, bool state);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void ResetKeyState();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void SetEmulationFlag(int flag, bool enabled);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void TakeScreenshot();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void InitializeDebugger();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern bool IsExecutionStopped();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void ResumeExecution();
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void SetBreakpoints(byte* bps, uint length);
    static unsafe void SetBreakpoints3(byte* a, byte* b, byte* c) { var buf = new byte[1028 * 3]; for (int i = 0; i < 1028; i++) { buf[i] = a[i]; buf[1028 + i] = b[i]; buf[2056 + i] = c[i]; } fixed (byte* p = buf) SetBreakpoints(p, 3); }
    static void W32b(byte[] arr, int off, int v) { BitConverter.GetBytes(v).CopyTo(arr, off); }
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void GetCpuState(byte* state, int cpuType);
    // 大结构按 sret/按值传址约定：C# 侧 byte[] + 手工指针（避开 fixed 结构体限制）
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern nint GetNesConfig(nint retBuf);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern void SetNesConfig(byte* cfg);

    // NesConfig 布局（SettingTypes.h）：Port1.Keys.Mapping1 起 @0；
    // KeyMapping 字段序 A/B/X/Y/L/R/Up/Down/Left/Right/Start/Select（u16）；
    // ControllerConfig = KeyMappingSet(988B) + Type(enum,int) → Port1.Type @988。
    const int CfgPort1Type = 988;
    const ushort KeyOffA = 0, KeyOffB = 2, KeyOffUp = 12, KeyOffDown = 14, KeyOffLeft = 16, KeyOffRight = 18, KeyOffStart = 20, KeyOffSelect = 22;
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    static extern void GetMemoryValues(int memType, uint start, uint end, byte* output);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    static extern void GetPpuState(byte* state, int cpuType);

    public delegate void NotifyCb(int type, nint param);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    static extern nint RegisterNotificationCallback(NotifyCb cb);

    static int _frames;
    static readonly NotifyCb _cb = (t, p) => { if (t == PpuFrameDone) Interlocked.Increment(ref _frames); };

    static readonly Dictionary<string, ushort> Keys = new();

    static int Main(string[] args)
    {
        string? scene = null, rom = null, home = "D:/Documents/Mesen2", outDir = null, loadState = null;
        int untilFrames = 0, spamEvery = 0, settle = 120;
        string spamKey = "A";
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--scene": scene = args[++i]; break;
                case "--rom": rom = args[++i]; break;
                case "--home": home = args[++i]; break;
                case "--out": outDir = args[++i]; break;
                case "--load-state": loadState = args[++i]; break;
                case "--frames": untilFrames = int.Parse(args[++i]); break;
                case "--spam": var s = args[++i].Split(":"); spamKey = s[0]; spamEvery = int.Parse(s[1]); break;
                case "--settle": settle = int.Parse(args[++i]); break;
            }
        }
        rom ??= FindRom();
        if (rom == null) { Console.Error.WriteLine("ROM not found (use --rom)"); return 2; }
        outDir ??= Path.Combine(".tmp", "mesen_out", scene ?? "boot");
        LoadKeys(home);
        uint ver = GetMesenVersion();
        Console.WriteLine("[mesen] version=" + ((ver >> 16) & 0xFF) + "." + ((ver >> 8) & 0xFF) + "." + (ver & 0xFF) + "  rom=" + Path.GetFileName(rom));
        InitDll();
                // 必须传非空窗口句柄，否则 InitializeEmu 不创建 keyManager（SetKeyState 成空操作）
        nint hwnd = GetConsoleWindow();
        InitializeEmu(home, hwnd, hwnd, false, true, true, false);
        SetupController();
        if (!LoadRom(rom, null)) { Console.Error.WriteLine("[mesen] LoadRom FAILED"); return 3; }
        RegisterNotificationCallback(_cb);
        Console.WriteLine("[mesen] running=" + IsRunning());
        int target = scene == "palace-spawn" ? 7200 : untilFrames;
        if (scene == "enter-city")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            Console.WriteLine("[ec] 出生框关闭=" + !HasDialogBox() + " 开始从王座一直往下");
            // 向南直到被挡（关羽挡路=scroll 冻住）
            string lastSig = "";
            for (int s = 0; s < 20; s++)
            {
                Press("Down", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var sig = NtHash();
                Console.WriteLine("[ec] 下" + s + " nt变化=" + (sig != lastSig) + " box=" + HasDialogBox());
                lastSig = sig;
            }
            // 与关羽对话收人：CL-223 用共享例程走完整段对话（文字稳定时 ↑ 选「是」再 A）
            RunDialogueUntilClosed(40, "ec");
            Console.WriteLine("[ec] 收人后 box=" + HasDialogBox());
            // 继续南下出宫抓市区：NT 变即 dump。
            // CL-223/224：出殿后还要继续向南很多步（宫殿第二页名表 scroll_y 到 480 才到南端），
            // 且中途可能再触发事件 —— 每步都要能应答对话。
            // CL-224：到 scroll_y >= 460 后改为左右横移（宫门横向通道），并继续南探，
            // 直到 scroll_y 不再变化（到底）或连续 20 步无变化（卡住）。
            string sig2 = NtHash();
            int dumped = 0;
            int sameCount = 0;
            string[] dirs = { "Down", "Down", "Down", "Down", "Right", "Down", "Down", "Left" };
            for (int s = 0; s < 260; s++)
            {
                var ps0 = ReadPpuState();
                int sy0 = ((ps0.vramAddr >> 5) & 0x1F) * 8 + ((ps0.vramAddr >> 11) & 1) * 240 + ((ps0.vramAddr >> 12) & 7);
                string d = sy0 >= 460 ? ((s / 4) % 2 == 0 ? "Right" : "Left") : dirs[s % dirs.Length];
                Press(d, 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                if (HasDialogBox()) { RunDialogueUntilClosed(30, "ecw"); }
                var sg = NtHash();
                var ps = ReadPpuState();
                int sy = ((ps.vramAddr >> 5) & 0x1F) * 8 + ((ps.vramAddr >> 11) & 1) * 240 + ((ps.vramAddr >> 12) & 7);
                if (sg != sig2)
                {
                    Dump(outDir + "/c" + s);
                    sig2 = sg;
                    dumped++;
                    sameCount = 0;
                    Console.WriteLine("[ec] c" + s + " dumped dir=" + d + " scroll=(" + ps.scrollX + "," + sy + ") nt_y_bit=" + ((ps.vramAddr >> 11) & 1));
                }
                else
                {
                    sameCount++;
                    if (s % 10 == 0 || sameCount % 20 == 0)
                        Console.WriteLine("[ec] step" + s + " dir=" + d + " scroll=(" + ps.scrollX + "," + sy + ") no-change x" + sameCount);
                }
                if (sameCount >= 60) { Console.WriteLine("[ec] 连续 60 步无变化，停止南探"); break; }
            }
            Console.WriteLine("[ec] done dumped=" + dumped);
            return 0;
        }
        if (scene == "state-load")
        {
            if (loadState == null || !File.Exists(loadState)) { Console.Error.WriteLine("[sl] state file missing: " + loadState); return 4; }
            LoadStateFile(loadState);
            Console.WriteLine("[sl] loaded state=" + loadState);
            for (int k = 0; k < 60; k++) Thread.Sleep(4);
            Dump(outDir + "/s0");
            var ps = ReadPpuState();
            int sy = ((ps.vramAddr >> 5) & 0x1F) * 8 + ((ps.vramAddr >> 11) & 1) * 240 + ((ps.vramAddr >> 12) & 7);
            Console.WriteLine("[sl] dumped v=" + ps.vramAddr.ToString("X4") + " scroll=(" + ps.scrollX + "," + sy + ")");
            return 0;
        }
        if (scene == "trace-map")
        {
            SetEmulationFlag(0x04, true);
            Console.WriteLine("[tm] 三点断点 + MaximumSpeed 已开");
            InitializeDebugger();
            Thread.Sleep(200);
            var bp = new byte[1028];
            void W32(int off, int v) { BitConverter.GetBytes(v).CopyTo(bp, off); }
            W32(0, 1); bp[4] = 8; W32(8, 8); W32(12, 4); W32(16, 0xD962); W32(20, 0xD962); bp[24] = 1;
            var bp2 = new byte[1028];
            for (int i = 0; i < 1028; i++) bp2[i] = bp[i];
            W32b(bp2, 0, 2); W32b(bp2, 16, 0xD96D); W32b(bp2, 20, 0xD96D);
            var bp3 = new byte[1028];
            for (int i = 0; i < 1028; i++) bp3[i] = bp[i];
            W32b(bp3, 0, 3); W32b(bp3, 16, 0xD9DB); W32b(bp3, 20, 0xD9DB);
            fixed (byte* pb = bp, pb2 = bp2, pb3 = bp3) SetBreakpoints3(pb, pb2, pb3);
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            int samples = 0;
            for (int i = 0; i < 2000 && samples < 40; i++)
            {
                if (IsExecutionStopped())
                {
                    samples++;
                    var cs = new byte[32];
                    fixed (byte* pc = cs) GetCpuState(pc, CpuNes);
                    ushort pcv = BitConverter.ToUInt16(cs, 16);
                    var w = ReadMem(MemNesWorkRam, 0x800);
                    Console.WriteLine("[tm] #" + samples + " PC=" + pcv.ToString("X4") + " A=" + cs[19].ToString("X2") +
                        " ZP: $0C=" + w[0x0C].ToString("X2") + " $0D=" + w[0x0D].ToString("X2") + " $0E=" + w[0x0E].ToString("X2") +
                        " $0F=" + w[0x0F].ToString("X2") + " $48=" + w[0x48].ToString("X2") + " $1D=" + w[0x1D].ToString("X2") + " ptr=$" + w[0].ToString("X2") + w[1].ToString("X2"));
                    ResumeExecution();
                }
                else Thread.Sleep(20);
            }
            Console.WriteLine("[tm] done samples=" + samples);
            return 0;
        }
        if (scene == "pos-anchor")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            // 出生位已知 (14,13)（宫殿 spawn）。向左点按一次=走一格
            for (int round = 0; round < 3; round++)
            {
                var a = ReadMem(MemNesWorkRam, 0x800);
                Press("Left", 8);
                for (int k = 0; k < 60; k++) Thread.Sleep(4);
                var b = ReadMem(MemNesWorkRam, 0x800);
                Console.WriteLine("[pa] round" + round + " diffs (delta 应为 ±1 格相关):");
                for (int i = 0; i < 0x800; i++)
                    if (a[i] != b[i])
                        Console.WriteLine("   off=$" + i.ToString("X4") + " " + a[i].ToString("X2") + "->" + b[i].ToString("X2") + " delta=" + ((sbyte)b[i] - (sbyte)a[i]));
            }
            Console.WriteLine("[pa] done");
            return 0;
        }
        if (scene == "y-scan")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            for (int i = 0; i < 14; i++) { Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4); }
            // Down 差分找 Y
            var a = ReadMem(MemNesWorkRam, 0x800);
            Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4);
            var b2 = ReadMem(MemNesWorkRam, 0x800);
            for (int i = 0; i < 0x800; i++) if (a[i] != b2[i]) Console.WriteLine("[ys] Down差分 off=$" + i.ToString("X4") + " " + a[i].ToString("X2") + "->" + b2[i].ToString("X2"));
            // 闭环横扫：X 反馈走位 + Down 试 + 只比 Down 差分里出现过的 Y 字节
            int yOff = -1;
            for (int i = 0; i < 0x800; i++) if (a[i] != b2[i] && i != 0) { yOff = i; break; }
            int x0 = ReadMem(MemNesWorkRam, 0x800)[0];
            for (int off = -24; off <= 24; off += 6)
            {
                int goalX = (x0 + off + 256) % 256;
                for (int g = 0; g < 12; g++)
                {
                    int cur = ReadMem(MemNesWorkRam, 0x800)[0];
                    int d = ((goalX - cur) + 128) % 256 - 128;
                    if (d == 0) break;
                    Press(d < 0 ? "Left" : "Right", 6);
                    for (int k = 0; k < 20; k++) Thread.Sleep(4);
                }
                var bf = ReadMem(MemNesWorkRam, 0x800);
                int yb = yOff >= 0 ? bf[yOff] : -1;
                Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var af = ReadMem(MemNesWorkRam, 0x800);
                int ya = yOff >= 0 ? af[yOff] : -1;
                Console.WriteLine("[ys] X=" + bf[0] + " Y=" + yb + " -> Down -> X=" + af[0] + " Y=" + ya + (yOff >= 0 && yb != ya ? "  **可通过**" : "  撞墙"));
            }
            Console.WriteLine("[ys] done");
            return 0;
        }
        if (scene == "scan-gate")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            for (int i = 0; i < 14; i++) { Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4); }
            var w0 = ReadMem(MemNesWorkRam, 0x800);
            int x0 = w0[0];
            Console.WriteLine("[sg] 城门 X=" + x0);
            // 从 -3 到 +3 逐位：走到该 X 偏移 → 按 Down → 看 WRAM $00 区与整块哈希是否变
            for (int off = -3; off <= 3; off++)
            {
                int cur = ReadMem(MemNesWorkRam, 0x800)[0];
                int delta = (x0 + off * 8) - cur;
                if (delta != 0) { Press(delta < 0 ? "Left" : "Right", Math.Abs(delta) / 2 + 6); for (int k = 0; k < 45; k++) Thread.Sleep(4); }
                var before = ReadMem(MemNesWorkRam, 0x800);
                string bh = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(before)).Substring(0, 8);
                Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var after = ReadMem(MemNesWorkRam, 0x800);
                string ah = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(after)).Substring(0, 8);
                Console.WriteLine("[sg] off=" + off + " X=" + before[0] + " -> Down -> X=" + after[0] + " hash " + bh + "->" + ah + (bh == ah ? " (无变化=撞墙)" : " (有变化=可通过!)"));
            }
            Console.WriteLine("[sg] done");
            return 0;
        }
        if (scene == "find-pos")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            for (int i = 0; i < 14; i++) { Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4); }
            var a = ReadMem(MemNesWorkRam, 0x800);
            Press("Left", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4);
            var b = ReadMem(MemNesWorkRam, 0x800);
            Press("Right", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4);
            var c = ReadMem(MemNesWorkRam, 0x800);
            for (int i = 0; i < 0x800; i++)
            {
                if (a[i] != b[i] || a[i] != c[i])
                    Console.WriteLine("[fp] off=$" + i.ToString("X4") + " a=" + a[i].ToString("X2") + " b(Left)=" + b[i].ToString("X2") + " c(Right)=" + c[i].ToString("X2"));
            }
            Console.WriteLine("[fp] done");
            return 0;
        }
        if (scene == "find-gate")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            // 下到城门（trace-walk 实测 14 步到 scroll 336 墙前）
            for (int i = 0; i < 14; i++) { Press("Down", 30); for (int k = 0; k < 45; k++) Thread.Sleep(4); }
            var w0 = ReadMem(MemNesWorkRam, 0x800);
            Console.WriteLine("[fg] 城门位 X=" + w0[0x33] + " Y=" + w0[0x41F]);
            // 各方向试探 3 步，看坐标是否变化
            foreach (var dir in new[] { "Down", "Right", "Left" })
            {
                for (int i = 0; i < 3; i++)
                {
                    Press(dir, 30);
                    for (int k = 0; k < 45; k++) Thread.Sleep(4);
                    var w = ReadMem(MemNesWorkRam, 0x800);
                    Console.WriteLine("[fg] " + dir + (i + 1) + " X=" + w[0x33] + " Y=" + w[0x41F] + " scrollY=" + ((ReadPpuState().vramAddr >> 5 & 0x1F) * 8 + ((ReadPpuState().vramAddr >> 11) & 1) * 240 + ((ReadPpuState().vramAddr >> 12) & 7)));
                }
            }
            Console.WriteLine("[fg] done");
            return 0;
        }
        if (scene == "gate-pass")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            void Step(string k, int n) { for (int i = 0; i < n; i++) { Press(k, 30); for (int q = 0; q < 45; q++) Thread.Sleep(4); } }
            Step("Down", 14);
            Console.WriteLine("[gp] 到城门 box=" + HasDialogBox());
            Step("Right", 3);
            // 对话：关羽在身侧 → CL-223 共享例程（文字稳定时 ↑ 选「是」再 A）
            RunDialogueUntilClosed(40, "gp");
            Console.WriteLine("[gp] 对话后 box=" + HasDialogBox());
            Step("Left", 3);
            // 南行抓市区：NT 变即 dump
            string sig = "";
            int dumped = 0;
            for (int s = 0; s < 30; s++)
            {
                Step("Down", 1);
                var sg = NtHash();
                if (sg != sig) { Dump(outDir + "/g" + s); sig = sg; dumped++; Console.WriteLine("[gp] g" + s + " dumped v=" + ReadPpuState().vramAddr.ToString("X4")); }
            }
            Console.WriteLine("[gp] done dumped=" + dumped);
            return 0;
        }
        if (scene == "trace-walk")
        {
            RunBootChain();
            int st = _frames;
            while (_frames < 7200) { if ((_frames - st) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            Console.WriteLine("[tw] 出生框关闭=" + !HasDialogBox());
            for (int s = 0; s < 30; s++)
            {
                Press("Down", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var ps = ReadPpuState();
                Console.WriteLine("[tw] step" + s + " scrollY=" + ((ps.vramAddr >> 5 & 0x1F) * 8 + ((ps.vramAddr >> 11) & 1) * 240 + ((ps.vramAddr >> 12) & 7)) + " box=" + HasDialogBox() + " oam=" + OamSig());
                if (HasDialogBox()) { for (int i = 0; i < 6; i++) { Press("A", 10); for (int k = 0; k < 150; k++) Thread.Sleep(4); } Console.WriteLine("[tw]   A×6后 box=" + HasDialogBox() + " oam=" + OamSig()); }
            }
            Console.WriteLine("[tw] done");
            return 0;
        }
        if (scene == "event-probe")
        {
            RunBootChain();
            int start = _frames;
            while (_frames < 7200) { if ((_frames - start) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++) { if (!HasDialogBox()) break; Press("A", 10); for (int k = 0; k < 120; k++) Thread.Sleep(4); }
            Console.WriteLine("[probe] 出生对话关闭=" + !HasDialogBox());
            // 南下一格一步走到事件框出现（FC 事件=踏步触发，最多 24 步）
            int hit = -1;
            for (int s = 0; s < 24; s++)
            {
                Press("Down", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                if (HasDialogBox()) { hit = s; Console.WriteLine("[probe] 事件触发于第 " + s + " 步 t=" + _frames); break; }
            }
            if (hit < 0) Console.WriteLine("[probe] 24 步内无事件框");
            // CL-223：共享例程走完整段对话（文字稳定时 ↑ 选「是」再 A）
            RunDialogueUntilClosed(40, "probe");
            Console.WriteLine("[probe] 结束 box=" + HasDialogBox() + " txthash=" + TextHash());
            Console.WriteLine("[probe] 结束 box=" + HasDialogBox() + " txthash=" + TextHash());
            return 0;
        }
        if (scene == "city-walk")
        {
            RunBootChain();
            int start = _frames;
            while (_frames < 7200) { if ((_frames - start) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            // 关掉出生对话框（OAM/NT 检测：0x7D 在 NT row18 col0 = 框左上角；FC 对话框需文字显示完再按 A）
            for (int i = 0; i < 24; i++)
            {
                if (!HasDialogBox()) break;
                Press("A", 8);
                for (int k = 0; k < 50; k++) Thread.Sleep(4);
            }
            Console.WriteLine("[city] dialog closed=" + !HasDialogBox());
            // 向南步行出宫：每步 Down 30 帧 + 34 帧滑行；NT 签名变化即 dump
            string lastSig = "";
            for (int step = 0; step < 70; step++)
            {
                // CL-169 教训：步行中按 A 会与关羽对话触发入队框（反复重开卡死）——走路绝不按 A
                // （出生对话框已在步行前统一关闭；此后有框=真事件，单独dump后由人工判读）
                Press("Down", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var sig = NtHash();
                if (sig != lastSig) { Dump(outDir + "/s" + step); lastSig = sig; Console.WriteLine("[city] s" + step + " dumped v=" + ReadPpuState().vramAddr.ToString("X4")); }
            }
            Console.WriteLine("[done] -> " + outDir);
            return 0;
        }
        if (scene == "world-map")
        {
            // CL-216：采世界地图（大事图）真实运行态 —— CHR-RAM + NT + OAM + 调色板。
            // 目的：作为静态解码的**运行态基准**，并暴露世界地图场景实际使用的 CHR 位图源。
            // 流程：序章 → 出宫 → 市区 → 第一章大地图。
            RunBootChain();
            int start = _frames;
            while (_frames < 7200)
            {
                if ((_frames - start) % 55 == 0) Press("A", 6);
                Thread.Sleep(4);
            }
            for (int i = 0; i < 24; i++)
            {
                if (!HasDialogBox()) break;
                Press("A", 10);
                for (int k = 0; k < 120; k++) Thread.Sleep(4);
            }
            Console.WriteLine("[wm] 序章结束，开始寻路大地图");
            string lastSig = "";
            int dumped = 0;
            void DumpIf(string tag)
            {
                var sg = NtHash();
                if (sg != lastSig)
                {
                    Dump(outDir + "/" + tag);
                    lastSig = sg;
                    dumped++;
                    var ps = ReadPpuState();
                    int sy = ((ps.vramAddr >> 5) & 0x1F) * 8 + ((ps.vramAddr >> 11) & 1) * 240 + ((ps.vramAddr >> 12) & 7);
                    Console.WriteLine("[wm] " + tag + " dumped v=" + ps.vramAddr.ToString("X4") +
                        " scroll=(" + ps.scrollX + "," + sy + ") oam=" + OamSig());
                }
            }
            void ClearDialogs(int rounds)
            {
                for (int i = 0; i < rounds; i++)
                {
                    if (!HasDialogBox()) break;
                    Press("A", 10);
                    for (int k = 0; k < 200; k++) Thread.Sleep(4);
                }
            }
            // 阶段 1：宫殿内向下探索（关羽事件在走廊，处置后继续南下出宫）
            for (int step = 0; step < 40; step++)
            {
                Press("Down", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                DumpIf("p" + step);
                ClearDialogs(10);
            }
            // 阶段 2：向右探索（出宫方向可能朝东），每步左右轮换扩大覆盖
            string[] dirs = { "Right", "Down", "Right", "Down", "Left", "Down" };
            for (int step = 0; step < 120; step++)
            {
                Press(dirs[step % dirs.Length], 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                DumpIf("e" + step);
                ClearDialogs(10);
            }
            Console.WriteLine("[wm] done dumped=" + dumped);
            return 0;
        }
        if (scene == "city-both")
        {
            // CL-203：市区南北全范围采集。
            // city-walk 只向南（出宫方向），漏掉市区北段（宫殿附近）。本 scene 先向南走到城南，
            // 再一路向北顶到地图北端，两个方向都按 NT 变化 dump，缝合即可覆盖整张图。
            RunBootChain();
            int start = _frames;
            while (_frames < 7200) { if ((_frames - start) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
            for (int i = 0; i < 24; i++)
            {
                if (!HasDialogBox()) break;
                Press("A", 8);
                for (int k = 0; k < 50; k++) Thread.Sleep(4);
            }
            Console.WriteLine("[cb] dialog closed=" + !HasDialogBox());
            string lastSig = "";
            int dumped = 0;
            // 阶段 1：向南 70 步（出宫 → 市区 → 城南）
            for (int step = 0; step < 70; step++)
            {
                Press("Down", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var sig = NtHash();
                if (sig != lastSig) { Dump(outDir + "/s" + step); lastSig = sig; dumped++; }
            }
            Console.WriteLine("[cb] 南向 dump=" + dumped + " vram=" + ReadPpuState().vramAddr.ToString("X4"));
            // 阶段 2：向北 90 步（城南 → 市区 → 宫殿附近 → 地图北端）
            int north = 0;
            for (int step = 0; step < 90; step++)
            {
                Press("Up", 30);
                for (int k = 0; k < 45; k++) Thread.Sleep(4);
                var sig = NtHash();
                if (sig != lastSig) { Dump(outDir + "/n" + step); lastSig = sig; dumped++; north++; }
            }
            Console.WriteLine("[cb] 北向 dump=" + north + " vram=" + ReadPpuState().vramAddr.ToString("X4") + " 总=" + dumped);
            Console.WriteLine("[done] -> " + outDir);
            return 0;
        }
        if (scene == "palace-spawn")
        {
            RunBootChain();
            // 序章 17 页需连打 A（cl35 链同参：每 55 帧一次）
            int start = _frames;
            while (_frames < 7200)
            {
                if ((_frames - start) % 55 == 0) Press("A", 6);
                Thread.Sleep(4);
            }
        }
        if (target > 0)
        {
            int start = _frames;
            while (_frames < target)
            {
                if (spamEvery > 0 && (_frames - start) % spamEvery == 0) Press(spamKey, 6);
                Thread.Sleep(4);
            }
        }
        for (int i = 0; i < settle; i++) Thread.Sleep(4);
        Console.WriteLine("[mesen] captured at frame=" + _frames);
        Dump(outDir);
        ResetKeyState();
        Stop();
        Thread.Sleep(300);
        Console.WriteLine("[done] -> " + outDir);
        return 0;
    }

    static void SetupController()
    {
        // 无头 InitDll/InitializeEmu 不加载 settings.json → Port1.Type 默认 None（无手柄，输入全丢）。
        // 此处以 C API 注入：Port1.Type=NesController(6) + P1 键位（WPF Key 值，KeyDefinitions.h）。
        var buf = new byte[16384];   // NesConfig 实宽 ~14.3KB（ControllerConfig×12=11952 + UserPalette[512] 等），16KB 防溢出
        var gh = GCHandle.Alloc(buf, GCHandleType.Pinned);
        try { GetNesConfig(gh.AddrOfPinnedObject()); } finally { gh.Free(); }
        fixed (byte* p = buf)
        {
            *(int*)(p + CfgPort1Type) = 6;
            *(ushort*)(p + KeyOffA) = 54; *(ushort*)(p + KeyOffB) = 53;
            *(ushort*)(p + KeyOffUp) = 66; *(ushort*)(p + KeyOffDown) = 62;
            *(ushort*)(p + KeyOffLeft) = 44; *(ushort*)(p + KeyOffRight) = 47;
            *(ushort*)(p + KeyOffStart) = 52; *(ushort*)(p + KeyOffSelect) = 64;
        }
        var gh2 = GCHandle.Alloc(buf, GCHandleType.Pinned);
        try { SetNesConfig((byte*)gh2.AddrOfPinnedObject()); } finally { gh2.Free(); }
        Console.WriteLine("[cfg] NesConfig: Port1.Type=NesController + P1 keys injected");
    }

    static void RunBootChainChecked()
    {
        (int f, string k, int hold)[] chain =
        {
            (489, "START", 6), (560, "A", 6), (620, "A", 6), (660, "A", 6), (710, "A", 6),
            (760, "A", 6), (810, "A", 6), (880, "START", 6), (960, "A", 6), (1040, "A", 6), (1120, "A", 6),
        };
        foreach (var (f, k, hold) in chain)
        {
            while (_frames < f) { if (IsExecutionStopped()) { DumpStopped(); return; } Thread.Sleep(2); }
            Press(k, hold);
        }
        int start = _frames;
        while (_frames < 1500) { if (IsExecutionStopped()) { DumpStopped(); return; } if ((_frames - start) % 55 == 0) Press("A", 6); Thread.Sleep(4); }
    }

    static void DumpStopped()
    {
        var cs = new byte[32];
        fixed (byte* pc = cs) GetCpuState(pc, CpuNes);
        ushort pcv = BitConverter.ToUInt16(cs, 16);
        var w = ReadMem(MemNesWorkRam, 0x800);
        Console.WriteLine("[tm] HIT PC=" + pcv.ToString("X4") + " A=" + cs[19].ToString("X2") +
            " ZP $0C=" + w[0x0C].ToString("X2") + " $0D=" + w[0x0D].ToString("X2") + " $0E=" + w[0x0E].ToString("X2") +
            " $0F=" + w[0x0F].ToString("X2") + " $1D=" + w[0x1D].ToString("X2") + " ptr=$" + w[0].ToString("X2") + w[1].ToString("X2"));
        ResumeExecution();
    }

    static void RunBootChain()
    {
        (int f, string k, int hold)[] chain =
        {
            (489, "START", 6), (560, "A", 6), (620, "A", 6), (660, "A", 6), (710, "A", 6),
            (760, "A", 6), (810, "A", 6), (880, "START", 6), (960, "A", 6), (1040, "A", 6), (1120, "A", 6),
        };
        foreach (var (f, k, hold) in chain)
        {
            while (_frames < f) Thread.Sleep(2);
            Press(k, hold);
        }
    }

    static void Press(string key, int holdFrames)
    {
        if (!Keys.TryGetValue(key, out var code) && !Keys.TryGetValue(char.ToUpper(key[0]) + key.Substring(1).ToLower(), out code)) { Console.Error.WriteLine("[warn] key " + key + " unbound"); return; }
        SetKeyState(code, true);
        int target = _frames + holdFrames;
        while (_frames < target) Thread.Sleep(2);
        SetKeyState(code, false);
    }

    static void LoadKeys(string home)
    {
        Keys["A"] = 54; Keys["B"] = 53; Keys["Up"] = 66; Keys["Down"] = 62;
        Keys["Left"] = 44; Keys["Right"] = 47; Keys["Start"] = 52; Keys["Select"] = 64;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(home, "settings.json")));
            JsonElement m1 = doc.RootElement.GetProperty("Nes").GetProperty("Port1").GetProperty("Mapping1");
            foreach (var name in new[] { "A", "B", "Up", "Down", "Left", "Right", "Start", "Select" })
                if (m1.TryGetProperty(name, out var v) && v.TryGetUInt16(out ushort code) && code != 0)
                    Keys[name] = code;
        }
        catch (Exception e) { Console.Error.WriteLine("[warn] settings.json keys fallback: " + e.Message); }
        Console.WriteLine("[keys] " + string.Join(" ", Keys.Select(kv => kv.Key + "=" + kv.Value)));
    }

    static string? FindRom()
    {
        // LPStr(ANSI) 编组中文路径不可靠（CL-167 实测 LoadRom=False）→ 复制到 ASCII 路径再用
        string src = Path.GetFullPath(Path.Combine(".rom-research", "roms", "吞食天地2 诸葛孔明传.nes"));
        string ascii = Path.GetFullPath(Path.Combine(".tmp", "rom_capture.nes"));
        if (File.Exists(src))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ascii)!);
            if (!File.Exists(ascii) || File.GetLastWriteTimeUtc(ascii) < File.GetLastWriteTimeUtc(src)) File.Copy(src, ascii, true);
            return ascii;
        }
        return File.Exists(ascii) ? ascii : null;
    }

    static byte[] ReadMem(int memType, uint size)
    {
        var buf = new byte[size];
        fixed (byte* p = buf) GetMemoryValues(memType, 0, size, p);
        return buf;
    }

    static (ushort vramAddr, byte scrollX, uint frameCount) ReadPpuState()
    {
        var buf = new byte[64];
        fixed (byte* p = buf) { GetPpuState(p, CpuNes); }
        ushort v = BitConverter.ToUInt16(buf, 48);   // VideoRamAddr@48（NesTypes.h:236）
        byte sx = buf[52];                           // ScrollX@52
        uint fc = BitConverter.ToUInt32(buf, 28);   // FrameCount@28
        return (v, sx, fc);
    }

    // PpuState 布局（Mesen2 NesTypes.h / UI/Interop/ConsoleState/NesState.cs 逐字段核对）：
    // StatusFlags(@0,3B) + Mask(@3,8B) → Control: BackgroundPatternAddr(u16)@11、
    // SpritePatternAddr(u16)@13、LargeSprites(bool)@21。W2 用真值 PT 位，不再让 Python 猜 ctrl&0x10。
    static (ushort bgPt, ushort spritePt, bool largeSprites) ReadPpuControl()
    {
        var buf = new byte[64];
        fixed (byte* p = buf) { GetPpuState(p, CpuNes); }
        return (BitConverter.ToUInt16(buf, 11), BitConverter.ToUInt16(buf, 13), buf[21] != 0);
    }

    // 是否框应答（CL-223）：原作该框是竖排两选项：上「是」下「否」
    // （assets/inputs/2026-12-07-nestopia-palace-guanyu-join-02.png，Codex 判读）。
    // 默认光标在下方「否」，此时按 A 会答否 -> 事件在触发格上循环重开、永远入不了队。
    // 修法：先按一次 ↑ 把光标移到「是」，再按 A。
    // 判定用两个**客观**信号（不依赖 HasDialogBox —— 它只查 NT col0 的 0x7D，实测会漏）：
    //   ① 文字区哈希稳定（打字机渲染完）；② NT0 里 0x7B 计数 >= 4（是否框的边框 tile）。
    static int ChoiceBoxCount()
    {
        var vram = ReadMem(MemNesNametableRam, 0x400);
        int n = 0;
        for (int i = 0; i < 0x400; i++) if (vram[i] == 0x7B) n++;
        return n;
    }

    // 是否框应答（CL-223）：原作该框是竖排两选项：上「是」下「否」
    // （assets/inputs/2026-12-07-nestopia-palace-guanyu-join-02.png，Codex 判读）。
    // 默认光标在下方「否」，此时按 A 会答否 -> 事件在触发格上循环重开、永远入不了队。
    // 修法：先按一次 ↑ 把光标移到「是」，再按 A。
    // 判定：**只靠「文字区哈希与上次采样相同」**（打字机渲染完 => 到了选择节点）。
    //   · 不再要求 0x7B 计数 —— 实测计数只有 0~1，按 ≥4 判定永远不会触发（假设错误）。
    //   · 普通对话页上 ↑ 是空操作、随后 A 照常翻页 ⇒ 无副作用；
    //   · 是否框页上 ↑ 把光标从「否」移到「是」，A 确认 ⇒ 事件完成。
    //
    // RunDialogueUntilClosed：把整段事件对话走完。
    //   · 文字在变（打字机）→ 等
    //   · 文字稳定（渲染完）→ ↑ + A（普通页=翻页；是否框页=选「是」并确认）
    //   · 连续 3 次没有对话框 => 事件结束
    static int RunDialogueUntilClosed(int maxRounds, string tag)
    {
        string prev = "";
        int closed = 0;
        for (int i = 0; i < maxRounds; i++)
        {
            bool box = HasDialogBox();
            string th = TextHash();
            Console.WriteLine("[" + tag + "] r" + i + " box=" + box + " txthash=" + th);
            if (!box)
            {
                if (++closed >= 3) { Console.WriteLine("[" + tag + "] 事件结束"); return i; }
            }
            else
            {
                closed = 0;
                if (prev.Length > 0 && th == prev)
                {
                    Console.WriteLine("[" + tag + "] 文字稳定 -> ↑ + A（选「是」）");
                    Press("Up", 8);
                    for (int k = 0; k < 30; k++) Thread.Sleep(4);
                    Press("A", 12);
                    for (int k = 0; k < 120; k++) Thread.Sleep(4);
                }
                else
                {
                    Press("A", 12);
                    for (int k = 0; k < 350; k++) Thread.Sleep(4);
                }
            }
            prev = TextHash();
        }
        Console.WriteLine("[" + tag + "] 达到上限 " + maxRounds + " 轮，box=" + HasDialogBox());
        return maxRounds;
    }

    static string TextHash()
    {
        var vram = ReadMem(MemNesNametableRam, 0x800);
        var seg = new byte[10 * 26];
        for (int ty = 18; ty < 28; ty++) for (int tx = 2; tx < 28; tx++) seg[(ty - 18) * 26 + (tx - 2)] = vram[ty * 32 + tx];
        return Convert.ToHexString(System.Security.Cryptography.MD5.HashData(seg)).Substring(0, 12);
    }

    static string OamSig()
    {
        var o = ReadMem(MemNesSpriteRam, 0x100);
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 6; i++) sb.Append(o[i * 4].ToString("X2") + o[i * 4 + 1].ToString("X2") + " ");
        return sb.ToString();
    }

    // 对话框检测（CL-223 修正）：旧版只查「NT0 col0 的 row17..26 是否有 0x7D」，
    // 而 0x7D 是**框角** tile，御前对话的框角不在那个位置 → 永远返回 false →
    // 「关闭对话」循环成了空操作 → 游戏一直停在脚本态（脚本态会吞掉全部方向输入）→ 探针走不动。
    // 修法：扫**整页 NT0** 找 0x7D。实测：普通宫殿帧 0x7D=0，事件帧 evp01 0x7D=2。
    static int DialogBoxCount()
    {
        var vram = ReadMem(MemNesNametableRam, 0x400);
        int n = 0;
        for (int i = 0; i < 0x400; i++) if (vram[i] == 0x7D) n++;
        return n;
    }

    static bool HasDialogBox()
    {
        return DialogBoxCount() > 0;
    }

    static string NtHash()
    {
        var vram = ReadMem(MemNesNametableRam, 0x800);
        var h = System.Security.Cryptography.MD5.HashData(vram);
        return Convert.ToHexString(h);
    }

    static void Dump(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var chr = ReadMem(MemNesChrRam, 0x2000);
        // CL-224：命名表 RAM 读 4KB（$2000-$2FFF = NT0..NT3）。scroll_y>240 时视口会落到
        // $2800（纵向第二页），只读 2KB 就没有那一页的瓦片；只读 0x800 会画错屏。
        // 另：命名表是 32x32 tile（1024B），旧版只写 30 行 => scroll_y>208 时底部缺行。
        var vram = ReadMem(MemNesNametableRam, 0x1000);
        var pal = ReadMem(MemNesPaletteRam, 0x20);
        var oam = ReadMem(MemNesSpriteRam, 0x100);
        var wram = ReadMem(MemNesWorkRam, 0x800);
        File.WriteAllBytes(Path.Combine(outDir, "chr.bin"), chr);
        File.WriteAllBytes(Path.Combine(outDir, "oam.bin"), oam);
        File.WriteAllBytes(Path.Combine(outDir, "wram.bin"), wram);
        File.WriteAllText(Path.Combine(outDir, "pal.txt"), string.Join(",", pal.Select(b => b.ToString("X02"))));
        for (int pg = 0; pg < 4; pg++)
        {
            var sb = new StringBuilder();
            for (int ty = 0; ty < 32; ty++)
            {
                for (int tx = 0; tx < 32; tx++)
                    sb.Append(vram[pg * 0x400 + ty * 32 + tx].ToString("X02")).Append(tx < 31 ? "," : "");
                sb.AppendLine();
            }
            File.WriteAllText(Path.Combine(outDir, "nt" + pg + ".csv"), sb.ToString());
            File.WriteAllText(Path.Combine(outDir, "nt" + pg + "_attr.txt"),
                string.Join(",", Enumerable.Range(0, 0x40).Select(i => vram[pg * 0x400 + 0x3C0 + i].ToString("X02"))));
        }
        var (v, sx, fc) = ReadPpuState();
        var (bgPt, spritePt, largeSprites) = ReadPpuControl();
        int fineY = (v >> 12) & 7, coarseY = (v >> 5) & 0x1F, ntY = (v >> 11) & 1;
        int sy = fineY + coarseY * 8 + ntY * 240;
        File.WriteAllText(Path.Combine(outDir, "meta.txt"),
            "frame=" + fc + " callback_frames=" + _frames + " scroll=(" + sx + "," + sy + ") vram_v=" + v.ToString("X4") +
            " nt_y_bit=" + ntY + " mirror=horizontal" +
            " ctrl=" + ((spritePt != 0 ? 0x08 : 0) | (bgPt != 0 ? 0x10 : 0) | (largeSprites ? 0x20 : 0)).ToString("X2") +
            " bg_pt=" + bgPt.ToString("X4") + " sprite_pt=" + spritePt.ToString("X4") + " large_sprites=" + (largeSprites ? "1" : "0"));
        Console.WriteLine("[ppu] v=" + v.ToString("X4") + " scrollX=" + sx + " scrollY=" + sy + " frameCount=" + fc);
        try { TakeScreenshot(); Console.WriteLine("[ppu] screenshot requested"); }
        catch (Exception e) { Console.Error.WriteLine("[warn] screenshot: " + e.Message); }
    }
}
