using System.Collections.Generic;
using System.Linq;

namespace Tstd.Systems;

/// <summary>
/// 三国风味人名/称号生成（IP 红线：全原创组合，禁止照抄原版角色名——
/// 调用方必须传入原版名集合做重名过滤）。
/// </summary>
public static class NameGen
{
    // 常见汉末姓氏池（单字为主，规避生僻）
    private static readonly string[] Surnames =
    {
        "赵","钱","孙","李","周","吴","郑","王","冯","陈","蒋","沈","韩","杨","秦","许",
        "何","吕","张","孔","严","华","金","魏","陶","姜","谢","邹","柏","窦","苏","潘",
        "葛","范","彭","鲁","韦","马","苗","凤","方","俞","任","袁","柳","鲍","史","唐",
        "费","廉","岑","雷","贺","倪","汤","滕","殷","罗","毕","郝","安","常","乐","傅",
        "皮","卞","齐","康","伍","余","卜","顾","孟","平","黄","穆","萧","尹","姚","邵",
        "汪","祁","毛","狄","米","明","臧","伏","戴","谈","宋","茅","庞","熊","纪","舒",
        "屈","项","祝","董","梁","杜","阮","闵","季","贾","路","娄","危","江","童","颜",
        "郭","梅","盛","林","钟","徐","邱","骆","高","夏","蔡","田","樊","胡","凌","霍",
        "虞","万","支","管","卢","莫","房","裘","缪","宗","应","宗","丁","邓","冯","程"
    };

    // 单字名素（汉末风：单名为主，双字名素取组合）
    private static readonly string[] SingleChars =
    {
        "云","翔","风","雷","霸","威","武","勇","烈","刚","毅","忠","义","信","谦","谨",
        "严","明","睿","智","略","文","才","儒","雅","静","安","宁","平","定","宏","远",
        "峻","峰","岳","渊","涛","瀚","朗","曜","旭","晨","昊","宇","岳","嵩","峻","巍",
        "乾","纲","衡","牧","野","郡","徵","彧","昱","瑜","瑾","璋","琮","瑀","璜","琅",
        "松","柏","桐","楷","植","枢","梁","栋","权","桓","彬","彪","鸿","鹄","鹤","骥"
    };

    // 双字名素（中性组合，已人工剔除著名人物表字如 文远/公覆/兴霸/伯符/子义 等）
    private static readonly string[] DoubleChars =
    {
        "建功","立业","世安","志远","承业","安世","振威","振旅","靖边","安邦","定戎",
        "怀瑾","怀瑜","景行","景云","思远","思齐","伯亮","叔平","季佐","幼安","元稷",
        "士瞻","彦升","子通","公叙","德润","伯达","叔朗","季瞻","少游","长渊","巨卿",
    };

    // 与原版人物高度绑定的名字/表字黑名单（防近似撞名，IP 红线）
    private static readonly string[] HardBan =
    {
        "刘备","关羽","张飞","曹操","孙权","吕布","赵云","马超","黄忠","诸葛亮","庞统",
        "司马懿","周瑜","鲁肃","陆逊","姜维","魏延","貂蝉","董卓","袁绍","袁术","刘表",
        "奉先","云长","翼德","孟德","玄德","孔明","士元","仲达","公瑾","子敬","伯言",
        "汉升","孟起","妙才","文若","公达","奉孝","文和","兴霸","公覆","子义","伯符",
        "文远","子龙","令明","文长","孝直","元直"
    };

    // 籍贯池（汉末郡国名）
    private static readonly string[] Origins =
    {
        "颍川","汝南","谯郡","河东","河内","南阳","陇西","天水","扶风","京兆",
        "涿郡","中山","常山","钜鹿","渤海","平原","泰山","东郡","陈留","济北",
        "吴郡","会稽","丹阳","庐江","九江","广陵","下邳","琅琊","东莱","辽东",
        "蜀郡","巴郡","汉中","梓潼","犍为","牂柯","永昌","武威","张掖","酒泉"
    };

