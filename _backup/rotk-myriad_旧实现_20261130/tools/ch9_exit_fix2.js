const fs = require("fs");
const wp = "game/data/maps/wuzhangyuan.json";
const wz = JSON.parse(fs.readFileSync(wp, "utf8"));
wz.Exits = [{ X: 8, Y: 11, ToMap: "hanzhong", ToX: 8, ToY: 1 }];
fs.writeFileSync(wp, JSON.stringify(wz, null, 2) + "\n");
console.log("wuzhangyuan exit dest fixed to hanzhong(8,1)");