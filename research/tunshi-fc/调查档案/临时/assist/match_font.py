#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""位图匹配 v3：中心对齐 + 缩放适配；多字体多字号。
用法:
  python match_font.py build        # 预计算缓存
  python match_font.py 0 1 2 ...    # 单字形 top 候选
  python match_font.py --val        # 用 72-143 CSV 验证
"""
import sys, os, csv, unicodedata
HERE = os.path.dirname(os.path.abspath(__file__))
PAR = os.path.dirname(HERE)
sys.path.append(PAR)
from png_glyph import libA, glyph16b, CORRECT, MSB
from PIL import Image, ImageDraw, ImageFont
import numpy as np

FONTS = [r"C:/Windows/Fonts/simsun.ttc", r"C:/Windows/Fonts/simhei.ttf",
         r"C:/Windows/Fonts/msyh.ttc", r"C:/Windows/Fonts/simkai.ttf"]
SIZES = [12, 13, 14]
CACHE = os.path.join(HERE, ".cand_cache2.npz")
RANGES = [(0x3400, 0x4DBF), (0x4E00, 0x9FFF), (0xF900, 0xFAFF)]
S, PAD, SH = 16, 4, 2
CS = S + 2 * PAD

def build_cache():
    chars = set()
    for lo, hi in RANGES:
        for u in range(lo, hi):
            if unicodedata.category(chr(u)) in ("Lo", "So"):
                chars.add(chr(u))
    chars = sorted(chars)
    mats = []
    for fp in FONTS:
        for size in SIZES:
            font = ImageFont.truetype(fp, size)
            arr = np.zeros((len(chars), CS, CS), dtype=bool)
            for i, ch in enumerate(chars):
                img = Image.new("L", (30, 30), 0)
                d = ImageDraw.Draw(img)
                d.text((7, 4), ch, font=font, fill=255)
                a = np.array(img) > 100
                ys, xs = np.where(a)
                if len(ys) == 0:
                    continue
                y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
                c = a[y0:y1 + 1, x0:x1 + 1]
                h, w = c.shape
                sc = min(1.0, S / max(h, w))
                if sc < 1.0:
                    nw, nh = max(1, int(round(w * sc))), max(1, int(round(h * sc)))
                    c = np.array(Image.fromarray((c * 255).astype(np.uint8)).resize((nw, nh), Image.NEAREST)) > 100
                    h, w = c.shape
                cy = PAD + (16 - h) // 2
                cx = PAD + (16 - w) // 2
                arr[i, cy:cy + h, cx:cx + w] = c[:h, :w]
            mats.append(arr.astype(np.uint8))
    np.savez_compressed(CACHE, chars=np.array(chars), **{f"f{i}": mats[i] for i in range(len(mats))})
    print(f"cache built: {len(chars)} chars, {len(mats)} groups")

def load_cache():
    z = np.load(CACHE, allow_pickle=True)
    chars = [str(c) for c in z["chars"]]
    mats = [z[f"f{i}"] for i in range(len(z.files) - 1)]
    return chars, mats

def match_one(gid, chars, mats, topk=10):
    tgt = np.array(glyph16b(libA(gid), CORRECT, MSB), dtype=bool)
    tf = tgt.reshape(-1).astype(np.float32)
    ink_t = np.count_nonzero(tgt)
    best = np.zeros(len(chars), dtype=np.float32)
    for dy in range(-SH, SH + 1):
        for dx in range(-SH, SH + 1):
            for M in mats:
                sub = M[:, PAD + dy:PAD + dy + 16, PAD + dx:PAD + dx + 16]
                subf = sub.reshape(len(chars), -1).astype(np.float32)
                ink_c = subf.sum(axis=1)
                inter = subf @ tf
                denom = ink_t + ink_c
                dice = np.where(denom > 0, 2 * inter / np.maximum(denom, 1e-6), 0)
                best = np.maximum(best, dice)
    order = np.argsort(-best)[:topk]
    return [(chars[j], float(best[j])) for j in order]

if __name__ == "__main__":
    if "build" in sys.argv:
        build_cache()
    elif "--val" in sys.argv:
        rows = list(csv.DictReader(open(os.path.join(PAR, "READ_glyphs_072_143.csv"), encoding="utf-8-sig")))
        chars, mats = load_cache()
        ok1 = ok5 = n = 0
        for r in rows:
            gid = int(r["glyph_id_dec"]); truth = r["hanzi"]
            res = match_one(gid, chars, mats)
            n += 1
            tops = [c for c, _ in res]
            if tops[0] == truth: ok1 += 1
            elif truth in tops: ok5 += 1
            else: print(f"MISS g{gid} truth={truth} got={tops[:6]}")
        print(f"validation: top1={ok1}/{n} top5={ok5}/{n}")
    else:
        glyphs = [int(a) for a in sys.argv[1:] if not a.startswith("--")]
        chars, mats = load_cache()
        for gid in glyphs:
            res = match_one(gid, chars, mats)
            print(f"g{gid:3d}(0x{gid:02X}): " + "  ".join(f"{c}:{s:.2f}" for c, s in res))
