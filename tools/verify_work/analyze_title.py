import json
from PIL import Image

SHOT = r"D:\WorkSpace\hermitix-game\tools\verify_work\shot_title.png"
TRUTH = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump\png_01_title.png"

shot = Image.open(SHOT).convert("RGB")
truth = Image.open(TRUTH).convert("RGB")
sp = shot.load(); tp = truth.load()

def bright(c, thr=40):
    return c[0]+c[1]+c[2] > thr*3

def profile(im, p):
    W, H = im.size
    rows = [0]*H; cols = [0]*W
    for y in range(H):
        for x in range(W):
            if bright(p[x, y]):
                rows[y] += 1; cols[x] += 1
    return rows, cols

trows, tcols = profile(truth, tp)
srows, scols = profile(shot, sp)

def first_last(arr):
    idx = [i for i, v in enumerate(arr) if v > 0]
    return (idx[0], idx[-1]) if idx else None

tr = first_last(trows); tc = first_last(tcols)
sr = first_last(srows); sc = first_last(scols)
print("truth bright rows", tr, "cols", tc)
print("shot  bright rows", sr, "cols", sc)

# landmark-based affine estimate
ty0, ty1 = tr; sy0, sy1 = sr
est_sy = (sy1 - sy0) / (ty1 - ty0); est_oy = sy0 - ty0 * est_sy
tx0, tx1 = tc; sx0, sx1 = sc
est_sx = (sx1 - sx0) / (tx1 - tx0); est_ox = sx0 - tx0 * est_sx
print("estimated vertical: scale=%.4f off=%.2f" % (est_sy, est_oy))
print("estimated horizontal: scale=%.4f off=%.2f" % (est_sx, est_ox))

# candidate transforms: (sx, sy, ox, oy)
cands = [
    ("4x stretch-fill (1024x881)", 1024/256, 881/240, 0, 0),
    ("uniform keep 3.6708 centered", 881/240, 881/240, (1024-256*881/240)/2, 0),
    ("integer 3x centered", 3, 3, (1024-768)/2, (881-720)/2),
    ("4x top-aligned crop", 4, 4, 0, 0),
]
for name, sx, sy, ox, oy in cands:
    mism = 0; total = 0
    for y in range(240):
        for x in range(256):
            X = int(round(ox + x*sx)); Y = int(round(oy + y*sy))
            if X < 0 or X >= 1024 or Y < 0 or Y >= 881: continue
            total += 1
            if sp[X, Y] != tp[x, y]: mism += 1
    print("%-32s mismatch=%d/%d (%.2f%%)" % (name, mism, total, 100*mism/max(total,1)))

# row-profile correlation to find best vertical mapping via search
best = None
for sy100 in range(340, 405, 1):
    sy = sy100/100.0
    for oy in range(0, 90, 2):
        mism = 0
        for y in range(0, 240, 2):
            Y = int(round(oy + y*sy))
            if Y >= 881: 
                mism += 1; continue
            # compare row profile proxy: bright count difference
            mism += abs(trows[y] - srows[Y])
        if best is None or mism < best[0]:
            best = (mism, sy, oy)
print("row-profile best: score=%d sy=%.2f oy=%d" % best)

best = None
for sx100 in range(340, 405, 1):
    sx = sx100/100.0
    for ox in range(0, 130, 2):
        mism = 0
        for x in range(0, 256, 2):
            X = int(round(ox + x*sx))
            if X >= 1024:
                mism += 1; continue
            mism += abs(tcols[x] - scols[X])
        if best is None or mism < best[0]:
            best = (mism, sx, ox)
print("col-profile best: score=%d sx=%.2f ox=%d" % best)
