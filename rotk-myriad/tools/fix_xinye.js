const fs = require("fs");
const p = "game/data/maps/xinye.json";
const m = JSON.parse(fs.readFileSync(p, "utf8"));
console.log("map size:", m.Width, "x", m.Height);
// 移除越界触发器
m.Triggers = m.Triggers.filter(t => !(t.Flag === "hs_zhouCang" || t.Flag === "hs_guanPing"));
// 在安全坐标重新注入
m.Triggers.push({ X:2, Y:1, Flag:"hs_zhouCang", NeedFlag:"ch3_begin",
  Before:["新野城角，一黑脸大汉独坐饮酒，身旁放着一柄厚背刀。","\u300e俺周仓，愿为关将军扛刀终身！这柄刀，赠予同道。\u300f"],
  GiveItems:["ex_zhouCang"], SetFlag:"hs_zhouCang",
  After:["接过厚背刀——扛刀·忠仆！（周仓专武）"] });
m.Triggers.push({ X:3, Y:1, Flag:"hs_guanPing", NeedFlag:"ch3_begin",
  Before:["演武场角落，少年正在练刀，招式有三分关羽的影子。","\u300e我是关平。这柄刀随我多年，赠予可信之人。\u300f"],
  GiveItems:["ex_guanPing"], SetFlag:"hs_guanPing",
  After:["少年递过长刀——承志·少刃！（关平专武）"] });
fs.writeFileSync(p, JSON.stringify(m, null, 2) + "\n");
console.log("fixed xinye triggers:", m.Triggers.length);