using System;

namespace Tstd.Core;

/// <summary>
/// 捏脸参数纯操作（F3·可 selftest 的域逻辑）：16 维字段描述表 + 逐字段调整 + 枚举循环 + 种子随机。
/// 与 UI（FcFaceCreator）分离：本类无 Godot 依赖，selftest 直接覆盖边界。
/// 设计基准：docs/05-方案/捏脸系统设计方案.md v1.1 §4。
/// </summary>
public static class FaceParamOps
{
    public enum Kind { Int, Bool, Text, Enum }

    /// <summary>字段描述：Name=FaceParam 属性名；Kind=连续/枚举；Min/Max 值域；Step 连续参步长；Labels 枚举项名（空=连续参两端名）。</summary>
    public readonly record struct Field(string Name, string Label, Kind Kind, int Min, int Max, int Step, string[] Options);

    // 16 维字段表（顺序即 UI 分组行序；连续参 Step=5，枚举参 Left/Right 循环）
    public static readonly Field[] Fields =
    {
        new("FaceW",        "脸宽",   Kind.Int, 0, 100, 5, new[]{ "圆脸", "方脸" }),
        new("FaceLen",      "脸长",   Kind.Int, 0, 100, 5, new[]{ "短脸", "长脸" }),
        new("Chin",         "下巴",   Kind.Int, 0, 100, 5, new[]{ "圆颌", "尖颌" }),
        new("Skin",         "面色",   Kind.Enum, 0, 3, 1, new[]{ "冠玉", "重枣", "黑红", "苍老" }),
        new("Eye",          "眼型",   Kind.Enum, 0, 4, 1, new[]{ "杏核", "丹凤", "环眼", "细老", "柔和" }),
        new("EyeSize",      "眼大小", Kind.Int, 0, 100, 5, new[]{ "小", "大" }),
        new("Brow",         "眉型",   Kind.Enum, 0, 4, 1, new[]{ "浓眉", "怒眉", "长眉", "白眉", "柳眉" }),
        new("Nose",         "鼻型",   Kind.Enum, 0, 2, 1, new[]{ "直鼻", "宽鼻", "掀鼻" }),
        new("Mouth",        "口型",   Kind.Enum, 0, 3, 1, new[]{ "抿嘴", "吼口", "微笑", "紧闭" }),
        new("Beard",        "须型",   Kind.Enum, 0, 6, 1, new[]{ "无", "髯须", "三缕", "长髯五绺", "络腮", "苍髯", "短髯" }),
        new("BeardDensity", "须密度", Kind.Int, 0, 100, 5, new[]{ "疏", "密" }),
        new("Hair",         "发式",   Kind.Enum, 0, 4, 1, new[]{ "束发", "散发", "苍发", "巾帼", "光头" }),
        new("Helm",         "冠盔",   Kind.Enum, 0, 7, 1, new[]{ "无冠", "金箍冠", "黑缨盔", "纶巾", "银盔", "狮盔", "苍巾", "绿巾" }),
        new("Armor",        "袍甲",   Kind.Enum, 0, 6, 1, new[]{ "白袍银甲", "蓝甲", "绿甲", "米甲", "文袍", "鹤氅", "黑袍" }),
        new("Trim",         "边饰",   Kind.Enum, 0, 3, 1, new[]{ "金饰", "银饰", "红饰", "无饰" }),
        new("Weapon",       "兵器",   Kind.Enum, 0, 7, 1, new[]{ "无", "大刀", "长枪", "羽扇", "双股剑", "丈八蛇矛", "青龙刀", "亮银枪" }),
    };

    /// <summary>UI 分页（序即页序；每页字段名列表，显式列出防漂移）。</summary>
    public static readonly string[][] Pages =
    {
        new[]{ "FaceW", "FaceLen", "Chin" },
        new[]{ "Skin" },
        new[]{ "Eye", "EyeSize", "Brow", "Nose", "Mouth" },
        new[]{ "Beard", "BeardDensity" },
        new[]{ "Hair", "Helm" },
        new[]{ "Armor", "Trim", "Weapon" },
    };

    public static readonly string[] PageNames = { "脸型", "面色", "五官", "须", "须发冠", "袍甲武器" };

    public static Field FieldOf(string name)
    {
        foreach (var f in Fields) if (f.Name == name) return f;
        throw new ArgumentException("未知捏脸字段: " + name);
    }

    public static int Get(FaceParam p, string name) => name switch
    {
        "FaceW" => p.FaceW, "FaceLen" => p.FaceLen, "Chin" => p.Chin,
        "Skin" => p.Skin, "Eye" => p.Eye, "EyeSize" => p.EyeSize,
        "Brow" => p.Brow, "Nose" => p.Nose, "Mouth" => p.Mouth,
        "Beard" => p.Beard, "BeardDensity" => p.BeardDensity,
        "Hair" => p.Hair, "Helm" => p.Helm,
        "Armor" => p.Armor, "Trim" => p.Trim, "Weapon" => p.Weapon,
        _ => throw new ArgumentException("未知捏脸字段: " + name),
    };

    public static void Set(FaceParam p, string name, int v)
    {
        switch (name)
        {
            case "FaceW": p.FaceW = v; break;
            case "FaceLen": p.FaceLen = v; break;
            case "Chin": p.Chin = v; break;
            case "Skin": p.Skin = v; break;
            case "Eye": p.Eye = v; break;
            case "EyeSize": p.EyeSize = v; break;
            case "Brow": p.Brow = v; break;
            case "Nose": p.Nose = v; break;
            case "Mouth": p.Mouth = v; break;
            case "Beard": p.Beard = v; break;
            case "BeardDensity": p.BeardDensity = v; break;
            case "Hair": p.Hair = v; break;
            case "Helm": p.Helm = v; break;
            case "Armor": p.Armor = v; break;
            case "Trim": p.Trim = v; break;
            case "Weapon": p.Weapon = v; break;
            default: throw new ArgumentException("未知捏脸字段: " + name);
        }
    }

    /// <summary>调整一个字段：连续参 ±Step 钳制值域；枚举参 ±1 循环。返回调整后值。</summary>
    public static int Adjust(FaceParam p, string name, int dir)
    {
        var f = FieldOf(name);
        int v = Get(p, name);
        int nv = f.Kind == Kind.Enum
            ? f.Min + ((v - f.Min + dir) % (f.Max - f.Min + 1) + (f.Max - f.Min + 1)) % (f.Max - f.Min + 1)
            : Math.Clamp(v + dir * f.Step, f.Min, f.Max);
        Set(p, name, nv);
        p.Clamp();
        return nv;
    }

    /// <summary>字段显示值：枚举参=项名；连续参=数值。</summary>
    public static string Display(Field f, int v)
        => f.Kind == Kind.Enum ? f.Options[Math.Clamp(v - f.Min, 0, f.Options.Length - 1)] : v.ToString();

    /// <summary>种子随机（同 seed 同产物，可 selftest 复现）：连续参取 0..100 五档之一，枚举参全域均匀。</summary>
    public static void Random(FaceParam p, int seed)
    {
        var r = new Random(seed);
        foreach (var f in Fields)
        {
            int v = f.Kind == Kind.Enum
                ? r.Next(f.Min, f.Max + 1)
                : (r.Next(0, 21) * 5);   // 0,5,...,100 共 21 档
            Set(p, f.Name, v);
        }
        p.Clamp();
    }
}
