# -*- coding: utf-8 -*-
"""第 4 轮(决定性)：em 锚定渲染 + 内嵌点阵 strike 探测。"""
import json, os, sys, random, time
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")
FONTS_DIR = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts")
SIZE = 11
SCALE = 4
SHIFTS1 = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
HANZI_FONTS = ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"]

def render_cov(font, ch, size=SIZE, scale=SCALE):
    tmp = Image.new("L", (size*scale + 16, size*scale + 16), 0)
    ImageDraw.Draw(tmp).text((8, 8), ch, fill=255, font=font)
    bb = tmp.getbbox()
    if bb is None: return None
    cov = tmp.crop(bb).resize((size, size), Image.BOX)
    return np.asarray(cov, np.float32) / 255.0

def render_cov_em(font, ch, mode, size=SIZE, scale=SCALE):
    S = size * scale
    asc, desc = font.getmetrics()
    can_w = S + 32; can_h = asc + desc + 32
    tmp = Image.new("L", (can_w, can_h), 0)
    bx, by = 8, asc + 8
    ImageDraw.Draw(tmp).text((bx, by), ch, fill=255, font=font, anchor="ls")
    if mode == "linebox":
        y0, h = by - asc, asc + desc
    else:
        top = int(round(0.88 * S))
        y0, h = by - top, S
    em = tmp.crop((bx, y0, bx + S, y0 + h))
    cov = em.resize((size, size), Image.BOX)
    return np.asarray(cov, np.float32) / 255.0

def build_cov(render_fn, fonts, tag):
    per = {}
    for ff in fonts:
        font = ImageFont.truetype(os.path.join(FONTS_DIR, ff), SIZE * SCALE)
        d = {}
        for cp in range(0x4E00, 0xA000):
            ch = chr(cp)
            c = render_fn(font, ch)
            if c is not None: d[ch] = c.reshape(-1)
        per[ff] = d
        print(tag, ff, len(d), flush=True)
    common = set(per[fonts[0]])
    for ff in fonts[1:]: common = common & set(per[ff])
    chars = sorted(common)
    mats = {ff: np.stack([per[ff][ch] for ch in chars]).astype(np.float32) for ff in fonts}
    return chars, mats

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

def iou_scores(A, B, shifts=SHIFTS1):
    sa = A.sum(1); sb = B.sum(1)
    acc = np.full((A.shape[0], B.shape[0]), -1.0, np.float32)
    for (dx, dy) in shifts:
        Ash = shift_mat(A, dx, dy)
        D = Ash @ B.T
        v = D / (sa[:, None] + sb[None, :] - D + 1e-9)
        np.maximum(acc, v, out=acc)
    return acc

random.seed(20260207)
cand = [i for i, ch in cm.items() if i >= 0x100 and i < 2880 and 0x4E00 <= ord(ch) <= 0x9FFF]
sample = [(i, cm[i]) for i in random.sample(cand, 250)]
A = np.stack([cell_mask(i).reshape(-1) for i in [s[0] for s in sample]]).astype(np.float32)

def evaluate(C, chars, tag):
    ch2u = {ch: i for i, ch in enumerate(chars)}
    top1 = top3 = 0
    for r, (idx, tch) in enumerate(sample):
        row = C[r]; u = ch2u.get(tch)
        rank = int((row > row[u]).sum()) + 1 if (u is not None and row[u] >= 0) else None
        if rank == 1: top1 += 1
        if rank is not None and rank <= 3: top3 += 1
    n = len(sample)
    print(json.dumps({"tag": tag, "top1": round(top1/n, 4), "top3": round(top3/n, 4)}), flush=True)

# --- 1) em 锚定渲染两种模式 ---
for mode in ("linebox", "ideo"):
    chars, mats = build_cov(lambda f, c: render_cov_em(f, c, mode), HANZI_FONTS, "em-" + mode)
    C = None
    for ff in HANZI_FONTS:
        s = cos_scores(A, mats[ff])
        C = s if C is None else np.maximum(C, s)
    evaluate(C, chars, "em-" + mode + " cos")
    C = None
    for ff in HANZI_FONTS:
        s = iou_scores(A, (mats[ff] >= 0.45).astype(np.float32))
        C = s if C is None else np.maximum(C, s)
    evaluate(C, chars, "em-" + mode + " iou")

# --- 2) 内嵌点阵 strike 探测 ---
def strike_probe(ff):
    out = []
    for size in (9, 10, 11, 12, 13, 14, 15, 16):
        try:
            font = ImageFont.truetype(os.path.join(FONTS_DIR, ff), size)
        except Exception as e:
            continue
        inter = []
        for ch in "國軍道劉量靈":
            tmp = Image.new("L", (40, 40), 0)
            ImageDraw.Draw(tmp).text((4, 4), ch, fill=255, font=font)
            a = np.asarray(tmp)
            nz = a[(a > 0) & (a < 255)]
            inter.append(float((nz > 30).sum()) / max(1, float((a > 30).sum())))
        out.append((size, round(float(np.mean(inter)), 3)))
    print("strike probe", ff, out, flush=True)
for ff in ("simsun.ttc", "msjh.ttc", "msyh.ttc", "msgothic.ttc", "YuGothM.ttc"):
    strike_probe(ff)