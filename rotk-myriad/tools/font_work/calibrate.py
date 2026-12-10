# -*- coding: utf-8 -*-
"""校准模板匹配器：char_map 已知字做验证集，报告 top-1/top-3 命中率与分数分布。"""
import json, os, sys, random, time
import numpy as np
from PIL import Image

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")
SIZE = 11
SHIFTS = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}

def load_pool(path):
    z = np.load(path)
    fonts = {}
    for k in z.files:
        if k.startswith("chars_"):
            ff = k[6:]
            fonts[ff] = (list(z[k]), z["masks_" + ff].astype(np.float32))
    return fonts

pool = load_pool(os.path.join(HERE, "pool_hanzi.npz"))
print("pool fonts:", {ff: len(c) for ff, (c, _) in pool.items()})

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

def combined_scores(cells_idx, metric, fonts=None):
    A = np.stack([cell_mask(i).reshape(-1) for i in cells_idx]).astype(np.float32)
    sa = A.sum(1)
    font_names = [ff for ff in pool if (not fonts or ff in fonts)]
    base_chars = pool[font_names[0]][0]
    for ff in font_names[1:]:
        assert pool[ff][0] == base_chars, "font charsets differ"
    chars = list(base_chars)
    N = len(chars)
    C = np.full((A.shape[0], N), -1.0, np.float32)
    for ff in font_names:
        _, B = pool[ff]
        sb = B.sum(1)
        acc = np.full((A.shape[0], N), -1.0, np.float32)
        for (dx, dy) in SHIFTS:
            Ash = shift_mat(A, dx, dy)
            D = Ash @ B.T
            if metric == "iou":
                v = D / (sa[:, None] + sb[None, :] - D + 1e-9)
            else:
                na = np.linalg.norm(Ash, axis=1, keepdims=True) + 1e-9
                nb = np.linalg.norm(B, axis=1)[None, :] + 1e-9
                v = D / (na * nb)
            np.maximum(acc, v, out=acc)
        np.maximum(C, acc, out=C)
    return C, chars

def run_eval(sample, metric, fonts, tag):
    cells = [s[0] for s in sample]
    truth = [s[1] for s in sample]
    t0 = time.time()
    C, all_chars = combined_scores(cells, metric, fonts)
    ch2u = {ch: i for i, ch in enumerate(all_chars)}
    top1 = top3 = top5 = 0
    ranks, ok_scores, bad_scores = [], [], []
    details = []
    for r, (idx, tch) in enumerate(zip(cells, truth)):
        row = C[r]
        order = np.argsort(-row)[:8]
        top = [(all_chars[j], float(row[j])) for j in order]
        u = ch2u.get(tch)
        rank = int((row > row[u]).sum()) + 1 if (u is not None and row[u] >= 0) else None
        if rank == 1: top1 += 1
        if rank is not None and rank <= 3: top3 += 1
        if rank is not None and rank <= 5: top5 += 1
        if rank is not None: ranks.append(rank)
        (ok_scores if rank == 1 else bad_scores).append(top[0][1])
        details.append({"idx": idx, "truth": tch, "rank": rank,
                        "top": [[c, round(s, 4)] for c, s in top[:5]]})
    n = len(sample)
    def q(v, p):
        return round(float(np.percentile(v, p)), 4) if len(v) else None
    res = {
        "tag": tag, "metric": metric, "fonts": sorted(fonts) if fonts else "all", "n": n,
        "top1": round(top1 / n, 4), "top3": round(top3 / n, 4), "top5": round(top5 / n, 4),
        "rank_median": float(np.median(ranks)) if ranks else None,
        "correct_top1_score": {"min": q(ok_scores, 0), "p25": q(ok_scores, 25), "median": q(ok_scores, 50)},
        "wrong_top1_score": {"max": q(bad_scores, 100), "p75": q(bad_scores, 75), "median": q(bad_scores, 50)},
        "seconds": round(time.time() - t0, 1),
    }
    print(json.dumps(res, ensure_ascii=False))
    return res, details

random.seed(20260207)
cand = [i for i, ch in cm.items() if i >= 0x100 and i < 2880 and 0x4E00 <= ord(ch) <= 0x9FFF]
sample_idx = random.sample(cand, 250)
sample = [(i, cm[i]) for i in sample_idx]
print("sample size:", len(sample))

results = {}
res, det = run_eval(sample, "iou", None, "iou_all_fonts")
results["iou_all"] = res
json.dump(det, open(os.path.join(HERE, "calibration_details.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)

res2, _ = run_eval(sample, "cosine", None, "cosine_all_fonts")
results["cosine_all"] = res2

for f in ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"]:
    res3, _ = run_eval(sample, "iou", {f}, "iou_" + f)
    results["iou_" + f] = res3

json.dump(results, open(os.path.join(HERE, "calibration_report.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("saved calibration_report.json")