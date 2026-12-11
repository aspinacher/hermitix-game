# -*- coding: utf-8 -*-
# 数值判定：ROM 布局海洋掩码 vs tstd2 海洋掩码——遍历映射假设（转置/翻转/缩放）取最优相关。只读图片转数组，输出数字。
import os, json
import numpy as np
from PIL import Image
MW = os.path.join(os.path.dirname(os.path.abspath(__file__)), "map_work")
REF = os.path.abspath(os.path.join(MW, "..", "..", "rotk-myriad", "reference", "tstd2", "map.png"))

def load_gray(p, size=None):
    im = Image.open(p).convert('L')
    if size: im = im.resize(size, Image.NEAREST)
    return np.asarray(im, dtype=np.float32) / 255.0

# ROM 海洋掩码（layout_sea9.png：白=类海）
rom = load_gray(os.path.join(MW, "layout_sea9.png"))   # 1024x256
# tstd2 海洋掩码（ocean mask：白=海）缩到 1024 宽
ref = load_gray(os.path.join(MW, "tstd2_ocean_mask.png"), (1024, int(1024 * Image.open(os.path.join(MW, "tstd2_ocean_mask.png")).height / Image.open(os.path.join(MW, "tstd2_ocean_mask.png")).width)))
print('rom mask:', rom.shape, ' ref mask:', ref.shape)
def corr(a, b):
    a = a - a.mean(); b = b - b.mean()
    d = np.sqrt((a*a).sum() * (b*b).sum())
    return float((a*b).sum() / d) if d > 0 else 0.0

# 参照缩到与 ROM 同尺寸后，遍历 8 种方向假设
ref_s = np.asarray(Image.fromarray((ref*255).astype(np.uint8)).resize((rom.shape[1], rom.shape[0]), Image.BILINEAR), dtype=np.float32)/255.0
results = {}
for name, t in {
  "direct": ref_s,
  "flipH": np.fliplr(ref_s),
  "flipV": np.flipud(ref_s),
  "rot180": np.rot90(ref_s, 2),
  "transpose": ref_s.T,
  "trans_flipH": np.fliplr(ref_s.T),
  "trans_flipV": np.flipud(ref_s.T),
  "rot90": np.rot90(ref_s, 1),
}.items():
    results[name] = round(corr(rom, t if t.shape == rom.shape else t.T), 4)
print("correlations (rom sea9 vs tstd2 ocean):")
for k, v in sorted(results.items(), key=lambda kv: -kv[1]):
    print("  %-12s %.4f" % (k, v))
best = max(results.items(), key=lambda kv: kv[1])
print("BEST:", best[0], best[1], "->", "MATCH" if best[1] > 0.3 else "NO-MATCH")