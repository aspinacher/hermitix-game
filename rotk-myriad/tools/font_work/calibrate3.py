# -*- coding: utf-8 -*-
"""第 3 轮校准：软IoU / 排名融合 / 特征重排 / 膨胀余弦，并输出精度-阈值曲线。"""
import json, os, sys, random, time
import numpy as np
from PIL import Image

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")
SIZE = 11
SHIFTS1 = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
SHIFTS2 = [(dx, dy) for dx in (-2, -1, 0, 1, 2) for dy in (-2, -1, 0, 1, 2)]
HANZI_FONTS = ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"]

z = np.load(os.path.join(HERE, "pool_cov.npz"))
CHARS = list(z["chars"])
COV = {ff: z["cov_" + ff].astype(np.float32) for ff in HANZI_FONTS}
N = len(CHARS)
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

def make_scorer(kind, shifts):
    def score(A, B):
        acc = np.full((A.shape[0], B.shape[0]), -1.0, np.float32)
        for (dx, dy) in shifts:
            Ash = shift_mat(A, dx, dy)
            D = Ash @ B.T
            if kind == "softiou":
                v = D / (A.sum(1)[:, None] + B.sum(1)[None, :] - D + 1e-9)
            elif kind == "cos":
                na = np.linalg.norm(Ash, axis=1, keepdims=True) + 1e-9
                nb = np.linalg.norm(B, axis=1)[None, :] + 1e-9
                v = D / (na * nb)
            else:
                raise ValueError(kind)
            np.maximum(acc, v, out=acc)
        return acc
    return score

def combine_over_fonts(A, kind, fonts, shifts):
    sc = make_scorer(kind, shifts)
    C = None
    for ff in fonts:
        s = sc(A, COV[ff])
        C = s if C is None else np.maximum(C, s)
    return C

def rank_fuse(S1, S2):
    n = S1.shape[1]
    R = np.zeros_like(S1)
    for i in range(S1.shape[0]):
        r1 = np.empty(n); r1[np.argsort(-S1[i])] = np.arange(n)
        r2 = np.empty(n); r2[np.argsort(-S2[i])] = np.arange(n)
        R[i] = (r1 + r2) / 2.0
    return -R

def evaluate(sample, C, chars, tag, ch2u=None):
    if ch2u is None: ch2u = {ch: i for i, ch in enumerate(chars)}
    top1 = top3 = top5 = 0
    ok_scores, bad_scores = [], []
    for r, (idx, tch) in enumerate(sample):
        row = C[r]
        j = int(np.argmax(row))
        u = ch2u.get(tch)
        rank = int((row > row[u]).sum()) + 1 if (u is not None and row[u] >= 0) else None
        if rank == 1: top1 += 1
        if rank is not None and rank <= 3: top3 += 1
        if rank is not None and rank <= 5: top5 += 1
        (ok_scores if rank == 1 else bad_scores).append(float(row[j]))
    n = len(sample)
    def q(v, p):
        return round(float(np.percentile(v, p)), 4) if len(v) else None
    res = {"tag": tag, "n": n, "top1": round(top1 / n, 4), "top3": round(top3 / n, 4), "top5": round(top5 / n, 4),
           "correct_top1_score": {"p25": q(ok_scores, 25), "median": q(ok_scores, 50)},
           "wrong_top1_score": {"p75": q(bad_scores, 75), "max": q(bad_scores, 100)}}
    print(json.dumps(res, ensure_ascii=False), flush=True)
    return res

