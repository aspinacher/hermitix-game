# -*- coding: utf-8 -
"""第 2 轮校准：高分辨率(4x)渲染 -> BOX 降采样覆盖率 -> 多阈值/共识/膨胀容忍模板对比。"""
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
CAN = 64
SHIFTS = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
HANZI_FONTS = ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"]

def render_cov(font, ch):
    tmp = Image.new("L", (CAN, CAN), 0)
    ImageDraw.Draw(tmp).text((10, 10), ch, fill=255, font=font)
    bb = tmp.getbbox()
    if bb is None:
        return None
    cov = tmp.crop(bb).resize((SIZE, SIZE), Image.BOX)
    return np.asarray(cov, dtype=np.float32) / 255.0

cov_path = os.path.join(HERE, "pool_cov.npz")
if os.path.exists(cov_path):
    z = np.load(cov_path)
    CHARS = list(z["chars"])
    COV = {ff: z["cov_" + ff].astype(np.float32) for ff in HANZI_FONTS}
    print("loaded cached coverage pool", flush=True)
else:
    per_font = {}
    for ff in HANZI_FONTS:
        font = ImageFont.truetype(os.path.join(FONTS_DIR, ff), SIZE * SCALE)
        d = {}
        for cp in range(0x4E00, 0xA000):
            ch = chr(cp)
            c = render_cov(font, ch)
            if c is not None:
                d[ch] = c.reshape(-1)
        per_font[ff] = d
        print(ff, "rendered", len(d), flush=True)
    common = set(per_font[HANZI_FONTS[0]])
    for ff in HANZI_FONTS[1:]:
        common = common & set(per_font[ff])
    CHARS = sorted(common)
    print("common chars:", len(CHARS), flush=True)
    COV = {ff: np.stack([per_font[ff][ch] for ch in CHARS]).astype(np.float32) for ff in HANZI_FONTS}
    np.savez_compressed(cov_path, chars=np.array(CHARS, dtype=np.str_),
                        **{("cov_" + ff): COV[ff].astype(np.float16) for ff in HANZI_FONTS})
    print("saved pool_cov.npz", flush=True)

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
    if x1 <= x0 or y1 <= y0:
        return B
    s = A.reshape(M, SIZE, SIZE); d = B.reshape(M, SIZE, SIZE)
    d[:, y0:y1, x0:x1] = s[:, y0-dy:y1-dy, x0-dx:x1-dx]
    return B

def dilate(M):
    A = M.reshape(-1, SIZE, SIZE)
    P = np.zeros((A.shape[0], SIZE + 2, SIZE + 2), dtype=bool)
    P[:, 1:-1, 1:-1] = A.astype(bool)
    out = np.zeros_like(A, dtype=bool)
    for dy in (0, 1, 2):
        for dx in (0, 1, 2):
            out = out | P[:, dy:dy+SIZE, dx:dx+SIZE]
    return out.reshape(-1, SIZE * SIZE)

def iou_scores(A, B, shifts=SHIFTS):
    sa = A.sum(1); sb = B.sum(1)
    acc = np.full((A.shape[0], B.shape[0]), -1.0, np.float32)
    for (dx, dy) in shifts:
        Ash = shift_mat(A, dx, dy)
        D = Ash @ B.T
        v = D / (sa[:, None] + sb[None, :] - D + 1e-9)
        np.maximum(acc, v, out=acc)
    return acc

def cos_scores_cov(A, B, shifts=SHIFTS):
    nb = np.linalg.norm(B, axis=1) + 1e-9
    acc = np.full((A.shape[0], B.shape[0]), -1.0, np.float32)
    for (dx, dy) in shifts:
        Ash = shift_mat(A, dx, dy)
        D = Ash @ B.T
        na = np.linalg.norm(Ash, axis=1, keepdims=True) + 1e-9
        v = D / (na * nb[None, :])
        np.maximum(acc, v, out=acc)
    return acc

