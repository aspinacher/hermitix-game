using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Tstd.Core;

/// <summary>
/// 记录码（Record Code）：存档的对外标识 —— 4 位大写十六进制。
///
/// 设计要点（一周目 · 复刻原版《吞食天地2》记录码交互形态，编码算法为本作原创）：
///   · 码是「状态」的确定性摘要，不是独立存储的字段 —— 因此不改 SaveData / SaveVersion。
///   · 同一状态永远得到同一码；跨会话稳定（摘要输入全部取自确定性字段，无随机数/时间戳）。
///   · GameState 与 SaveData 两条路径必须算出同一码 —— 扫描存档槽时无需实例化完整游戏态。
///   · 末位为前 3 位的校验和（手抄码可自查）：第 4 位 = (第1位 + 第2位 + 第3位) mod 16。
///
/// 编码算法（摘要字段顺序即文档口径）：
///   ① 摘要串 = "RC1" + 章节号 + 地图 id + X + Y + 阵营(id,等级·排序) + 金钱 + 兵粮
///              + 已学兵法(排序) + 旗标集合(排序后哈希·8 位十六进制)
///      —— 字段以 U+0001 分隔；阵营内 (id,等级) 以 U+0002 分隔；每个列表前置元素个数。
///   ② hash32 = FNV-1a 32 位（offset basis 2166136261，prime 16777619），输入为摘要串的 UTF-8 字节。
///   ③ 取 4 字节 b0(高)..b3(低)；b0 ← b0 XOR b3（末字节并入首字节，使 32 位全部参与）。
///   ④ 前 3 位 = b0&amp;0xF, b1&amp;0xF, b2&amp;0xF；第 4 位 = (b0 + b1 + b2) mod 16
///      （高半字节是 16 的倍数，故该值 ≡ 前 3 位数值之和 mod 16，玩家可手算自查）；
///      输出 4 个大写十六进制字符 0-9A-F。
/// </summary>
public static class RecordCode
{
    /// <summary>记录码位数（恒为 4）。</summary>
    public const int Length = 4;

    /// <summary>FNV-1a 32 位 offset basis（2166136261 = 0x811C9DC5）。</summary>
    private const uint FnvOffsetBasis = 2166136261u;

    /// <summary>FNV-1a 32 位 prime（16777619 = 0x01000193）。</summary>
    private const uint FnvPrime = 16777619u;

    /// <summary>大写十六进制字符表。</summary>
    private const string HexDigits = "0123456789ABCDEF";

    /// <summary>字段分隔符（U+0001，不会出现在 id/旗标等字段里）。</summary>
    private const char FieldSep = '';

    /// <summary>列表元素分隔符（U+0002）。</summary>
    private const char ItemSep = '';

    /// <summary>
    /// FC 原版 6 组合法码（bank 0x22 CPU $9D2A 起、每组 4 字节、文件 0x45D3A）。
    /// 本作重制后无对应存档 —— 玩家输入这些码时给出「原版记录码，无法读取」提示。
    /// 字符串为 4 字节的十六进制连写（例："14 42 46 0A" → "1442460A"）。
    /// </summary>
    private static readonly string[] LegacyByteCodes =
    {
        "1442460A", // 14 42 46 0A（原版新局码）
        "1A133C10", // 1A 13 3C 10
        "8898AABD", // 88 98 AA BD
        "4D9EAAA9", // 4D 9E AA A9
        "508D4065", // 50 8D 40 65
        "EE8065A9", // EE 80 65 A9
    };

    /// <summary>
    /// 原版码在「本作 4 位输入域」中的形态：每字节取低半字节（4 字节 → 4 位十六进制）。
    /// 例："1442460A" → "426A"。
    /// </summary>
    private static readonly string[] LegacyProjections = BuildLegacyProjections();

    /// <summary>
    /// 本作可输入形态的原版 6 组码（大写十六进制，4 位）。
    /// </summary>
    public static IReadOnlyList<string> LegacyCodes => LegacyProjections;

    /// <summary>由 GameState 计算记录码（当前局内状态）。</summary>
    public static string Encode(GameState st)
    {
        var party = new List<(string Id, int Level)>();
        foreach (var g in st.Party ?? Enumerable.Empty<GeneralState>())
            party.Add((g?.Id ?? "", g?.Level ?? 0));
        return EncodeDigest(BuildDigest(
            st.Chapter, st.Map, st.X, st.Y, party, st.Gold, st.Provisions,
            st.LearnedTactics, st.Flags));
    }

