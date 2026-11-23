using System;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// <summary>
/// 捏脸参数模型（角色 DNA·F1）：16 维参数 + JSON 序列化 + 种子随机 + 名家种子预设。
/// 设计基准：docs/05-方案/捏脸系统设计方案.md v1.0（行业参考=V-ktor 组件切换/Grumoth 数据驱动/LPC 分层）。
/// 参数全部走整数域（可 JSON、可比对、可复现）；渲染由 Tstd.Scenes.FaceGen 参数化完成。
/// </summary>
public class FaceParam
{
    // ===== 身份 ===== 
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    // ===== 脸型（0..100 连续）=====
    public int FaceW { get; set; } = 50;     // 宽（圆→方）
    public int FaceLen { get; set; } = 50;   // 长（短→长）
    public int Chin { get; set; } = 50;      // 下巴（圆颌→尖颌）

    // ===== 面色 ===== 
    public int Skin { get; set; }            // 0 冠玉 1 重枣 2 黑红 3 苍老

    // ===== 五官 ===== 
    public int Eye { get; set; }             // 0 杏核 1 丹凤 2 环眼 3 细老 4 柔和
    public int EyeSize { get; set; } = 50;   // 眼大小
    public int Brow { get; set; }            // 0 浓眉 1 怒眉 2 长眉 3 白眉 4 柳眉
    public int Nose { get; set; }            // 0 直鼻 1 宽鼻 2 掀鼻
    public int Mouth { get; set; }           // 0 抿嘴 1 吼口 2 微笑 3 紧闭

    // ===== 须 ===== 
    public int Beard { get; set; }           // 0 无 1 髯须 2 三缕 3 长髯五绺 4 络腮 5 苍髯 6 短髯
    public int BeardDensity { get; set; } = 50;

    // ===== 须发冠 ===== 
    public int Hair { get; set; }            // 0 束发 1 散发 2 苍发 3 巾帼 4 光头
    public int Helm { get; set; }            // 0 无冠 1 金箍冠 2 黑缨盔 3 纶巾 4 银盔 5 狮盔 6 苍巾 7 绿巾

    // ===== 袍甲 ===== 
    public int Armor { get; set; }           // 0 白袍银甲 1 蓝甲 2 绿甲 3 米甲 4 文袍 5 鹤氅 6 黑袍
    public int Trim { get; set; }            // 0 金饰 1 银饰 2 红饰 3 无饰

    // ===== 武器 ===== 
    public int Weapon { get; set; }          // 0 无 1 大刀 2 长枪 3 羽扇 4 双股剑 5 丈八蛇矛 6 青龙刀 7 亮银枪

    // ===== 装备显隐（F7·每槽可选显示装备外形/显示素体皮肤）=====
    public bool HelmOn { get; set; } = true;    // 盔冠：true=显示冠盔外形 false=素体（散发/光头）
    public bool ArmorOn { get; set; } = true;   // 甲袍：true=显示甲袍 false=素体（内衬）
    public bool WeaponOn { get; set; } = true;  // 武器：true=显示武器剪影 false=不绘制
    public bool TrimOn { get; set; } = true;    // 饰品边饰：true=金/银/红绦 false=无饰
    public FaceParam() { }

    public FaceParam(FaceParam o) => CopyFrom(o);

    public void CopyFrom(FaceParam o)
    {
        Id = o.Id; Name = o.Name;
        FaceW = o.FaceW; FaceLen = o.FaceLen; Chin = o.Chin;
        Skin = o.Skin;
        Eye = o.Eye; EyeSize = o.EyeSize; Brow = o.Brow; Nose = o.Nose; Mouth = o.Mouth;
        Beard = o.Beard; BeardDensity = o.BeardDensity;
        Hair = o.Hair; Helm = o.Helm;
        Armor = o.Armor; Trim = o.Trim;
        Weapon = o.Weapon;
        HelmOn = o.HelmOn; ArmorOn = o.ArmorOn; WeaponOn = o.WeaponOn; TrimOn = o.TrimOn;
    }

    // ===== 规范化（越界收敛，保证任意 JSON 脏数据可渲染）=====
    public FaceParam Clamp()
    {
        int C100(int v) => Math.Clamp(v, 0, 100);
        FaceW = C100(FaceW); FaceLen = C100(FaceLen); Chin = C100(Chin); EyeSize = C100(EyeSize); BeardDensity = C100(BeardDensity);
        Skin = Math.Clamp(Skin, 0, 3);
        Eye = Math.Clamp(Eye, 0, 4); Brow = Math.Clamp(Brow, 0, 4); Nose = Math.Clamp(Nose, 0, 2); Mouth = Math.Clamp(Mouth, 0, 3);
        Beard = Math.Clamp(Beard, 0, 6); Hair = Math.Clamp(Hair, 0, 4); Helm = Math.Clamp(Helm, 0, 7);
        Armor = Math.Clamp(Armor, 0, 6); Trim = Math.Clamp(Trim, 0, 3); Weapon = Math.Clamp(Weapon, 0, 7);
        return this;
    }