random.seed(20260207)
cand = [i for i, ch in cm.items() if i >= 0x100 and i < 2880 and 0x4E00 <= ord(ch) <= 0x9FFF]
sample = [(i, cm[i]) for i in random.sample(cand, 250)]
A = np.stack([cell_mask(i).reshape(-1) for i in [s[0] for s in sample]]).astype(np.float32)
Ad = dilate(A).astype(np.float32)
results = {}
t0 = time.time()
S_soft = combine_over_fonts(A, "softiou", HANZI_FONTS, SHIFTS1)
S_cos = combine_over_fonts(A, "cos", HANZI_FONTS, SHIFTS1)
results["G_softiou"] = evaluate(sample, S_soft, CHARS, "G softiou all fonts")
results["H_fusion"] = evaluate(sample, rank_fuse(S_cos, S_soft), CHARS, "H rank fusion cos+softiou")
results["M_cos_dilated"] = evaluate(sample, combine_over_fonts(Ad, "cos", HANZI_FONTS, SHIFTS1), CHARS, "M cos dilated cell")
results["I_softiou_shift2"] = evaluate(sample, combine_over_fonts(A, "softiou", HANZI_FONTS, SHIFTS2), CHARS, "I softiou shift2")
mean_cov = np.mean([COV[ff] for ff in HANZI_FONTS], axis=0)
# L: 特征重排 —— 取 S_cos top-32，用 z 融合特征重排
K = 32
top_idx = np.argsort(-S_cos, axis=1)[:, :K]
cos_sel = np.take_along_axis(S_cos, top_idx, axis=1)
soft_cons = make_scorer("softiou", SHIFTS1)(A, mean_cov)
soft_sel = np.take_along_axis(soft_cons, top_idx, axis=1)
rows_c = A.reshape(-1, SIZE, SIZE).sum(axis=2)
cols_c = A.reshape(-1, SIZE, SIZE).sum(axis=1)
rows_t = mean_cov.reshape(-1, SIZE, SIZE).sum(axis=2)
cols_t = mean_cov.reshape(-1, SIZE, SIZE).sum(axis=1)
rp = (rows_c[:, None, :] * rows_t[top_idx]).sum(2)
rp = rp / (np.linalg.norm(rows_c, axis=1)[:, None] * np.linalg.norm(rows_t[top_idx], axis=2) + 1e-9)
cp = (cols_c[:, None, :] * cols_t[top_idx]).sum(2)
cp = cp / (np.linalg.norm(cols_c, axis=1)[:, None] * np.linalg.norm(cols_t[top_idx], axis=2) + 1e-9)
def zscore(X):
    mu = X.mean(axis=1, keepdims=True); sd = X.std(axis=1, keepdims=True) + 1e-9
    return (X - mu) / sd
fused = 0.40 * zscore(cos_sel) + 0.30 * zscore(soft_sel) + 0.15 * zscore(rp) + 0.15 * zscore(cp)
best_local = np.argmax(fused, axis=1)
C_fused = np.full_like(S_cos, -1.0)
rowix = np.arange(len(sample))
C_fused[rowix, top_idx[rowix, best_local]] = 1.0
# 完整重排分数矩阵：把 fused 写回稀疏矩阵（其余 -1），仅供评估 top1
results["L_rerank_topK"] = evaluate(sample, C_fused, CHARS, "L rerank top32 z-fusion", {ch: i for i, ch in enumerate(CHARS)})
print("total %.1fs" % (time.time() - t0), flush=True)
# 精度-阈值曲线（对最佳配置）
def prec_curve(S, tag):
    ch2u = {ch: i for i, ch in enumerate(CHARS)}
    out = []
    for t in (0.80, 0.84, 0.88, 0.90, 0.92, 0.94, 0.96):
        sel = 0; cor = 0
        for r, (idx, tch) in enumerate(sample):
        # 找 top1
            j = int(np.argmax(S[r]))
            if S[r][j] >= t:
                sel += 1
                u = ch2u.get(tch)
                if u is not None and int(np.argmax(S[r])) == u:
                    cor += 1
        out.append({"thr": t, "selected": sel, "precision": round(cor / sel, 4) if sel else None})
    print(tag, json.dumps(out), flush=True)
    return out
results["prec_curve_best"] = prec_curve(S_cos, "cos") 
json.dump(results, open(os.path.join(HERE, "calibration3_report.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("saved calibration3_report.json")