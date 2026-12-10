# -*- coding: utf-8 -*-
"""第 5 轮(收尾)：内嵌点阵 strike 模板（simsun 12-14 / msgothic 10-14,16）+ 与轮廓池联合。"""
import json, os, sys, random, time
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")
FONTS_DIR = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts")
SIZE = 11
SHIFTS1 = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]

def render_cov(font, ch, size=SIZE):
    tmp = Image.new("L", (60, 60), 0)
    ImageDraw.Draw(tmp).text((6, 6), ch, fill=255, font=font)
    bb = tmp.getbbox()
    if bb is None: return None
    cov = tmp.crop(bb).resize((size, size), Image.BOX)
    return np.asarray(cov, np.float32) / 255.0

def build_pool(fontfile, px):
    font = ImageFont.truetype(os.path.join(FONTS_DIR, fontfile), px)
    d = {}
    for cp in range(0x4E00, 0xA000):
        ch = chr(cp)
        c = render_cov(font, ch)
        if c is not None: d[ch] = c.reshape(-1)
    chars = sorted(d)
    return chars, np.stack([d[ch] for ch in chars]).astype(np.float32)

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
img = Image.open(os.path.join(ASSETS, "font_hanzi.png"))
arr = (np.array(img.convert("L")) != 0)
NC = arr.shape[1] // 11
def cell_mask(idx):
    r, c = divmod(idx, NC)
    return arr[r*11:(r+1)*11, c*11:(c+1)*11]

def shift_mat(A, dx, dy):
    M = A.shape[0]
    B = np.zeros_like(A)
    x0, x1 = max(0, dx), min(SIZE, SIZE + dx)
    y0, y1 = max(0, dy), min(SIZE, SIZE + dy)
    if x1 <= x0 or y1 <= y0: return B
    s = A.reshape(M, SIZE, SIZE); d = B.reshape(M, SIZE, SIZE)
    d[:, y0:y1, x0:x1] = s[:, y0-dy:y1-dy, x0-dx:x1-dx]
    return B

def cos_scores(A, B, shifts=SHIFTS1):
    nb = np.linalg.norm(B, axis=1) + 1e-9
    acc = np.full((A.shape[0], B.shape[0]), -1.0, np.float32)
    for (dx, dy) in shifts:
        Ash = shift_mat(A, dx, dy)
        D = Ash @ B.T
        na = np.linalg.norm(Ash, axis=1, keepdims=True) + 1e-9
        v = D / (na * nb[None, :])
        np.maximum(acc, v, out=acc)
    return acc

random.seed(20260207)
cand = [i for i, ch in cm.items() if i >= 0x100 and i < 2880 and 0x4E00 <= ord(ch) <= 0x9FFF]
sample_all = [(i, cm[i]) for i in random.sample(cand, 250)]
A_all = np.stack([cell_mask(i).reshape(-1) for i in [s[0] for s in sample_all]]).astype(np.float32)

def evaluate(matrices, tag):
    # matrices: list of (chars, cov)；先各自算分，再按字符对齐取 max
    S = None; uchars = None
    for chars, M in matrices:
        s = cos_scores(A_sel, M)
        if S is None:
            S = s; uchars = list(chars)
        else:
            idx = {ch: i for i, ch in enumerate(chars)}
            cols = np.array([idx[ch] for ch in uchars])
            np.maximum(S, s[:, cols], out=S)
    ch2u = {ch: i for i, ch in enumerate(uchars)}
    top1 = top3 = 0
    for r, (idx2, tch) in enumerate(sample):
        row = S[r]; u = ch2u.get(tch)
        rank = int((row > row[u]).sum()) + 1 if (u is not None and row[u] >= 0) else None
        if rank == 1: top1 += 1
        if rank is not None and rank <= 3: top3 += 1
    n = len(sample)
    print(json.dumps({"tag": tag, "pool": len(uchars), "top1": round(top1/n, 4), "top3": round(top3/n, 4)}), flush=True)

pools = []
t0 = time.time()
for ff, px in [("simsun.ttc", 12), ("simsun.ttc", 13), ("simsun.ttc", 14),
                ("msgothic.ttc", 10), ("msgothic.ttc", 12), ("msgothic.ttc", 14), ("msgothic.ttc", 16)]:
    chars, M = build_pool(ff, px)
    pools.append(((ff, px), chars, M))
    print("built", ff, px, len(chars), "%.1fs" % (time.time() - t0), flush=True)

# 样本取各池字符交集
common = None
for _, chars, _ in pools:
    s = set(chars)
    common = s if common is None else (common & s)
sample = [x for x in sample_all if x[1] in common]
A_sel = np.stack([cell_mask(i).reshape(-1) for i in [s[0] for s in sample]]).astype(np.float32)
print("sample on common:", len(sample), flush=True)
for (ff, px), chars, M in pools:
    evaluate([(chars, M)], "bitmap " + ff + "@" + str(px))
evaluate([(c, m) for _, c, m in pools], "bitmap union")
# 与轮廓池(第2轮覆盖率)联合
z = np.load(os.path.join(HERE, "pool_cov.npz"))
HF = ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"]
outline = [(list(z["chars"]), z["cov_" + ff].astype(np.float32)) for ff in HF]
evaluate(outline + [(c, m) for _, c, m in pools], "outline6 + bitmap union")