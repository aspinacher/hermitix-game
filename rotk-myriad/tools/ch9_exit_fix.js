const fs = require("fs");
const hzp = "game/data/maps/hanzhong.json";
const hz = JSON.parse(fs.readFileSync(hzp, "utf8"));
hz.Exits = (hz.Exits || []).map(function(e) {
  if (e.ToMap === "wuzhangyuan") return { X: 8, Y: 1, ToMap: "wuzhangyuan", ToX: 8, ToY: 10 };
  return e;
});
fs.writeFileSync(hzp, JSON.stringify(hz, null, 2) + "\n");
console.log("hanzhong exit moved to (8,1) walkable");