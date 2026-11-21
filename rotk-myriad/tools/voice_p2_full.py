# P2 full voice generation: 338 lines (skip P1 existing 20)
import edge_tts, json, asyncio, os

manifest = json.load(open("game/data/voice_manifest.json", encoding="utf-8"))
items = manifest["items"]
outdir = "game/assets/voice/default"
os.makedirs(outdir, exist_ok=True)

VOICE_MAP = {
    "narrator": "zh-CN-YunxiNeural",
    "caocao": "zh-CN-YunjianNeural",
}
CN_VOICES = {
    "\u66f9\u64cd": "zh-CN-YunjianNeural",
    "\u5218\u5907": "zh-CN-YunxiNeural",
    "\u5173\u7fbd": "zh-CN-YunyangNeural",
    "\u5f20\u98de": "zh-CN-YunjianNeural",
    "\u5357\u534e\u8001\u4ed9": "zh-CN-YunyeNeural",
    "system": "zh-CN-YunxiNeural",
}
DEFAULT_VOICE = "zh-CN-YunxiNeural"

async def gen(item):
    out = outdir + "/" + item["id"] + ".mp3"
    if os.path.exists(out) and os.path.getsize(out) > 1000:
        return item["id"], "skip"
    voice = CN_VOICES.get(item["speaker"], DEFAULT_VOICE)
    text = item["speech"] or item["text"]
    if not text:
        return item["id"], "empty"
    tts = edge_tts.Communicate(text, voice, rate="-5%")
    await tts.save(out)
    return item["id"], "ok"

async def main():
    ok = 0; skip = 0; fail = 0; empty = 0
    results = await asyncio.gather(*[gen(it) for it in items], return_exceptions=True)
    for r in results:
        if isinstance(r, Exception):
            fail += 1
            print("FAIL:", r)
        else:
            _, status = r
            if status == "ok": ok += 1
            elif status == "skip": skip += 1
            else: empty += 1
    print("P2 done: ok=%d skip=%d empty=%d fail=%d" % (ok, skip, empty, fail))

asyncio.run(main())