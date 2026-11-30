const fs = require("fs");
const wp = "game/data/maps/wuzhangyuan.json";
const old = JSON.parse(fs.readFileSync(wp, "utf8"));
const rows = [
  "################",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#..............#",
  "#######..#######"
];
const fixed = {
  Id: "wuzhangyuan",
  Name: "Wuzhangyuan",
  IsWorld: false,
  W: 16,
  H: 12,
  Tiles: rows,
  Exits: [{ X: 8, Y: 11, ToMap: "hanzhong", ToX: 8, ToY: 0 }],
  Npcs: [],
  Triggers: old.Triggers,
  Encounters: []
};
fs.writeFileSync(wp, JSON.stringify(fixed, null, 2) + "\n");
console.log("wuzhangyuan fixed");

const hzp = "game/data/maps/hanzhong.json";
const hz = JSON.parse(fs.readFileSync(hzp, "utf8"));
hz.Exits = (hz.Exits || []).map(function(e) {
  if (e.To === "wuzhangyuan") return { X: 8, Y: 0, ToMap: "wuzhangyuan", ToX: 8, ToY: 10 };
  return e;
});
fs.writeFileSync(hzp, JSON.stringify(hz, null, 2) + "\n");
console.log("hanzhong exit fixed");