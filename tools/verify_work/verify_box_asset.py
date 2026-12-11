import json
from PIL import Image

VW = r"D:\WorkSpace\hermitix-game\tools\verify_work"
GAME = r"D:\WorkSpace\hermitix-game\rotk-myriad\game\assets"
DUMP = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump"

# 1) read dialog_box_truth.json metadata
meta = open(GAME + r"\dialog_box_truth.json", encoding="utf-8").read()
print("dialog_box_truth.json:", meta[:400])

# 2) asset vs truth region comparison
asset = Image.open(GAME + r"\dialog_box_truth.png").convert("RGB")
truth = Image.open(DUMP + r"\png_09_story_1.png").convert("RGB")
print("asset size:", asset.size)
region = truth.crop((49, 145, 49 + 158, 145 + 78))
print("truth region size:", region.size)

aw, ah = asset.size
rw, rh = region.size
W, H = min(aw, rw), min(ah, rh)
ap, rp = asset.load(), region.load()
mism = 0; total = 0; samples = []
for y in range(H):
    for x in range(W):
        a = ap[x, y]; t = rp[x, y]
        total += 1
        if a != t:
            mism += 1
            if len(samples) < 10:
                samples.append({"xy": [x, y], "asset": list(a), "truth": list(t)})
print("asset-vs-truth-region: mismatch=%d/%d (%.4f%%)" % (mism, total, 100.0 * mism / total))
print("samples", json.dumps(samples))

# 3) side-by-side evidence image (3x)
a3 = asset.resize((asset.width * 3, asset.height * 3), Image.NEAREST)
r3 = region.resize((region.width * 3, region.height * 3), Image.NEAREST)
canvas = Image.new("RGB", (a3.width + r3.width + 12, max(a3.height, r3.height)), (40, 40, 40))
canvas.paste(r3, (0, 0))
canvas.paste(a3, (r3.width + 12, 0))
canvas.save(VW + r"\dialog_asset_vs_truth.png")
print("saved side-by-side")