def evaluate(sample, C, chars, tag, detail_out=None):
    cells = [s[0] for s in sample]
    truth = [s[1] for s in sample]
    ch2u = {ch: i for i, ch in enumerate(chars)}
    top1 = top3 = top5 = 0
    ranks, ok_scores, bad_scores = [], [], []
    details = []
    for r, (idx, tch) in enumerate(zip(cells, truth)):
        row = C[r]
        order = np.argsort(-row)[:8]
        top = [(chars[j], float(row[j])) for j in order]
        u = ch2u.get(tch)
        rank = int((row > row[u]).sum()) + 1 if (u is not None and row[u] >= 0) else None
        if rank == 1: top1 += 1
        if rank is not None and rank <= 3: top3 += 1
        if rank is not None and rank <= 5: top5 += 1
        if rank is not None: ranks.append(rank)
        (ok_scores if rank == 1 else bad_scores).append(top[0][1])
        details.append({"idx": idx, "truth": tch, "rank": rank, "top": [[c, round(s, 4)] for c, s in top[:5]]})
    n = len(sample)
    def q(v, p):
        return round(float(np.percentile(v, p)), 4) if len(v) else None
    res = {"tag": tag, "n": n, "top1": round(top1 / n, 4), "top3": round(top3 / n, 4), "top5": round(top5 / n, 4),
           "rank_median": float(np.median(ranks)) if ranks else None,
           "correct_top1_score": {"min": q(ok_scores, 0), "p25": q(ok_scores, 25), "median": q(ok_scores, 50)},
           "wrong_top1_score": {"p75": q(bad_scores, 75), "max": q(bad_scores, 100)}}
    print(json.dumps(res, ensure_ascii=False), flush=True)
    if detail_out:
        json.dump(details, open(os.path.join(HERE, detail_out), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    return res

random.seed(20260207)
cand = [i for i, ch in cm.items() if i >= 0x100 and i < 2880 and 0x4E00 <= ord(ch) <= 0x9FFF]
sample = [(i, cm[i]) for i in random.sample(cand, 250)]
A = np.stack([cell_mask(i).reshape(-1) for i in [s[0] for s in sample]]).astype(np.float32)
Ad = dilate(A).astype(np.float32)
results = {}
t0 = time.time()
Cmax = None
for thr in (0.30, 0.45, 0.60):
    C = None
    for ff in HANZI_FONTS:
        B = (COV[ff] >= thr).astype(np.float32)
        s = iou_scores(A, B)
        C = s if C is None else np.maximum(C, s)
    Cmax = s if Cmax is None else np.maximum(Cmax, C)
results["A_multithr_iou"] = evaluate(sample, Cmax, CHARS, "A multithr iou all fonts", "cal2_details_A.json")
C = None
for ff in HANZI_FONTS:
    s = cos_scores_cov(A, COV[ff])
    C = s if C is None else np.maximum(C, s)
results["B_cov_cosine"] = evaluate(sample, C, CHARS, "B cov cosine all fonts")
mean_cov = np.mean([COV[ff] for ff in HANZI_FONTS], axis=0)
for thr in (0.40, 0.45, 0.50):
    B = (mean_cov >= thr).astype(np.float32)
    results["C_consensus_iou_" + str(thr)] = evaluate(sample, iou_scores(A, B), CHARS, "C consensus iou thr=" + str(thr))
for ff in ("msyh.ttc", "msjh.ttc", "simhei.ttf"):
    C = None
    for thr in (0.30, 0.45, 0.60):
        s = iou_scores(A, (COV[ff] >= thr).astype(np.float32))
        C = s if C is None else np.maximum(C, s)
    results["D_multithr_" + ff] = evaluate(sample, C, CHARS, "D multithr " + ff)
Bc = (mean_cov >= 0.45).astype(np.float32)
Bd = dilate(Bc).astype(np.float32)
s1 = iou_scores(Ad, Bc)
s2 = iou_scores(A, Bd)
results["F_tolerant_iou"] = evaluate(sample, np.maximum(s1, s2), CHARS, "F tolerant iou consensus 0.45")
print("total %.1fs" % (time.time() - t0), flush=True)
json.dump(results, open(os.path.join(HERE, "calibration2_report.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("saved calibration2_report.json")