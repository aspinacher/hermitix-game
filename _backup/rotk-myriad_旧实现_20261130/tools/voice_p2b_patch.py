# -*- coding: utf-8 -*-
"""P2b 增量补产：manifest 419 条 vs 已有音频，缺失项分批生成（batch=6, gap 1s，防限流）。

用法: C:/Python314/python.exe tools/voice_p2b_patch.py
"""
import edge_tts, json, asyncio, os

manifest = json.load(open("game/data/voice_manifest.json", encoding="utf-8"))
items = manifest["items"]
outdir = "game/assets/voice/default"

CN_VOICES = {
    "\u66f9\u64cd": "zh-CN-YunjianNeural",
    "\u5218\u5907": "zh-CN-YunxiNeural",
    "\u5173\u7fbd": "zh-CN-YunyangNeural",
    "\u5f20\u98de": "zh-CN-YunjianNeural",
    "\u5357\u534e\u8001\u4ed9": "zh-CN-YunyeNeural",
    "system": "zh-CN-YunxiNeural",
}
DEFAULT_VOICE = "zh-CN-YunxiNeural"
BATCH = 6

async def gen(item):
    out = outdir + "/" + item["id"] + ".mp3"
    if os.path.exists(out) and os.path.getsize(out) > 1000:
        return item["id"], "skip"
    voice = CN_VOICES.get(item["speaker"], DEFAULT_VOICE)
    text = item["speech"] or item["text"]
    if not text:
        return item["id"], "empty"
    for attempt in range(3):
        try:
            tts = edge_tts.Communicate(text, voice, rate="-5%")
            await tts.save(out)
            if os.path.exists(out) and os.path.getsize(out) > 500:
                return item["id"], "ok"
        except Exception as e:
            await asyncio.sleep(2 * (attempt + 1))
    return item["id"], "fail"

async def main():
    todo = [it for it in items if not (os.path.exists(outdir + "/" + it["id"] + ".mp3") and os.path.getsize(outdir + "/" + it["id"] + ".mp3") > 1000)]
    print("to generate:", len(todo), flush=True)
    ok = fail = empty = 0
    for i in range(0, len(todo), BATCH):
        batch = todo[i:i + BATCH]
        results = await asyncio.gather(*[gen(it) for it in batch], return_exceptions=True)
        for r in results:
            if isinstance(r, Exception):
                fail += 1
                print("FAIL:", repr(r)[:120], flush=True)
            else:
                _, status = r
                if status == "ok": ok += 1
                elif status == "empty": empty += 1
        print("progress: %d/%d ok=%d fail=%d" % (min(i + BATCH, len(todo)), len(todo), ok, fail), flush=True)
        await asyncio.sleep(1)
    print("P2b done: ok=%d empty=%d fail=%d" % (ok, empty, fail), flush=True)

asyncio.run(main())