    /// <summary>由存档数据计算记录码（扫描存档槽时用，无需实例化完整游戏态）。</summary>
    public static string Encode(SaveData sd)
    {
        var party = new List<(string Id, int Level)>();
        foreach (var g in sd.Party ?? Enumerable.Empty<SaveGeneral>())
            party.Add((g?.Id ?? "", g?.Level ?? 0));
        return EncodeDigest(BuildDigest(
            sd.Chapter, sd.Map, sd.X, sd.Y, party, sd.Gold, sd.Provisions,
            sd.LearnedTactics, sd.Flags));
    }

    /// <summary>
    /// 格式校验：恰好 4 位、每位均为十六进制字符（0-9A-F，不区分大小写）。
    /// 不校验校验位（校验位自洽性由编码算法保证；格式合法但校验位错的码只会「查无此档」）。
    /// </summary>
    public static bool IsValidFormat(string code)
    {
        if (string.IsNullOrEmpty(code) || code.Length != Length) return false;
        foreach (char c in code)
            if (!IsHexDigit(c)) return false;
        return true;
    }

    /// <summary>
    /// 校验位自洽检查：第 4 位是否等于前 3 位数值之和 mod 16。
    /// 自产码必然满足；不满足说明是手抄错位或他处抄来的码。
    /// </summary>
    public static bool IsChecksumValid(string code)
    {
        if (!IsValidFormat(code)) return false;
        int sum = HexValue(code[0]) + HexValue(code[1]) + HexValue(code[2]);
        return sum % 16 == HexValue(code[3]);
    }

    /// <summary>
    /// 是否为 FC 原版记录码。接受三种写法（比较前统一去分隔符并转大写）：
    ///   · 原版 4 字节十六进制连写（8 位）："1442460A"
    ///   · 带分隔符写法："14 42 46 0A" / "14-42-46-0A"
    ///   · 本作 4 位输入域形态（每字节低半字节）："426A"
    /// </summary>
    public static bool IsLegacyCode(string code)
    {
        if (string.IsNullOrEmpty(code)) return false;
        string norm = NormalizeLegacy(code);
        foreach (string p in LegacyProjections)
            if (norm == p) return true;
        foreach (string b in LegacyByteCodes)
            if (norm == b) return true;
        return false;
    }

    /// <summary>
    /// 是否为第 1 组原版码（新局码，正本标注「新局」）——D-07 §5.1：命中即新开局
    /// （其余 5 组目标态未载明，走「暂不可读取」提示，不得虚构加载效果）。
    /// </summary>
    public static bool IsNewGameCode(string code)
    {
        if (string.IsNullOrEmpty(code)) return false;
        string norm = NormalizeLegacy(code);
        return norm == LegacyProjections[0] || norm == LegacyByteCodes[0];
    }

    /// <summary>
    /// 扫描 4 个存档槽（slot1/slot2/slot3/quick），各自算码比对。
    /// 命中返回该槽路径（user://saves/slotN.json 或 user://saves/quick.json），未命中返回 null。
    /// 读档失败（文件缺失/损坏/版本异常）的槽跳过。
    /// </summary>
    public static string? FindSlotByCode(string code)
    {
        if (!IsValidFormat(code)) return null;
        string want = code.ToUpperInvariant();
        foreach (string path in SlotPaths())
        {
            var sd = SaveLoad.Load(path);
            if (sd == null) continue;
            if (string.Equals(Encode(sd), want, StringComparison.Ordinal)) return path;
        }
        return null;
    }

    /// <summary>参与扫描的 4 个存档槽路径（顺序固定：slot1 → slot2 → slot3 → quick）。</summary>
    public static IReadOnlyList<string> SlotPaths() => new[]
    {
        SaveLoad.SlotPath(1), SaveLoad.SlotPath(2), SaveLoad.SlotPath(3), SaveLoad.QuickPath
    };

    // ===== 内部实现 =====

