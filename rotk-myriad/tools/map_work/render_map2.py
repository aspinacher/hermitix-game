
# -*- coding: utf-8 -*-
import json, os, time
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
W = os.path.join(ROOT, "tools", "map_work")
t0 = time.time()
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
gmap = np.load(os.path.join(W, "gmap.npy"))          # [D][F]
with open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8") as f:
    d = json.load(f)
att = d["attrs"]

# attrs structure quick look
av = np.zeros(256, dtype=np.int64)
for c in range(128):
    for r in range(32):
        cell = att[c * 32 + r]
        for ty in range(8):
            for tx in range(8):
                av[cell[ty][tx]] += 1
nz = np.nonzero(av)[0]
print("attr distinct nonzero:", len(nz), "| top:")
for i in np.argsort(-av[nz])[:12]:
    print("   attr=0x%02X count=%d" % (int(nz[i]), int(av[nz[i]])))
hi = (nz >> 4); hih = np.zeros(16, dtype=np.int64)
for i in nz: hih[i >> 4] += av[i]
print("attr high-nibble hist:", hih.tolist())
lo = np.zeros(16, dtype=np.int64)
for i in nz: lo[i & 15] += av[i]
print("attr low-nibble hist:", lo.tolist())

DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x20, 0x22, 0x24]
GRID_BASE = 0x32 * 0x2000 + 0x1000
CHR_BASE = 0x37200

def tbase(g, alt):
    return DA60[g % 4] * 0x2000 + (DA50[g % 4] - 0x80) * 0x100 + (0 if alt else 0x300)

chr_cache = {}
def chr_pat(t):
    p = chr_cache.get(t)
    if p is None:
        b = prg[CHR_BASE + t * 16: CHR_BASE + t * 16 + 16]
        lo8 = np.unpackbits(np.frombuffer(b[0:8], dtype=np.uint8)).reshape(8, 8)
        hi8 = np.unpackbits(np.frombuffer(b[8:16], dtype=np.uint8)).reshape(8, 8)
        p = (lo8 | (hi8 << 1)).astype(np.uint8)   # TL quadrant pattern
        chr_cache[t] = p
    return p

def quad_pat(rec):
    # rec = 4 CHR tile numbers, order TL,BL,TR,BR
    pat = np.zeros((16, 16), dtype=np.uint8)
    pat[0:8, 0:8] = chr_pat(rec[0])
    pat[8:16, 0:8] = chr_pat(rec[1])
    pat[0:8, 8:16] = chr_pat(rec[2])
    pat[8:16, 8:16] = chr_pat(rec[3])
    return pat

tile_cache = {}
def tile16(g, ti, alt):
    k = (g, ti, alt)
    p = tile_cache.get(k)
    if p is None:
        b = tbase(g, alt) + ti * 4
        rec = tuple(prg[b:b + 4])
        p = quad_pat(rec)
        tile_cache[k] = p
    return p

PAL = [(78,124,251),(58,108,0),(143,223,0),(249,206,145),(0,0,0)]
H, Wd = 4096, 16384
idx = np.zeros((H, Wd), dtype=np.uint8)
for D in range(128):
    for F in range(32):
        off = GRID_BASE + D * 64 + F * 2
        bi, tb = prg[off], prg[off + 1]
        blk = prg[tb * 0x2000 + bi * 64: tb * 0x2000 + bi * 64 + 128]
        g = int(gmap[D, F])
        y0 = F * 128; x0 = D * 128
        for ty in range(8):
            yy = y0 + ty * 16
            for tx in range(8):
                xx = x0 + tx * 16
                idx[yy:yy+16, xx:xx+16] = tile16(g, blk[ty * 8 + tx], 1 if blk[64 + ty * 8 + tx] else 0)

vals = np.bincount(idx.ravel(), minlength=5)
tot = H * Wd
print("pixel shares: sea0=%.2f%% dark1=%.2f%% green2=%.2f%% tan3=%.2f%% zero4=%.2f%%"
      % tuple(vals[i] / tot * 100 for i in range(5)))
im = Image.fromarray(idx, mode="P")
pal = []
for c in PAL: pal += list(c)
pal += [0] * (768 - len(pal))
im.putpalette(pal)
im.save(os.path.join(W, "world_map_render_g2.png"))
im.convert("RGB").resize((2048, 512), Image.BOX).save(os.path.join(W, "world_map_preview_g2.png"))
print("saved world_map_render_g2.png elapsed %.1fs" % (time.time() - t0))
