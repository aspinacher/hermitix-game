// E3 隐藏剧情：24 将专武=隐藏剧情奖励
const fs = require("fs");
const mapsDir = "game/data/maps/";

const hiddenStories = [
  { map:"cave1.json", X:2, Y:2, Flag:"hs_liuBei", NeedFlag:"t_yuanyin",
    Before:["洞窟最深处，石壁上刻着两行古字：","『仁者无敌，德者居之。』石缝中隐约有剑光闪烁……"],
    GiveItems:["ex_liuBei"], After:["取出一柄古朴双剑——双股剑·仁德！（刘备专武）"], SetFlag:"hs_liuBei" },
  { map:"cave1.json", X:3, Y:2, Flag:"hs_guanYu", NeedFlag:"ch2_begin",
    Before:["洞窟石台上放着一卷《春秋》，书下压着一柄长刀。","刀身映出灯火，隐有龙纹盘绕……"],
    GiveItems:["ex_guanYu"], After:["青龙纹长刀——偃月·春秋！（关羽专武）"], SetFlag:"hs_guanYu" },
  { map:"cave1.json", X:2, Y:3, Flag:"hs_zhangFei", NeedFlag:"ch2_begin",
    Before:["洞窟角落散落着空酒坛，坛堆后面插着一杆长矛。","矛尖犹带杀气，仿佛主人曾在此痛饮骂阵……"],
    GiveItems:["ex_zhangFei"], After:["雷吼长矛——蛇矛·燕吼！（张飞专武）"], SetFlag:"hs_zhangFei" },
  { map:"bowangpo.json", X:1, Y:1, Flag:"hs_zhuGeLiang", NeedFlag:"t_huogong",
    Before:["博望坡余烬中，一把白羽扇插在焦土上，纤尘不染。","扇骨刻着小字：卧龙所赐，持者如吾。"],
    GiveItems:["ex_zhuGeLiang"], After:["取起羽扇——羽扇·卧龙！（诸葛亮专武）"], SetFlag:"hs_zhuGeLiang" },
  { map:"bowangpo.json", X:2, Y:1, Flag:"hs_zhaoYun", NeedFlag:"t_huogong",
    Before:["坡侧古松下埋着一杆银枪，枪缨如火。","枪杆刻字：龙胆。"],
    GiveItems:["ex_zhaoYun"], After:["拔出银枪——龙胆·银锋！（赵云专武）"], SetFlag:"hs_zhaoYun" },
  { map:"xinye.json", X:23, Y:2, Flag:"hs_zhouCang", NeedFlag:"ch3_begin",
    Before:["新野城角，一黑脸大汉独坐饮酒，身旁放着一柄厚背刀。","\u300e俺周仓，愿为关将军扛刀终身！这柄刀，赠予同道。\u300f"],
    GiveItems:["ex_zhouCang"], After:["接过厚背刀——扛刀·忠仆！（周仓专武）"], SetFlag:"hs_zhouCang" },
  { map:"xinye.json", X:24, Y:2, Flag:"hs_guanPing", NeedFlag:"ch3_begin",
    Before:["演武场角落，少年正在练刀，招式有三分关羽的影子。","\u300e我是关平。这柄刀随我多年，赠予可信之人。\u300f"],
    GiveItems:["ex_guanPing"], After:["少年递过长刀——承志·少刃！（关平专武）"], SetFlag:"hs_guanPing" },
  { map:"jingzhou.json", X:2, Y:1, Flag:"hs_pangTong", NeedFlag:"ch4_begin",
    Before:["荆州酒肆角落，一个相貌丑陋的先生独自酌酒，案上放着一只铁笛。","\u300e凤雏岂是池中物？此物赠君，权当见面礼。\u300f"],
    GiveItems:["ex_pangTong"], After:["接过铁笛——凤雏·连环！（庞统专武）"], SetFlag:"hs_pangTong" },
  { map:"jingzhou.json", X:3, Y:1, Flag:"hs_miZhu", NeedFlag:"ch4_begin",
    Before:["荆州富商宅邸，一位儒商指着案上短剑：","\u300e糜竺散尽家财随主公起兵，唯此剑留作念想。今赠豪杰，不负平生。\u300f"],
    GiveItems:["ex_miZhu"], After:["接剑在手——富商·义资！（糜竺专武）"], SetFlag:"hs_miZhu" },
  { map:"jiangxia.json", X:1, Y:1, Flag:"hs_chenDeng", NeedFlag:"ch4_begin",
    Before:["江夏渡口石亭，一位文士望着江水吟诗。","\u300e湖海之士陈元龙是也。此剑随我半生，赠予豪杰。\u300f"],
    GiveItems:["ex_chenDeng"], After:["文士赠剑——湖海·元龙！（陈登专武）"], SetFlag:"hs_chenDeng" },
  { map:"jizhou.json", X:1, Y:1, Flag:"hs_yanLiang", NeedFlag:"ch5_begin",
    Before:["冀州古战场遗址，两杆银枪交叉插在土中，枪下石碑刻着：","\u300e河北双璧，虽败犹荣。\u300f"],
    GiveItems:["ex_yanLiang"], After:["拔出左枪——河北·狮盔！（颜良专武）"], SetFlag:"hs_yanLiang" },
  { map:"jizhou.json", X:2, Y:1, Flag:"hs_wenChou", NeedFlag:"ch5_begin",
    Before:["古战场右侧，一杆重型长枪插在磐石缝中，无人能拔。","枪杆刻着虎头纹——用力一拔，应手而出！"],
    GiveItems:["ex_wenChou"], After:["虎牙长枪出鞘——河北·虎牙！（文丑专武）"], SetFlag:"hs_wenChou" },
  { map:"longzhong.json", X:1, Y:1, Flag:"hs_xuShu", NeedFlag:"ch4_begin",
    Before:["草庐石桌上一柄短剑压着半张棋谱，旁有字条：","\u300e元直远行，留剑赠有缘。走马荐贤，勿忘苍生。\u300f"],
    GiveItems:["ex_xuShu"], After:["收起短剑——剑琴·元直！（徐庶专武）"], SetFlag:"hs_xuShu" },
  { map:"longzhong.json", X:2, Y:1, Flag:"hs_siMaHui", NeedFlag:"ch4_begin",
    Before:["水镜山庄正堂，白眉老人微笑着递出一面古镜和一柄小剑：","\u300e好！好！卧龙已出，此剑当赠后来者。\u300f"],
    GiveItems:["ex_siMaHui"], After:["水镜先生赠剑——水镜·明鉴！（司马徽专武）"], SetFlag:"hs_siMaHui" },
  { map:"changbanpo.json", X:1, Y:1, Flag:"hs_weiYan", NeedFlag:"ch6_begin",
    Before:["长坂桥头断戟残枪遍布，一杆黑枪斜插在桥墩裂缝里。","枪杆刻着孤狼图腾——魏延旧部埋下的信物。"],
    GiveItems:["ex_weiYan"], After:["拔出黑枪——孤狼·反骨！（魏延专武）"], SetFlag:"hs_weiYan" },
  { map:"xianren.json", X:1, Y:1, Flag:"hs_diaoChan", NeedFlag:"ch5_begin",
    Before:["仙人洞深处，一面铜镜映出倾城之影，镜下压着一柄细剑。","剑鞘雕着连环纹——仿佛在诉说一段倾国的往事。"],
    GiveItems:["ex_diaoChan"], After:["镜下细剑——闭月·连环！（貂蝉专武）"], SetFlag:"hs_diaoChan" },
  { map:"xianren.json", X:2, Y:1, Flag:"hs_liuFeng", NeedFlag:"ch5_begin",
    Before:["洞中石壁刻着一头潜龙，龙首处嵌着一柄短刀。","拔出短刀，石刻潜龙仿佛活了过来——蓄势待发！"],
    GiveItems:["ex_liuFeng"], After:["龙首短刀——蛰龙·潜锋！（刘封专武）"], SetFlag:"hs_liuFeng" },
  { map:"guanyu_road.json", X:1, Y:1, Flag:"hs_maChao", NeedFlag:"ch6_begin",
    Before:["古道旁的石碑上刻着西凉军驻营的痕迹，土中埋着一杆铁脊枪。","出土时枪身犹带沙场的肃杀之气——锦狮之爪。"],
    GiveItems:["ex_maChao"], After:["铁脊枪出土——狮噬·铁脊！（马超专武）"], SetFlag:"hs_maChao" },
  { map:"guanyu_road.json", X:2, Y:1, Flag:"hs_maDai", NeedFlag:"ch6_begin",
    Before:["古道岔路旁立着一座无名马桩，桩下埋着一杆从骑之枪。","枪杆朴素无纹，却沉稳可靠——如它的主人。"],
    GiveItems:["ex_maDai"], After:["从骑之枪——西凉·从骑！（马岱专武）"], SetFlag:"hs_maDai" },
  { map:"yingling.json", X:1, Y:1, Flag:"hs_huangZhong", NeedFlag:"ch6_begin",
    Before:["山道旁一棵古松被雷劈开，树心藏着一柄宝弓。","弓上刻字：老骥伏枥，志在千里。"],
    GiveItems:["ex_huangZhong"], After:["树心宝弓——落日·百步！（黄忠专武）"], SetFlag:"hs_huangZhong" },
  { map:"yingling.json", X:2, Y:1, Flag:"hs_yanYan", NeedFlag:"ch6_begin",
    Before:["山城旧址，一位老将的断刀插在城砖中，砖上刻着：","\u300e严颜在此，断头将军，宁死不降。\u300f"],
    GiveItems:["ex_yanYan"], After:["拔出断刀——巴蜀·老将！（严颜专武）"], SetFlag:"hs_yanYan" },
  { map:"hanzhong.json", X:1, Y:1, Flag:"hs_faZheng", NeedFlag:"ch7_begin",
    Before:["汉中谋士府旧址，案上放着一卷兵书与一柄短剑。","兵书扉页写着：孝直遗策，赠有缘人。"],
    GiveItems:["ex_faZheng"], After:["案上短剑——奇佐·孝直！（法正专武）"], SetFlag:"hs_faZheng" },
];

let injected = 0;
for (const h of hiddenStories) {
  const fp = mapsDir + h.map;
  if (!fs.existsSync(fp)) { console.log("SKIP(无图):", h.map); continue; }
  const m = JSON.parse(fs.readFileSync(fp, "utf8"));
  if (!m.Triggers) m.Triggers = [];
  if (m.Triggers.some(t => t.Flag === h.Flag)) { console.log("SKIP(已有):", h.Flag); continue; }
  m.Triggers.push({
    X: h.X, Y: h.Y,
    Flag: h.Flag,
    NeedFlag: h.NeedFlag,
    Before: h.Before,
    GiveItems: h.GiveItems,
    SetFlag: h.SetFlag,
    After: h.After,
  });
  fs.writeFileSync(fp, JSON.stringify(m, null, 2) + "\n");
  injected++;
}
console.log("injected:", injected, "/", hiddenStories.length);