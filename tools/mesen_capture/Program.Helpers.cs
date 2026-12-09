// MesenCapture 辅助方法（从 Program.cs 拆出，规则22 单文件<=800行）
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Threading;
using System.Text.Json;

unsafe partial class Program
{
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