    /// <summary>摘要串 → FNV-1a 32 位 → 4 位十六进制码。</summary>
    private static string EncodeDigest(string digest)
    {
        uint h = Fnv1a32(Encoding.UTF8.GetBytes(digest));
        byte b0 = (byte)(h >> 24);
        byte b1 = (byte)(h >> 16);
        byte b2 = (byte)(h >> 8);
        byte b3 = (byte)h;
        b0 = (byte)(b0 ^ b3);   // 末字节并入首字节：32 位哈希全部参与码值
        int d0 = b0 & 0x0F;
        int d1 = b1 & 0x0F;
        int d2 = b2 & 0x0F;
        int d3 = (b0 + b1 + b2) % 16;   // ≡ (d0 + d1 + d2) % 16（高半字节是 16 的倍数）
        return new string(new[] { HexDigits[d0], HexDigits[d1], HexDigits[d2], HexDigits[d3] });
    }

    /// <summary>摘要串构造：字段顺序固定（见类注释 ①），一切集合先排序以保证确定性。</summary>
    private static string BuildDigest(
        int chapter, string map, int x, int y,
        List<(string Id, int Level)> party,
        int gold, int provisions,
        IEnumerable<string> tactics, IEnumerable<string> flags)
    {
        var sb = new StringBuilder();
        sb.Append("RC1").Append(FieldSep);
        sb.Append(chapter.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);
        sb.Append(map ?? "").Append(FieldSep);
        sb.Append(x.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);
        sb.Append(y.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);

        // 阵营：按 (id, level) 排序（命名元组，避免 Item1/Item2 匿名访问）
        var ps = party
            .Select(p => (Id: p.Id ?? "", Level: p.Level))
            .OrderBy(p => p.Id, StringComparer.Ordinal)
            .ThenBy(p => p.Level)
            .ToList();
        sb.Append(ps.Count.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);
        foreach (var p in ps)
            sb.Append(p.Id).Append(ItemSep).Append(p.Level.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);

        sb.Append(gold.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);
        sb.Append(provisions.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);

        // 已学兵法：去重 + 序数排序
        var ts = (tactics ?? Enumerable.Empty<string>())
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();
        sb.Append(ts.Count.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);
        foreach (var t in ts) sb.Append(t).Append(FieldSep);

        // 旗标集合：排序后单独哈希（8 位十六进制）
        sb.Append(HashFlags(flags).ToString("X8")).Append(FieldSep);
        return sb.ToString();
    }

    /// <summary>旗标集合哈希：去重 + 序数排序后逐个入 FNV-1a（元素以 U+0001 结尾，个数前置）。</summary>
    private static uint HashFlags(IEnumerable<string> flags)
    {
        var fs = (flags ?? Enumerable.Empty<string>())
            .Where(f => f != null)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        var sb = new StringBuilder();
        sb.Append("F1").Append(FieldSep);
        sb.Append(fs.Count.ToString(CultureInfo.InvariantCulture)).Append(FieldSep);
        foreach (var f in fs) sb.Append(f).Append(FieldSep);
        return Fnv1a32(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    /// <summary>FNV-1a 32 位哈希（自实现，不引第三方）。</summary>
    private static uint Fnv1a32(byte[] data)
    {
        uint h = FnvOffsetBasis;
        foreach (byte b in data)
        {
            h ^= b;
            h *= FnvPrime;
        }
        return h;
    }

    /// <summary>原版 4 字节码 → 本作 4 位形态（每字节取低半字节）。</summary>
    private static string[] BuildLegacyProjections()
    {
        var res = new string[LegacyByteCodes.Length];
        for (int i = 0; i < LegacyByteCodes.Length; i++)
        {
            string b = LegacyByteCodes[i];
            var sb = new StringBuilder(Length);
            for (int k = 0; k < Length; k++) sb.Append(b[k * 2 + 1]);
            res[i] = sb.ToString();
        }
        return res;
    }

    /// <summary>原版码比较用的归一化：转大写、剔除空格/连字符/下划线。</summary>
    private static string NormalizeLegacy(string code)
    {
        var sb = new StringBuilder(code.Length);
        foreach (char c in code)
        {
            if (c == ' ' || c == '-' || c == '_') continue;
            sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    private static bool IsHexDigit(char c) =>
        (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');

    private static int HexValue(char c)
    {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'A' && c <= 'F') return c - 'A' + 10;
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        return 0;
    }
}
