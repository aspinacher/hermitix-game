// 导出 ch1 三图触发器要点（生成 docs/01-总览/攻略/第一章.md 的数据底稿）
const fs = require("fs");
const root = "D:/workspace/hermitix-game/rotk-myriad/game/data/maps/";
for (const m of ["xuzhou", "world1", "cave1"]) {
  const j = JSON.parse(fs.readFileSync(root + m + ".json", "utf8"));
  console.log("=== " + m + "（" + j.Name + "）===");
  (j.Exits || []).forEach(e => console.log("  出口: (" + e.X + "," + e.Y + ") -> " + e.ToMap + " (" + e.ToX + "," + e.ToY + ")"));
  (j.Npcs || []).forEach(n => console.log("  NPC: (" + n.X + "," + n.Y + ") " + n.Name + (n.SetFlag ? " [SetFlag=" + n.SetFlag + "]" : "") + (n.RequiresFlag ? " [Requires=" + n.RequiresFlag + "]" : "")));
  (j.Triggers || []).forEach(t => {
    console.log("  触发: (" + t.X + "," + t.Y + ") Flag=" + t.Flag + (t.NeedFlag ? " Need=" + t.NeedFlag : "") + (t.Battle ? " 战斗=" + t.Battle.Name + "(" + (t.Battle.Enemies || []).join("+") + ")" : "") + (t.JoinIds ? " 入队=" + t.JoinIds.join("+") : "") + (t.Gold ? " 金=" + t.Gold : "") + (t.SetFlag ? " Set=" + t.SetFlag : "") + (t.Before && t.Before[0] ? " | " + t.Before[0] : ""));
  });
  (j.Encounters || []).forEach(e => console.log("  遭遇: " + e.Name + " 敌=" + (e.Enemies || []).join("+") + " 率=" + e.Rate));
}
