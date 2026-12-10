# -*- coding: utf-8 -*-
"""全量匹配 v2：三系统(轮廓余弦/点阵余弦/紧11px IoU)+符号池，输出 glyph_matches.json、最终校准、27锚点。"""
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
OUTLINE = ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"]

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
ext = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map_ext.json"), encoding="utf-8")).items() if k != "_meta"}
corpus = json.load(open(os.path.join(HERE, "corpus_missing.json"), encoding="utf-8"))
img = Image.open(os.path.join(ASSETS, "font_hanzi.png"))
arr = (np.array(img.convert("L")) != 0)
NC = arr.shape[1] // 11
TOTAL = (arr.shape[0] // 11) * NC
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
    nb2 = np.linalg.norm(B, axis=1) + 1e-9
    acc = np.full((A.shape[0], B.shape[0]), -1.0, np.float32)
    for (dx, dy) in shifts:
        Ash = shift_mat(A, dx, dy)
        D = Ash @ B.T
        na = np.linalg.norm(Ash, axis=1, keepdims=True) + 1e-9
        v = D / (na * nb2[None, :])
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

def scatter_max(Sbig, cols, s):
    cur = Sbig[:, cols]
    np.maximum(cur, s, out=cur)
    Sbig[:, cols] = cur

t0 = time.time()
z = np.load(os.path.join(HERE, "pool_cov.npz"))
COV = {ff: z["cov_" + ff].astype(np.float32) for ff in OUTLINE}
CHARS_OUT = list(z["chars"])
UARR = np.array(CHARS_OUT)
NUNI = len(CHARS_OUT)
zh = np.load(os.path.join(HERE, "pool_hanzi.npz"))
BIN = {ff: zh["masks_" + ff].astype(np.float32) for ff in OUTLINE}
zb = np.load(os.path.join(HERE, "pool_bitmap.npz"))
BMP = []
for k in zb.files:
    if k.startswith("chars_"):
        key = k[6:]
        BMP.append((key, list(zb[k]), zb["masks_" + key].astype(np.float32)))
print("pools loaded %.1fs" % (time.time() - t0), flush=True)

covered = sorted(set(cm) | set(ext))
unc = [i for i in range(TOTAL) if i not in set(cm) | set(ext)]
ink_all = {i: int(cell_mask(i).sum()) for i in unc}
blank = [i for i in unc if ink_all[i] == 0]
nb = [i for i in unc if ink_all[i] > 0]
print("uncovered", len(unc), "blank", len(blank), "nonblank", len(nb), flush=True)
A = np.stack([cell_mask(i).reshape(-1) for i in nb]).astype(np.float32)

t0 = time.time()
S_out = None
for ff in OUTLINE:
    s = cos_scores(A, COV[ff])
    S_out = s if S_out is None else np.maximum(S_out, s)
print("outline cos %.1fs" % (time.time() - t0), flush=True)
t0 = time.time()
S_bmp = np.full((A.shape[0], NUNI), -1.0, np.float32)
for key, chars, M in BMP:
    s = cos_scores(A, M)
    pos = np.searchsorted(UARR, np.array(chars))
    scatter_max(S_bmp, pos, s)
print("bitmap cos %.1fs" % (time.time() - t0), flush=True)
t0 = time.time()
S_iou = None
for ff in OUTLINE:
    s = iou_scores(A, BIN[ff])
    S_iou = s if S_iou is None else np.maximum(S_iou, s)
print("tight iou %.1fs" % (time.time() - t0), flush=True)
S_uni = np.maximum(S_out, S_bmp)

# 符号池通道（idx<0x100 的非空格）
sym_pos = [r for r, i in enumerate(nb) if i < 0x100]
sym_tops = {}
if sym_pos:
    zsym = np.load(os.path.join(HERE, "pool_symbol.npz"))
    union_chars = sorted(set())
    per = []
    for k in zsym.files:
        if k.startswith("chars_"):
            ff = k[6:]
            ch_l = list(zsym[k])
            per.append((ff, ch_l, zsym["masks_" + ff].astype(np.float32)))
            union_chars = sorted(set(union_chars) | set(ch_l))
    Asy = A[sym_pos]
    Ssy = np.full((Asy.shape[0], len(union_chars)), -1.0, np.float32)
    UARR_S = np.array(union_chars)
    for ff, ch_l, M in per:
        s = cos_scores(Asy, M)
        pos = np.searchsorted(UARR_S, np.array(ch_l))
        scatter_max(Ssy, pos, s)
    for rr, r in enumerate(sym_pos):
        o = np.argsort(-Ssy[rr])[:5]
        sym_tops[str(nb[r])] = [[union_chars[j], round(float(Ssy[rr][j]), 4)] for j in o]
    print("symbol pass done", len(sym_pos), "cells", flush=True)

def topk(S, chars, k):
    out = []
    for r in range(S.shape[0]):
        o = np.argsort(-S[r])[:k]
        out.append([[chars[j], round(float(S[r][j]), 4)] for j in o])
    return out
t0 = time.time()
top_uni = topk(S_uni, CHARS_OUT, 5)
top_out = topk(S_out, CHARS_OUT, 3)
top_bmp = topk(S_bmp, CHARS_OUT, 3)
top_iou = topk(S_iou, CHARS_OUT, 3)
print("topk %.1fs" % (time.time() - t0), flush=True)

C = np.stack([cell_mask(i).reshape(-1) for i in covered]).astype(np.float32)
sc = C.sum(1)
D = A @ C.T
iou_cov = D / (A.sum(1)[:, None] + sc[None, :] - D + 1e-9)
bdup = iou_cov.max(1); bidup = iou_cov.argmax(1)

matches = {}
for r, i in enumerate(nb):
    cons = (top_out[r][0][0] == top_bmp[r][0][0] == top_iou[r][0][0])
    d = {"top": top_uni[r][0], "alt": top_uni[r][1:4], "blank": False, "ink": ink_all[i],
         "consensus": bool(cons),
         "sys": {"cos_outline": top_out[r], "cos_bitmap": top_bmp[r], "iou11": top_iou[r]}}
    if str(i) in sym_tops:
        d["sys"]["symbol"] = sym_tops[str(i)]
    if bdup[r] >= 0.85:
        d["dup"] = {"idx": int(covered[bidup[r]]), "char": cm.get(covered[bidup[r]], ext.get(covered[bidup[r]])), "iou": round(float(bdup[r]), 4)}
    if i in corpus:
        d["corpus"] = {"count": corpus[i]["count"], "files": sorted(corpus[i]["files"])}
    matches[str(i)] = d
for i in blank:
    matches[str(i)] = {"top": ["", 0.0], "alt": [], "blank": True, "ink": 0}
json.dump(matches, open(os.path.join(HERE, "glyph_matches.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("saved glyph_matches.json", flush=True)

random.seed(20260207)
cand2 = [i for i, ch in cm.items() if i >= 0x100 and i < TOTAL and 0x4E00 <= ord(ch) <= 0x9FFF]
sample = [(i, cm[i]) for i in random.sample(cand2, 250)]
As = np.stack([cell_mask(i).reshape(-1) for i in [s[0] for s in sample]]).astype(np.float32)
def union_full(Ax):
    So = None
    for ff in OUTLINE:
        s = cos_scores(Ax, COV[ff])
        So = s if So is None else np.maximum(So, s)
    Sb = np.full((Ax.shape[0], NUNI), -1.0, np.float32)
    for key, chars, M in BMP:
        s = cos_scores(Ax, M)
        pos = np.searchsorted(UARR, np.array(chars))
        scatter_max(Sb, pos, s)
    return np.maximum(So, Sb)
S_cal = union_full(As)
ch2u = {ch: i for i, ch in enumerate(CHARS_OUT)}
top1 = top3 = 0; ok_s = []; bad_s = []
for r, (i, tch) in enumerate(sample):
    row = S_cal[r]; u = ch2u.get(tch)
    rank = int((row > row[u]).sum()) + 1 if (u is not None and row[u] >= 0) else None
    j = int(np.argmax(row))
    if rank == 1:
        top1 += 1; ok_s.append(float(row[j]))
    else:
        bad_s.append(float(row[j]))
    if rank is not None and rank <= 3: top3 += 1
curve = []
for t in (0.80, 0.85, 0.88, 0.90, 0.92, 0.94, 0.95, 0.96):
    sel = cor = 0
    for r, (i, tch) in enumerate(sample):
        j = int(np.argmax(S_cal[r]))
        if S_cal[r][j] >= t:
            sel += 1
            if ch2u.get(tch) == j: cor += 1
    curve.append({"thr": t, "sel": sel, "prec": round(cor / sel, 4) if sel else None})
cal = {"config": "outline6cos + bitmap6cos max/char, shifts +-1", "n": 250,
       "top1": round(top1 / 250, 4), "top3": round(top3 / 250, 4),
       "correct_top1_score_median": round(float(np.median(ok_s)), 4) if ok_s else None,
       "wrong_top1_score_median": round(float(np.median(bad_s)), 4) if bad_s else None,
       "precision_curve": curve}
json.dump(cal, open(os.path.join(HERE, "calibration_final.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(json.dumps(cal, ensure_ascii=False), flush=True)

anchor = {}
for i in sorted(ext):
    m = cell_mask(i).reshape(-1).astype(np.float32)[None, :]
    Su = union_full(m)
    row = Su[0]
    u = ch2u.get(ext[i])
    order = np.argsort(-row)[:3]
    anchor[str(i)] = {"claimed": ext[i],
                      "rank": (int((row > row[u]).sum()) + 1) if u is not None else None,
                      "claimed_score": round(float(row[u]), 4) if u is not None else None,
                      "top3": [[CHARS_OUT[j], round(float(row[j]), 4)] for j in order]}
json.dump(anchor, open(os.path.join(HERE, "ext27_anchor.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
for i in sorted(ext):
    a = anchor[str(i)]
    print(i, a["claimed"], "rank", a["rank"], "score", a["claimed_score"], a["top3"], flush=True)