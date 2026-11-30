// P0-CRITICAL: 原作 HP 数值校准 —— 一周目差异审计发现 HP 偏差 5~30 倍
const fs = require("fs");
const gp = "game/data/generals.json";
const generals = JSON.parse(fs.readFileSync(gp, "utf8"));

// 原作 HP 真源（game773/3DM/moonjer 攻略实录）
const originalHP = {
  zhangLiang: 259, chengYuanZhi: 195, huaXiong: 439, liSu: 299,
  dongMin: 380, fanChou: 399, dongZhuo: 439, jiaXu: 418, zhangJi: 362,
  leiBo: 643, chenJi: 531, jiLing: 613, zhangXun: 675,
  lvKuang: 1037, shenPei: 1255, gaoLan: 942,
  jinXuan: 1317, gongZhi: 1197, xingDaoRong: 1519, liuDu: 1672,
  yuanTan: 1594, yuanXi: 1519, tianFeng: 1141, yuanShang: 1672,
  lingTong: 5516, gaoPei: 5014, xiaHouYuan: 11289,
  yuanShu: 800,
};

// 缺失将补入（Str 按 HP 比例估算，军师型 Int 高）
const newGenerals = [
  { Id:"zhangLiang", Name:"张梁", Str:130, Int:80, Hp:259, Speed:65, Enemy:true },
  { Id:"chengYuanZhi", Name:"程远志", Str:115, Int:50, Hp:195, Speed:60, Enemy:true },
  { Id:"huaXiong", Name:"华雄", Str:175, Int:70, Hp:439, Speed:75, Enemy:true },
  { Id:"liSu", Name:"李肃", Str:120, Int:140, Hp:299, Speed:70, Enemy:true },
  { Id:"dongMin", Name:"董旻", Str:140, Int:90, Hp:380, Speed:65, Enemy:true },
  { Id:"fanChou", Name:"樊稠", Str:150, Int:85, Hp:399, Speed:70, Enemy:true },
  { Id:"dongZhuo", Name:"董卓", Str:165, Int:120, Hp:439, Speed:55, Enemy:true },
  { Id:"jiaXu", Name:"贾诩", Str:100, Int:230, Hp:418, Speed:75, Enemy:true },
  { Id:"zhangJi", Name:"张济", Str:145, Int:95, Hp:362, Speed:68, Enemy:true },
  { Id:"leiBo", Name:"雷簿", Str:155, Int:90, Hp:643, Speed:70, Enemy:true },
  { Id:"chenJi", Name:"陈纪", Str:135, Int:100, Hp:531, Speed:65, Enemy:true },
  { Id:"zhangXun", Name:"张勋", Str:160, Int:80, Hp:675, Speed:70, Enemy:true },
  { Id:"shenPei", Name:"审配", Str:110, Int:200, Hp:1255, Speed:65, Enemy:true },
  { Id:"gaoLan", Name:"高览", Str:170, Int:100, Hp:942, Speed:72, Enemy:true },
  { Id:"gongZhi", Name:"巩志", Str:125, Int:110, Hp:1197, Speed:65, Enemy:true },
  { Id:"yuanTan", Name:"袁谭", Str:150, Int:120, Hp:1594, Speed:70, Enemy:true },
  { Id:"yuanXi", Name:"袁熙", Str:140, Int:110, Hp:1519, Speed:68, Enemy:true },
  { Id:"tianFeng", Name:"田丰", Str:95, Int:235, Hp:1141, Speed:65, Enemy:true },
  { Id:"yuanShang", Name:"袁尚", Str:145, Int:115, Hp:1672, Speed:70, Enemy:true },
  { Id:"lingTong", Name:"凌统", Str:190, Int:130, Hp:5516, Speed:80, Enemy:true },
  { Id:"gaoPei", Name:"高沛", Str:180, Int:100, Hp:5014, Speed:72, Enemy:true },
];

const exist = new Set(generals.map(g => g.Id));
let added = 0, updated = 0;

// 补缺失将
for (const g of newGenerals) {
  if (!exist.has(g.Id)) { generals.push(g); added++; }
}

// 更新已有将 HP 至原作值
for (const g of generals) {
  if (originalHP[g.Id] !== undefined && g.Hp !== originalHP[g.Id]) {
    g.Hp = originalHP[g.Id];
    updated++;
  }
}

fs.writeFileSync(gp, JSON.stringify(generals, null, 2) + "\n");
console.log("added:", added, "hpUpdated:", updated, "total:", generals.length);