
// E2 专武注入：24 把 T4 绝品专武（exclusiveFor 绑定，命名全原创）
const fs = require("fs");
const p = "game/data/items.json";
const items = JSON.parse(fs.readFileSync(p, "utf8"));
const existIds = new Set(items.map(x => x.Id));

const weapons = [
  { Id:"ex_liuBei",    Name:"双股剑·仁德", Type:"weapon", Atk:32, Tier:4, ExclusiveFor:"liuBei",    Price:0, Desc:"刘备专属。仁德之刃，双剑合璧。" },
  { Id:"ex_guanYu",    Name:"偃月·春秋",   Type:"weapon", Atk:48, Tier:4, ExclusiveFor:"guanYu",    Price:0, Desc:"关羽专属。刀映春秋，义薄云天。" },
  { Id:"ex_zhangFei",  Name:"蛇矛·燕吼",   Type:"weapon", Atk:50, Tier:4, ExclusiveFor:"zhangFei",  Price:0, Desc:"张飞专属。矛出如雷，燕人咆哮。" },
  { Id:"ex_zhaoYun",   Name:"龙胆·银锋",   Type:"weapon", Atk:46, Tier:4, ExclusiveFor:"zhaoYun",   Price:0, Desc:"赵云专属。浑身是胆，一枪定乾坤。" },
  { Id:"ex_maChao",    Name:"狮噬·铁脊",   Type:"weapon", Atk:46, Tier:4, ExclusiveFor:"maChao",    Price:0, Desc:"马超专属。西凉铁骑，锦狮之爪。" },
  { Id:"ex_huangZhong",Name:"落日·百步",   Type:"weapon", Atk:44, Tier:4, ExclusiveFor:"huangZhong",Price:0, Desc:"黄忠专属。百步穿杨，老当益壮。" },
  { Id:"ex_weiYan",    Name:"孤狼·反骨",   Type:"weapon", Atk:45, Tier:4, ExclusiveFor:"weiYan",    Price:0, Desc:"魏延专属。孤傲之刃，锋芒毕露。" },
  { Id:"ex_zhouCang",  Name:"扛刀·忠仆",   Type:"weapon", Atk:30, Tier:4, ExclusiveFor:"zhouCang",  Price:0, Desc:"周仓专属。扛刀千里，忠心不二。" },
  { Id:"ex_guanPing",  Name:"承志·少刃",   Type:"weapon", Atk:28, Tier:4, ExclusiveFor:"guanPing",  Price:0, Desc:"关平专属。承父之志，少年锋锐。" },
  { Id:"ex_liuFeng",   Name:"蛰龙·潜锋",   Type:"weapon", Atk:26, Tier:4, ExclusiveFor:"liuFeng",   Price:0, Desc:"刘封专属。潜龙在渊，蓄势待发。" },
  { Id:"ex_yanLiang",  Name:"河北·狮盔",   Type:"weapon", Atk:42, Tier:4, ExclusiveFor:"yanLiang",  Price:0, Desc:"颜良专属。河北名将，狮盔银枪。" },
  { Id:"ex_wenChou",   Name:"河北·虎牙",   Type:"weapon", Atk:43, Tier:4, ExclusiveFor:"wenChou",   Price:0, Desc:"文丑专属。虎牙之将，勇冠三军。" },
  { Id:"ex_yanYan",    Name:"巴蜀·老将",   Type:"weapon", Atk:36, Tier:4, ExclusiveFor:"yanYan",    Price:0, Desc:"严颜专属。巴蜀老将，断头不降。" },
  { Id:"ex_maDai",     Name:"西凉·从骑",   Type:"weapon", Atk:40, Tier:4, ExclusiveFor:"maDai",     Price:0, Desc:"马岱专属。从骑之刃，沉稳如山。" },
  { Id:"ex_zhuLing",   Name:"中垒·铁壁",   Type:"weapon", Atk:22, Tier:4, ExclusiveFor:"zhuLing",   Price:0, Desc:"朱灵专属。中垒坚盾，稳如磐石。" },
  { Id:"ex_luZhao",    Name:"先登·锐锋",   Type:"weapon", Atk:20, Tier:4, ExclusiveFor:"luZhao",    Price:0, Desc:"露昭专属。先登陷阵，锐不可当。" },
  { Id:"ex_zhuGeLiang",Name:"羽扇·卧龙",   Type:"weapon", Atk:18, Tier:4, ExclusiveFor:"zhuGeLiang",Price:0, Desc:"诸葛亮专属。运筹帷幄，决胜千里。" },
  { Id:"ex_xuShu",     Name:"剑琴·元直",   Type:"weapon", Atk:16, Tier:4, ExclusiveFor:"xuShu",     Price:0, Desc:"徐庶专属。走马荐贤，剑琴合一。" },
  { Id:"ex_siMaHui",   Name:"水镜·明鉴",   Type:"weapon", Atk:12, Tier:4, ExclusiveFor:"siMaHui",   Price:0, Desc:"司马徽专属。水镜明鉴，知人善任。" },
  { Id:"ex_pangTong",  Name:"凤雏·连环",   Type:"weapon", Atk:24, Tier:4, ExclusiveFor:"pangTong",  Price:0, Desc:"庞统专属。凤雏振翅，连环妙计。" },
  { Id:"ex_faZheng",   Name:"奇佐·孝直",   Type:"weapon", Atk:20, Tier:4, ExclusiveFor:"faZheng",   Price:0, Desc:"法正专属。奇佐之谋，恩怨分明。" },
  { Id:"ex_chenDeng",  Name:"湖海·元龙",   Type:"weapon", Atk:10, Tier:4, ExclusiveFor:"chenDeng",  Price:0, Desc:"陈登专属。湖海之士，豪气不除。" },
  { Id:"ex_miZhu",     Name:"富商·义资",   Type:"weapon", Atk:12, Tier:4, ExclusiveFor:"miZhu",     Price:0, Desc:"糜竺专属。倾家资军，义薄商海。" },
  { Id:"ex_diaoChan",  Name:"闭月·连环",   Type:"weapon", Atk:14, Tier:4, ExclusiveFor:"diaoChan",  Price:0, Desc:"貂蝉专属。闭月之姿，倾国连环。" },
];

let added = 0;
for (const w of weapons) {
  if (!existIds.has(w.Id)) { items.push(w); added++; }
}
fs.writeFileSync(p, JSON.stringify(items, null, 2) + "\n");
console.log("added:", added, "total:", items.length);
