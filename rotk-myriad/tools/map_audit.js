// 通用地图数据流完整性审计（tools/，规范见 docs/04-工程/文件位置规范.md §1.4）
// 用法：node tools/map_audit.js <mapId>...（如 jizhou baimapo guanyu_road）
const fs = require("fs");
const root = "D:/workspace/hermitix-game/rotk-myriad/game/data";
const maps = process.argv.slice(2);
if (maps.length === 0) { console.log("用法: node tools/map_audit.js <mapId>..."); process.exit(1); }
const generals = JSON.parse(fs.readFileSync(root + "/generals.json", "utf8"));
const items = JSON.parse(fs.readFileSync(root + "/items.json", "utf8"));
const genIds = new Set(generals.map(g => g.Id));
const itemIds = new Set(items.map(i => i.Id));
const mapIds = new Set(fs.readdirSync(root + "/maps").filter(f => f.endsWith(".json")).map(f => f.slice(0, -5)));
console.log("武将数:", genIds.size, "| 道具数:", itemIds.size, "| 已知地图:", mapIds.size);
let bad = [];
const stats = { triggers: 0, battles: 0, enemyRefs: 0, exits: 0, encounters: 0, joinRefs: 0, itemRefs: 0, setFlags: 0, needFlags: 0 };
const setFlagList = [];
const chkGen = (id, m, path, kind) => { if (!genIds.has(id)) bad.push(m + path + " " + kind + "不存在: " + id); };
for (const m of maps) {
  const fp = root + "/maps/" + m + ".json";
  if (!fs.existsSync(fp)) { console.log("BAD 地图不存在:", m); continue; }
  const j = JSON.parse(fs.readFileSync(fp, "utf8"));
  (j.Exits || []).forEach((e, i) => {
    stats.exits++;
    if (e.ToMap && !mapIds.has(e.ToMap)) bad.push(m + ".Exits[" + i + "] 出口目标无地图: " + e.ToMap);
    if (e.ToMap === m) bad.push(m + ".Exits[" + i + "] 出口指向自身");
  });
  (j.Encounters || []).forEach((e, i) => {
    stats.encounters++;
    (e.Enemies || []).forEach(en => { stats.enemyRefs++; chkGen(en, m, ".Encounters[" + i + "]", "遭遇敌将"); });
  });
  (j.Npcs || []).forEach((n, i) => {
    if (n.SetFlag) setFlagList.push(n.SetFlag);
    if (n.Shop && Array.isArray(n.Shop)) n.Shop.forEach(it => { stats.itemRefs++; if (!itemIds.has(it)) bad.push(m + ".Npcs[" + i + "].Shop 道具不存在: " + it); });
  });
  (j.Triggers || []).forEach((t, i) => {
    stats.triggers++;
    if (t.Battle) {
      stats.battles++;
      (t.Battle.Enemies || []).forEach(en => { stats.enemyRefs++; chkGen(en, m, ".Triggers[" + i + "].Battle", "战斗敌将"); });
    }
    (t.JoinIds || []).forEach(jid => { stats.joinRefs++; chkGen(jid, m, ".Triggers[" + i + "].JoinIds", "入队武将"); });
    if (t.SetFlag) { stats.setFlags++; setFlagList.push(t.SetFlag); }
    if (t.GiveItem) { stats.itemRefs++; if (!itemIds.has(t.GiveItem)) bad.push(m + ".Triggers[" + i + "] 奖励道具不存在: " + t.GiveItem); }
  });
}
for (const m of maps) {
  const j = JSON.parse(fs.readFileSync(root + "/maps/" + m + ".json", "utf8"));
  (j.Triggers || []).forEach((t, i) => {
    if (t.NeedFlag && t.NeedFlag !== "ch1_begin" && !t.NeedFlag.startsWith("pt") && !/^ch\d+_begin$/.test(t.NeedFlag)) {
      stats.needFlags++;
      if (!setFlagList.includes(t.NeedFlag) && t.NeedFlag !== "ch1_begin" && !t.NeedFlag.startsWith("pt")) bad.push(m + ".Triggers[" + i + "] NeedFlag 无人置位: " + t.NeedFlag);
    }
  });
}
console.log("统计:", JSON.stringify(stats));
if (bad.length) {
  console.log("BAD 未解析引用", bad.length, "条:");
  bad.slice(0, 30).forEach(u => console.log("  -", u));
} else {
  console.log("OK 所查地图全部引用可解析，旗标链闭环");
}
