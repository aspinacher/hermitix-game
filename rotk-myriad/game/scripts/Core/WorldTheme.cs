using System.Collections.Generic;

namespace Tstd.Core;

/// 多周目世界观主题：每一周目一个完全不同的世界（docs/10 八周目八世界）
public static class WorldTheme
{
    public class Theme
    {
        public string Name = "";        // 世界观名（HUD/标题显示）
        public string Tag = "";         // 单字标签（魂/道/械/侠/妖/星/镜/∞）
        public string EnvStyle = "";    // 场景风格 Id
        public string ArtStyle = "";    // 角色画风 Id
        public string MobName = "";     // 杂兵皮肤名
        public string MobName2 = "";    // 精锐皮肤名
        public string Intro = "";       // 开场提示（进入新周目时弹出）
    }

    private static readonly List<Theme> Themes = new()
    {
        new Theme { Name = "史实三国", Tag = "表", EnvStyle = "classic", ArtStyle = "ink",
            MobName = "黄巾兵", MobName2 = "黄巾兵",
            Intro = "一切如史书所载——你回到了熟悉的三国。" },
        new Theme { Name = "鬼神乱世", Tag = "魂", EnvStyle = "dark", ArtStyle = "silhouette",
            MobName = "怨灵兵", MobName2 = "恶鬼",
            Intro = "亡魂显形，怨气冲天——这个世界的死者，不肯安息。" },
        new Theme { Name = "仙道棋局", Tag = "道", EnvStyle = "golden", ArtStyle = "anime",
            MobName = "仙兵", MobName2 = "傀儡",
            Intro = "云台高筑，仙人执子——天下不过是棋盘。" },
        new Theme { Name = "蒸汽机关", Tag = "械", EnvStyle = "slate", ArtStyle = "chibi",
            MobName = "木偶兵", MobName2 = "机关兽",
            Intro = "齿轮转动，蒸汽轰鸣——木牛流马原来真的是机器。" },
        new Theme { Name = "武侠江湖", Tag = "侠", EnvStyle = "sepia", ArtStyle = "wuxia",
            MobName = "门派弟子", MobName2 = "江湖高手",
            Intro = "武功秘籍取代了兵法——这是一个用拳头说话的江湖。" },
        new Theme { Name = "西游妖魔", Tag = "妖", EnvStyle = "demon", ArtStyle = "monster",
            MobName = "山魈", MobName2 = "妖将",
            Intro = "妖魔占领了城池，人族退守——取经人的传说还未开始。" },
        new Theme { Name = "异星降临", Tag = "星", EnvStyle = "ice", ArtStyle = "mecha",
            MobName = "浮游炮", MobName2 = "机械体",
            Intro = "天外来客收割着文明——三国时代撞上了星际战争。" },
        new Theme { Name = "镜像反转", Tag = "镜", EnvStyle = "mono", ArtStyle = "mirror",
            MobName = "汉军", MobName2 = "魏军",
            Intro = "忠奸互换，黑白颠倒——曹操成了汉室忠臣，你成了逆贼。" }
    };

    /// 当前主题（周目 0→史实，1→鬼神…8+→混沌轮回取模循环）
    public static Theme Current(int playThrough)
    {
        if (playThrough <= 0) return Themes[0];
        var idx = (playThrough - 1) % 8;
        return Themes[idx];
    }

    /// 敌人皮肤名（按原始 id 映射：huangJinBing=杂兵，其余精锐）
    public static string EnemySkin(int playThrough, string generalId)
    {
        var t = Current(playThrough);
        return generalId == "huangJinBing" ? t.MobName : t.MobName2;
    }
}
