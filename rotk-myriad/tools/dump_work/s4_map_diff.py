# -*- coding: utf-8 -*-
import os, struct, hashlib
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")
os.makedirs(os.path.join(WORK, "view"), exist_ok=True)

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

# --- a_bright sequence ---
ab = sorted([f for f in os.listdir(DUMP) if f.startswith("a_bright")], key=lambda s: int(s.split("_k")[1].split("_")[0]))
print("a_bright count:", len(ab), "first:", ab[0], "last:", ab[-1])
frames = {}
hashes = {}
for f in ab:
    fr = load_gd(os.path.join(DUMP, f))
    frames[f] = fr
    hashes[f] = hashlib.md5(fr.tobytes()).hexdigest()[:8]
# distinct frames
seen = {}
for f in ab: seen.setdefault(hashes[f], []).append(f)
print("distinct frames:", len(seen))
for h, fl in list(seen.items())[:12]:
    print("  ", h, "->", fl[0], f"(x{len(fl)})")

# consecutive diffs
print("\n== consecutive pair diffs ==")
def blobs(mask, minpx=24, maxpx=1200):
    seenm = np.zeros_like(mask, bool)
    out = []
    H, W = mask.shape
    ys, xs = np.nonzero(mask)
    if len(ys) > 12000: return None  # too big (scroll)
    for y0, x0 in zip(ys, xs):
        if seenm[y0, x0]: continue
        stack = [(y0, x0)]; seenm[y0, x0] = True; pts = []
        while stack:
            cy, cx = stack.pop(); pts.append((cy, cx))
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy+dy, cx+dx
                    if 0 <= ny < H and 0 <= nx < W and mask[ny, nx] and not seenm[ny, nx]:
                        seenm[ny, nx] = True; stack.append((ny, nx))
        if minpx <= len(pts) <= maxpx:
            ys2 = [p[0] for p in pts]; xs2 = [p[1] for p in pts]
            out.append((min(xs2), min(ys2), max(xs2), max(ys2), len(pts)))
    return sorted(out, key=lambda c: -c[4])

pairs = list(zip(ab, ab[1:]))
print("total pairs:", len(pairs))
interesting = []
for f1, f2 in pairs:
    d = np.any(frames[f1] != frames[f2], axis=2)
    n = int(d.sum())
    if n == 0: continue
    if n > 12000:
        interesting.append((f1, f2, n, "SCROLL/BIG")); continue
    bl = blobs(d)
    tag = ";".join(f"({b[0]},{b[1]},{b[2]},{b[3]},px{b[4]})" for b in (bl or [])[:6])
    interesting.append((f1, f2, n, tag))
print("pairs with diffs:", len(interesting))
for row in interesting[:60]:
    print("  ", row[0], "->", row[1], "diffpx=", row[2], row[3])
