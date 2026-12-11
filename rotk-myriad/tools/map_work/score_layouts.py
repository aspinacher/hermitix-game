
# -*- coding: utf-8 -*-
import json, os
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
with open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8") as f:
    d = json.load(f)
ts = d["tileset"]; lay = d["layout"]; att = d["attrs"]
tmap = {t["id"]: t for t in ts}

# per-tile frac of value0 (bg) pixels
def frac0(t):
    n0 = 0; n = 0
    for q in t["chr"]:
        if all(v == 0 for v in q):
            n0 += 64; n += 64; continue
        lo = np.unpackbits(np.array(q[0:8], dtype=np.uint8)).reshape(8, 8)
        hi = np.unpackbits(np.array(q[8:16], dtype=np.uint8)).reshape(8, 8)
        v = (lo | (hi << 1)).ravel()
        n0 += int((v == 0).sum()); n += 64
    return n0 / n
f0 = np.array([frac0(t) for t in ts])
tid_to_f0 = {t["id"]: f0[i] for i, t in enumerate(ts)}
print("frac0 distribution: p10=%.2f p50=%.2f p90=%.2f" % tuple(np.percentile(f0, [10, 50, 90])))

# cell sea-ness from layout
cellf = np.zeros((4096,))
for i in range(4096):
    cell = lay[i]
    s = 0.0
    for ty in range(8):
        for tx in range(8):
            s += tid_to_f0[cell[ty][tx]]
    cellf[i] = s / 64
sea = cellf > 0.75
print("cells sea-like: %d/4096 = %.1f%%" % (sea.sum(), sea.mean()*100))

def score(grid2d):  # grid2d: 2D bool array
    h, w = grid2d.shape
    same = 0; tot = 0
    same += int((grid2d[:, :-1] == grid2d[:, 1:]).sum()); tot += h*(w-1)
    same += int((grid2d[:-1, :] == grid2d[1:, :]).sum()); tot += (h-1)*w
    return same / tot

# arrangement hypotheses on the JSON layout (i = D*32+F from extractor)
A = sea.reshape(128, 32)      # P1: x=D (col), y=F (row)
B = sea.reshape(32, 128).T    # P2: x=F (col), y=D (row)  -> same as reshape(32,128) transposed
print("P1 (128x32, D=col): smooth=%.3f" % score(A))
print("P2 (transposed):    smooth=%.3f" % score(B))
# column-wise / row-wise coherence of P1
v = (A[:, :-1] == A[:, 1:]).mean()   # horizontal neighbor (along columns)
w = (A[:-1, :] == A[1:, :]).mean()   # vertical neighbor (along rows)
print("P1 horiz-adj=%.3f vert-adj=%.3f" % (v, w))
Bh = (B[:, :-1] == B[:, 1:]).mean(); Bv = (B[:-1, :] == B[1:, :]).mean()
print("P2 horiz-adj=%.3f vert-adj=%.3f" % (Bh, Bv))

# alternative: re-read prg.bin with bi/tb swapped, rebuild layout ids via tile identity
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x1E, 0x1E, 0x1E, 0x20, 0x20, 0x20, 0x20, 0x22, 0x22, 0x22, 0x22, 0x24, 0x24, 0x24, 0x24]
CHR_BASE = 0x37200
def tile_rec(g, idx, alt):
    base = DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + (0 if alt else 0x300) + idx * 4
    return tuple(prg[base:base+4])
def chr0frac(t):
    ch = prg[CHR_BASE + t*16: CHR_BASE + t*16 + 16]
    lo = np.unpackbits(np.frombuffer(ch[0:8], dtype=np.uint8)).reshape(8,8)
    hi = np.unpackbits(np.frombuffer(ch[8:16], dtype=np.uint8)).reshape(8,8)
    v = (lo | (hi << 1)).ravel()
    if not v.any():
        return 1.0
    return float((v == 0).mean())
GRID_BASE = 0x32 * 0x2000 + 0x1000
def build(swap):
    sea2 = np.zeros((128, 32), dtype=bool)
    for D in range(128):
        for F in range(32):
            off = GRID_BASE + D * 64 + F * 2
            a, b = prg[off], prg[off + 1]
            bi, tb = (b, a) if swap else (a, b)
            blk = prg[tb * 0x2000 + bi * 64: tb * 0x2000 + bi * 64 + 128]
            g = 0 if D < 80 else 7
            s = 0.0
            for ty in range(8):
                for tx in range(8):
                    ti = blk[ty * 8 + tx]
                    attr = blk[64 + ty * 8 + tx]
                    rec = tile_rec(g, ti, 1 if attr else 0)
                    s += chr0frac(rec[0])  # TL quadrant frac0 as tile proxy
            sea2[D, F] = (s / 64) > 0.75
    return sea2
for swap in (False, True):
    S = build(swap)
    print("prg-rebuild swap=%s: P1 smooth=%.3f (h=%.3f v=%.3f) | P2 smooth=%.3f (h=%.3f v=%.3f) | sea=%.1f%%"
          % (swap, score(S), (S[:, :-1]==S[:, 1:]).mean(), (S[:-1,:]==S[1:,:]).mean(),
             score(S.T), (S.T[:, :-1]==S.T[:, 1:]).mean(), (S.T[:-1,:]==S.T[1:,:]).mean(), S.mean()*100))
