// P0 修复：五丈原地图 + 北伐路线触发器
const fs = require("fs");
const mapsDir = "game/data/maps/";

// 五丈原决战地图（16x12 复用 cave1 尺寸规格）
const wuzhangyuan = {
  Id: "wuzhangyuan",
  Name: "五丈原",
  IsWorld: false,
  Exits: [{ To: "hanzhong", X: 8, Y: 11 }],
  Npcs: [],
  Triggers: [
    {
      X: 8, Y: 1,
      Flag: "t_wuzhangyuan",
      NeedFlag: "ch9_begin",
      Before: [
        "五丈原秋风萧瑟，魏军大营旌旗蔽日。",
        "司马懿出阵：\u300e诸葛村夫！你上知天文下知地理，可识得天下大势？\u300f",
        "诸葛亮摇扇微笑：\u300e仲达，天下大势，分久必合——今日便做个了断！\u300f"
      ],
      Battle: {
        Name: "五丈原决战",
        Enemies: ["siMaYi", "siMaShi", "siMaZhao", "guoHuai", "sunLi"],
        CanFlee: false
      },
      SetFlag: "t_wuzhangyuan_win",
      Gold: 9999,
      After: [
        "司马懿败退，魏军大溃——",
        "秋风五丈原，出师未捷身先死；然北伐之志，永照汗青！",
        "『三国演义·万相书』一周目——完！感谢游玩！"
      ]
    }
  ],
  Tiles: []
};

const wp = mapsDir + "wuzhangyuan.json";
if (!fs.existsSync(wp)) {
  fs.writeFileSync(wp, JSON.stringify(wuzhangyuan, null, 2) + "\n");
  console.log("wuzhangyuan.json created");
} else { console.log("wuzhangyuan exists"); }

// 汉中地图加入五丈原出口（北伐入口）
const hzp = mapsDir + "hanzhong.json";
const hz = JSON.parse(fs.readFileSync(hzp, "utf8"));
if (!hz.Exits) hz.Exits = [];
if (!hz.Exits.some(e => e.To === "wuzhangyuan")) {
  hz.Exits.push({ To: "wuzhangyuan", X: 8, Y: 0 });
  fs.writeFileSync(hzp, JSON.stringify(hz, null, 2) + "\n");
  console.log("hanzhong exit to wuzhangyuan added");
} else { console.log("exit exists"); }

// 荆州尾注改指向 ch9（不再是待续）
const jzp = mapsDir + "jingzhou.json";
let jzRaw = fs.readFileSync(jzp, "utf8");
jzRaw = jzRaw.replace("感谢试玩！北伐篇待续……", "荆州的失守，拉开了北伐的序幕……（前往汉中，出师北伐！）");
fs.writeFileSync(jzp, jzRaw);
console.log("jingzhou ending updated");