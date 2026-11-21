# -*- coding: utf-8 -*-
"""P1 试产 20 条语音（edge-tts 生成，声线按角色分配）。"""
import json, asyncio, edge_tts, os

manifest = json.load(open("game/data/voice_manifest.json", encoding="utf-8"))
items = manifest["items"]

# P1 试产 20 条：战斗 7 + 引言 5 + 对话 8
picked = []
seen = {"dlg": 0, "intro": 0, "bat": 0}
for it in items:
    d = it["domain"]
    if d == "bat" and seen["bat"] < 7:
        picked.append(it); seen["bat"] += 1
    elif d == "intro" and seen["intro"] < 5:
        picked.append(it); seen["intro"] += 1
    elif d == "dlg" and seen["dlg"] < 8:
        sp = it["speaker"]
        if sp in ("narrator", "曹操", "刘备", "关羽", "张飞", "董卓", "南华老仙"):
            picked.append(it); seen["dlg"] += 1
    if len(picked) >= 20:
        break

# 补足
if len(picked) < 20:
    picked_ids = {p["id"] for p in picked}
    for it in items:
        if it["id"] not in picked_ids and it["domain"] == "dlg":
            picked.append(it)
            picked_ids.add(it["id"])
        if len(picked) >= 20:
            break

os.makedirs("game/assets/voice/default", exist_ok=True)

VOICE_MAP = {
    "narrator": "zh-CN-YunxiNeural",
    "曹操": "zh-CN-YunjianNeural",
    "刘备": "zh-CN-YunxiNeural",
    "关羽": "zh-CN-YunyangNeural",
    "张飞": "zh-CN-YunjianNeural",
    "南华老仙": "zh-CN-YunyeNeural",
    "system": "zh-CN-YunxiNeural",
}
DEFAULT_VOICE = "zh-CN-YunxiNeural"

async def gen(item):
    voice = VOICE_MAP.get(item["speaker"], DEFAULT_VOICE)
    text = item["speech"] or item["text"]
    out = "game/assets/voice/default/" + item["id"] + ".mp3"
    tts = edge_tts.Communicate(text, voice, rate="-5%")
    await tts.save(out)
    return item["id"]

async def main():
    tasks = [gen(it) for it in picked]
    results = await asyncio.gather(*tasks, return_exceptions=True)
    ok = 0
    fail = 0
    for r in results:
        if isinstance(r, Exception):
            print("FAIL:", r)
            fail += 1
        else:
            ok += 1
    print("P1 done: %d ok / %d fail" % (ok, fail))
    for it in picked:
        p = "game/assets/voice/default/" + it["id"] + ".mp3"
        sz = os.path.getsize(p) if os.path.exists(p) else 0
        print("  %s [%s] %dB" % (it["id"], it["speaker"], sz))

asyncio.run(main())
