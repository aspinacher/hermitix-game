// 角色外观色号设定审计（tools/，规范见 docs/04-工程/文件位置规范.md §1.4）
// 用法：node tools/char_spec_audit.js
// 校验：①卡内每个色号 #RRGGBB 必出自 NesPal.cs / 美术规范.md §2 / §1.7 登记册三源之一
//       ②每张角色卡含必填字段（速览/五官/服饰/武器/标志特征/色号速查/出处）与可选字段（坐骑）
//       ③「标志特征」恰好 3 条验收锚点
//       ④「色号速查」与卡正文出现的色号集合严格一致（不多不少）
//       ⑤角色覆盖统计（generals.json 95 + 剧情专属 8）
const fsx = require("fs");
const pathx = require("path");
const root = "D:/workspace/hermitix-game/rotk-myriad";
const docPath = pathx.join(root, "docs/03-美术/角色外观色号设定.md");

// ---- 1. 取色源 ----
const nesSrc = fsx.readFileSync(pathx.join(root, "game/scripts/Core/NesPal.cs"), "utf8");
const approved = new Map(); // hex -> 来源名
for (const m of nesSrc.matchAll(/C\((0x[0-9A-Fa-f]{2}), (0x[0-9A-Fa-f]{2}), (0x[0-9A-Fa-f]{2})\)/g)) {
  const hex = "#" + [m[1], m[2], m[3]].map(h => h.slice(2).toUpperCase()).join("");
  approved.set(hex, "NesPal");
}
const artSrc = fsx.readFileSync(pathx.join(root, "docs/03-美术/美术规范.md"), "utf8");
for (const m of artSrc.matchAll(/#([0-9A-Fa-f]{6})/g)) approved.set("#" + m[1].toUpperCase(), "美术规范");

// ---- 2. 提案色登记册（§1.7 表格里的 hex）----
const doc = fsx.readFileSync(docPath, "utf8");
const regSec = doc.split("### 1.7")[1] || "";
const regHexes = new Set([...regSec.matchAll(/#[0-9A-Fa-f]{6}/g)].map(m => m[0].toUpperCase()));

const HEX = /#[0-9A-Fa-f]{6}/g;

// ---- 3. 切角色卡 ----
const lines = doc.split("\n");
const cards = [];
let cur = null;
for (const ln of lines) {
  const h = ln.match(/^### ([345]\.\d+)\s+(.+)$/);
  if (h) { if (cur) cards.push(cur); cur = { no: h[1], title: h[2], lines: [] }; continue; }
  if (/^## /.test(ln)) { if (cur) { cards.push(cur); cur = null; } continue; }
  if (cur) cur.lines.push(ln);
}
if (cur) cards.push(cur);

const REQUIRED = [
  ["速览", /\*\*速览\*\*/],
  ["五官", /\*\*五官\*\*/],
  ["服饰", /\*\*服饰/],
  ["武器", /\*\*武器/],
  ["标志特征", /\*\*标志特征/],
  ["色号速查", /\*\*色号速查\*\*/],
  ["出处", /\*\*出处\*\*/],
];
const OPTIONAL = [["坐骑", /\*\*坐骑/]];
let bad = [];
const cardIds = new Map();
for (const card of cards) {
  if (/待建|建卡进度|进度（/.test(card.title)) continue;
  const body = card.lines.join("\n");
  for (const [name, re] of REQUIRED) {
    if (!re.test(body)) bad.push(card.no + " " + card.title + " 缺字段: " + name);
  }
  const idxFeat = card.lines.findIndex(l => l.includes("**标志特征"));
  const featBlock = idxFeat >= 0 ? card.lines.slice(idxFeat, idxFeat + 3).join("\n") : "";
  const anchors = [...featBlock.matchAll(/[①②③④⑤]/g)].length;
  if (anchors !== 3) bad.push(card.no + " " + card.title + " 验收锚点数=" + anchors + "（须=3）");
  const bodyNoSpeed = card.lines.filter(l => !l.includes("**色号速查**")).join("\n");
  const used = new Set([...bodyNoSpeed.matchAll(HEX)].map(m => m[0].toUpperCase()));
  const speedLine = card.lines.find(l => l.includes("**色号速查**")) || "";
  const listed = new Set([...speedLine.matchAll(HEX)].map(m => m[0].toUpperCase()));
  for (const h of used) if (!listed.has(h)) bad.push(card.no + " " + card.title + " 色号速查漏: " + h);
  for (const h of listed) if (!used.has(h)) bad.push(card.no + " " + card.title + " " + h + " 速查列了但卡内未用");
  for (const h of used) {
    if (!approved.has(h) && !regHexes.has(h)) bad.push(card.no + " " + card.title + " 无据色号: " + h);
  }
  const idm = card.title.match(/（([a-zA-Z]+)）/);
  if (idm) cardIds.set(idm[1], card.no);
}

// ---- 4. 覆盖统计 ----
const generals = JSON.parse(fsx.readFileSync(pathx.join(root, "game/data/generals.json"), "utf8"));
const storyIds = ["lvbu", "sunquan", "zhouyu", "ganning", "xuhuang", "huatuo", "zuoci", "zhangjiao"];
const genIds = generals.map(g => g.Id);
const coveredGen = genIds.filter(i => cardIds.has(i));
const coveredStory = storyIds.filter(i => cardIds.has(i));

console.log("== 角色外观色号设定审计 ==");
console.log("NesPal 取色:", [...approved.values()].filter(v => v === "NesPal").length, "色 | 美术规范取色:", [...approved.values()].filter(v => v === "美术规范").length, "色");
console.log("角色卡:", cards.filter(c => !/待建|建卡进度|进度（/.test(c.title)).length, "张");
console.log("武将覆盖: " + coveredGen.length + "/" + genIds.length + " | 剧情专属覆盖: " + coveredStory.length + "/8");
if (bad.length) { console.log(""); console.log("-- 问题 " + bad.length + " 条 --"); for (const b of bad) console.log("BAD", b); process.exit(1); }
console.log("");
console.log("OK: 全部色号有据、字段齐全、速查一致、锚点=3");
