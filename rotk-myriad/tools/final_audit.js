const path = require("path");
const root = path.resolve(__dirname, "..");
const g=require(root+"/game/data/generals.json");
const items=require(root+"/game/data/items.json");
const ch=require(root+"/game/data/story/chapters.json");
const fs=require("fs");
const mapsDir = root+"/game/data/maps/";
let maps=0,npcs=0,trigs=0,battles=0;
const missing=[];
fs.readdirSync(mapsDir).forEach(f=>{
  const m=JSON.parse(fs.readFileSync(mapsDir+f,"utf8"));
  maps++; npcs+=(m.Npcs||[]).length; trigs+=(m.Triggers||[]).length;
  (m.Triggers||[]).forEach(t=>{
    if(t.Battle){battles++;
      (t.Battle.Enemies||[]).forEach(e=>{if(!g.find(x=>x.Id===e))missing.push(f+":"+e);});
    }
  });
});
console.log("generals:",g.length,"items:",items.length,"chapters:",ch.length);
console.log("maps:",maps,"npcs:",npcs,"triggers:",trigs,"battles:",battles);
const vc=fs.readdirSync(root+"/game/assets/voice/default").filter(f=>f.endsWith(".mp3")).length;
console.log("voice_mp3:",vc);
console.log("missing_generals:",missing.length===0?"NONE":missing.join(","));