    // 事迹/性格素（Bio 模板槽）
    private static readonly string[] Deeds =
    {
        "少好弓马，臂力过人","手不释卷，好读兵书","仗义疏财，乡里敬服","沉默寡言，然临阵必先",
        "幼习韬略，长善用间","善使长兵，有万夫之勇","通晓山川地利，善设伏","轻财重士，门客盈门",
        "出身寒微，以军功起家","累世公卿，早负盛名","游历四方，见识广博","精于匠作，能造军械",
        "娴于弓马，百步穿杨","驭下严明，士卒乐为之用","喜读史书，常自比先贤","胆气过人，单骑闯营"
    };

    /// 生成一个不撞名的人名（givenNameSet=已占用名集合，surnames 可选覆盖池）。
    /// 返回空串=池耗尽（极小概率）；调用方应重掷或换 seed。
    public static string NextName(GenRng rng, ISet<string> takenNames)
    {
        for (int attempt = 0; attempt < 64; attempt++)
        {
            string surname = rng.Pick(Surnames);
            string given;
            if (rng.Chance(62)) given = rng.Pick(SingleChars);
            else
            {
                string a = rng.Pick(SingleChars);
                string b = rng.Pick(SingleChars);
                if (a == b) continue;
                given = a + b;
            }
            string full = surname + given;
            if (full.Length < 2 || full.Length > 3) continue;
            if (HardBan.Contains(full)) continue;
            if (DoubleChars.Contains(full)) continue;   // 防误用占位
            if (takenNames.Contains(full)) continue;
            return full;
        }
        return "";
    }

    public static string NextOrigin(GenRng rng) => rng.Pick(Origins);

    public static string NextDeed(GenRng rng) => rng.Pick(Deeds);

    /// 表字（可空）：取自名素组合，同样过黑名单与占用集。
    public static string NextCourtesyName(GenRng rng, ISet<string> takenNames)
    {
        string[] prefixes = { "伯", "仲", "叔", "季" };
        string[] tails = { "达", "朗", "瞻", "昶", "瑜", "琰", "茂", "休", "威", "辅" };
        for (int i = 0; i < 24; i++)
        {
            string zi = rng.Chance(50) ? rng.Pick(prefixes) + rng.Pick(tails) : rng.Pick(tails) + rng.Pick(SingleChars);
            if (HardBan.Contains(zi) || takenNames.Contains(zi)) continue;
            return zi;
        }
        return "";
    }

    // ===== 地图名（G3 工坊「营造」用：全原创组合，与既有图名查重） =====

    private static readonly string[] RealmAdj = { "幽邃", "玄阴", "赤岩", "青岚", "白霜", "苍苔", "紫烟", "寒鸦" };
    private static readonly string[] RealmNouns = { "岩窟", "秘谷", "古洞", "深穴", "寒潭", "石林", "废砦", "荒祠" };
    private static readonly string[] TownPrefixes = { "新丰", "柳林", "白石", "青溪", "沙河", "鹿鸣", "杏花", "枫桥" };
    private static readonly string[] TownSuffixes = { "坞", "庄", "集", "镇", "屯", "戍" };

    /// 秘境名（形容+形制，32 次查重；耗尽返回空串）。
    public static string NextRealmName(GenRng rng, ISet<string> taken)
    {
        for (int i = 0; i < 32; i++)
        {
            string n = rng.Pick(RealmAdj) + rng.Pick(RealmNouns);
            if (!taken.Contains(n)) return n;
        }
        return "";
    }

    /// 城镇名（前缀+后缀，32 次查重；耗尽返回空串）。
    public static string NextTownName(GenRng rng, ISet<string> taken)
    {
        for (int i = 0; i < 32; i++)
        {
            string n = rng.Pick(TownPrefixes) + rng.Pick(TownSuffixes);
            if (!taken.Contains(n)) return n;
        }
        return "";
    }
}
