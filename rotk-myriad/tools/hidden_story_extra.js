const fs = require("fs");
const extra = [
  { map:"baimapo.json", X:1, Y:1, Flag:"hs_zhuLing", NeedFlag:"ch2_begin",
    Before:["白马坡古驿道旁，一座废弃的烽火台下压着一杆铁枪。","枪身厚重——中垒校尉的制式装备，主人治军严谨。"],
    GiveItems:["ex_zhuLing"], After:["烽火台下铁枪——中垒·铁壁！（朱灵专武）"], SetFlag:"hs_zhuLing" },
  { map:"baimapo.json", X:2, Y:1, Flag:"hs_luZhao", NeedFlag:"ch2_begin",
    Before:["白马坡乱石堆中，一柄短刃插在石缝里，刃口犹锐。","石上刻着先登二字——陷阵之士的信物。"],
    GiveItems:["ex_luZhao"], After:["石缝短刃——先登·锐锋！（露昭专武）"], SetFlag:"hs_luZhao" },
];
let n = 0;
for (const h of extra) {
  const fp = "game/data/maps/" + h.map;
  const m = JSON.parse(fs.readFileSync(fp, "utf8"));
  if (m.Triggers && m.Triggers.some(t => t.Flag === h.Flag)) continue;
  if (!m.Triggers) m.Triggers = [];
  m.Triggers.push({ X:h.X, Y:h.Y, Flag:h.Flag, NeedFlag:h.NeedFlag, Before:h.Before, GiveItems:h.GiveItems, SetFlag:h.SetFlag, After:h.After });
  fs.writeFileSync(fp, JSON.stringify(m, null, 2) + "\n");
  n++;
}
console.log("extra injected:", n);