    // ===== 规范化键（selftest 确定性锚点：同参数→同键）=====
    public string Canonical()
        => $"{Id}|{Name}|{FaceW}.{FaceLen}.{Chin}|S{Skin}|E{Eye}.{EyeSize}.B{Brow}.N{Nose}.M{Mouth}|D{Beard}.{BeardDensity}|H{Hair}.K{Helm}|A{Armor}.T{Trim}|W{Weapon}|V{(HelmOn?1:0)}{(ArmorOn?1:0)}{(WeaponOn?1:0)}{(TrimOn?1:0)}";

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public static FaceParam? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<FaceParam>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })?.Clamp(); }
        catch { return null; }
    }

    // ===== 种子随机（同 seed 同角色，可重放）=====
    public static FaceParam Random(int seed, string id = "", string name = "")
    {
        var r = new Random(seed);
        var p = new FaceParam
        {
            Id = id, Name = name,
            FaceW = r.Next(20, 80), FaceLen = r.Next(20, 80), Chin = r.Next(0, 100),
            Skin = r.Next(0, 4),
            Eye = r.Next(0, 5), EyeSize = r.Next(30, 70), Brow = r.Next(0, 5), Nose = r.Next(0, 3), Mouth = r.Next(0, 4),
            Beard = r.Next(0, 7), BeardDensity = r.Next(20, 80),
            Hair = r.Next(0, 5), Helm = r.Next(0, 8),
            Armor = r.Next(0, 7), Trim = r.Next(0, 4),
            Weapon = r.Next(0, 8),
        };
        return p.Clamp();
    }

    // ===== 名家种子预设（演义原著形貌锚点·2026-11-22）=====
    public static FaceParam Seed(string id) => id switch
    {
        // 刘备：面如冠玉·两耳垂肩（长脸长耳由渲染层按 Chin/FaceLen 强化）·双股剑·白锦甲
        "liuBei" => new() { Id = "liuBei", Name = "刘备", FaceW = 46, FaceLen = 56, Chin = 46, Skin = 0, Eye = 0, EyeSize = 42, Brow = 0, Nose = 0, Mouth = 2, Beard = 1, BeardDensity = 55, Hair = 0, Helm = 1, Armor = 3, Trim = 0, Weapon = 4 },
        // 关羽：面如重枣·丹凤眼·卧蚕眉·髯长二尺（五绺长髯）·绿巾绿袍·青龙刀
        "guanYu" => new() { Id = "guanYu", Name = "关羽", FaceW = 52, FaceLen = 60, Chin = 40, Skin = 1, Eye = 1, EyeSize = 46, Brow = 0, Nose = 0, Mouth = 3, Beard = 3, BeardDensity = 85, Hair = 0, Helm = 7, Armor = 2, Trim = 0, Weapon = 6 },
        // 张飞：豹头环眼·燕颔虎须·声若巨雷·黑缨盔·丈八蛇矛
        "zhangFei" => new() { Id = "zhangFei", Name = "张飞", FaceW = 68, FaceLen = 52, Chin = 62, Skin = 2, Eye = 2, EyeSize = 62, Brow = 1, Nose = 1, Mouth = 1, Beard = 4, BeardDensity = 75, Hair = 0, Helm = 2, Armor = 6, Trim = 0, Weapon = 5 },
        // 赵云：身长八尺·姿颜雄伟·白袍银甲·亮银枪
        "zhaoYun" => new() { Id = "zhaoYun", Name = "赵云", FaceW = 42, FaceLen = 56, Chin = 52, Skin = 0, Eye = 0, EyeSize = 46, Brow = 0, Nose = 0, Mouth = 2, Beard = 1, BeardDensity = 45, Hair = 0, Helm = 4, Armor = 0, Trim = 1, Weapon = 7 },
        // 诸葛亮：面如冠玉·羽扇纶巾·鹤氅·身长八尺
        "zhuGeLiang" => new() { Id = "zhuGeLiang", Name = "诸葛亮", FaceW = 42, FaceLen = 62, Chin = 58, Skin = 0, Eye = 0, EyeSize = 40, Brow = 2, Nose = 0, Mouth = 3, Beard = 3, BeardDensity = 60, Hair = 0, Helm = 3, Armor = 5, Trim = 1, Weapon = 3 },
        // 黄忠：老将·须发斑白·大刀
        "huangZhong" => new() { Id = "huangZhong", Name = "黄忠", FaceW = 48, FaceLen = 56, Chin = 46, Skin = 3, Eye = 3, EyeSize = 40, Brow = 3, Nose = 1, Mouth = 3, Beard = 5, BeardDensity = 70, Hair = 2, Helm = 6, Armor = 1, Trim = 2, Weapon = 1 },
        _ => Random(id.GetHashCode() & 0x7fffffff, id, id),
    };

    public static string[] SeedIds => new[] { "liuBei", "guanYu", "zhangFei", "zhaoYun", "zhuGeLiang", "huangZhong" };
}
