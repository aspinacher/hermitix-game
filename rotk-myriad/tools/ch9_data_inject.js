// P0 修复：北伐中原章——司马懿等魏将 + ch9 章节定义
const fs = require("fs");

// 1. 补魏将（北伐章敌方阵容）
const gp = "game/data/generals.json";
const generals = JSON.parse(fs.readFileSync(gp, "utf8"));
const exist = new Set(generals.map(g => g.Id));
const newGenerals = [
  { Id:"siMaYi", Name:"司马懿", Str:200, Int:250, Hp:3000, Speed:85, Enemy:true },
  { Id:"siMaZhao", Name:"司马昭", Str:170, Int:190, Hp:2000, Speed:75, Enemy:true },
  { Id:"siMaShi", Name:"司马师", Str:180, Int:195, Hp:2200, Speed:78, Enemy:true },
  { Id:"guoHuai", Name:"郭淮", Str:160, Int:160, Hp:1800, Speed:70, Enemy:true },
  { Id:"sunLi", Name:"孙礼", Str:175, Int:100, Hp:1900, Speed:72, Enemy:true },
];
let gAdded = 0;
for (const g of newGenerals) {
  if (!exist.has(g.Id)) { generals.push(g); gAdded++; }
}
fs.writeFileSync(gp, JSON.stringify(generals, null, 2) + "\n");
console.log("generals added:", gAdded, "total:", generals.length);

// 2. 补 ch9 北伐中原
const cp = "game/data/story/chapters.json";
const chapters = JSON.parse(fs.readFileSync(cp, "utf8"));
if (!chapters.some(c => c.Id === "ch9")) {
  chapters.push({
    Id: "ch9",
    Title: "第九章 北伐中原",
    StartFlag: "ch9_begin",
    EndFlag: "ch9_end",
    Intro: [
      "荆州失陷，关羽殒命——先帝誓师伐吴，却病逝白帝城。",
      "诸葛亮继承遗志，出师北伐——",
      "五丈原前，与宿命之敌司马懿，决一死战！"
    ]
  });
  fs.writeFileSync(cp, JSON.stringify(chapters, null, 2) + "\n");
  console.log("ch9 added, total:", chapters.length);
} else { console.log("ch9 exists"); }