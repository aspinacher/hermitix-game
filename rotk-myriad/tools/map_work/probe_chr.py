
# -*- coding: utf-8 -*-
import os
import numpy as np
from PIL import Image
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
W = os.path.join(ROOT, "tools", "map_work")
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
GRID = 0x32 * 0x2000 + 0x1000
CHR_BASE = 0x37200

# ---- 1. tb-value maps under candidate grid geometries ----
raw = prg[GRID:GRID + 8192]
def tb_map(shape, off):
    r, c = shape
    m = np.zeros((r, c), dtype=np.uint8)
    for i in range(r):
        for j in range(c):
            o = off(i, j)
            if 0 <= o < 8191:
                m[i, j] = raw[o + 1]
    return m
def save_map(m, name):
    v = np.unique(m); lut = {}
    pal = [(255,255,255),(0,0,255),(0,200,0),(255,220,0),(255,0,0),(160,0,255),(0,160,255),(120,120,120)]
    img = np.zeros((m.shape[0], m.shape[1], 3), dtype=np.uint8)
    for k, val in enumerate(v):
        img[m == val] = pal[k % len(pal)]
    Image.fromarray(img).resize((m.shape[1]*6, m.shape[0]*6), Image.NEAREST).save(os.path.join(W, name))
save_map(tb_map((32, 128), lambda r, c: c*64 + r*2), "gridmap_G1_128x32.png")
save_map(tb_map((16, 256), lambda r, c: c*32 + r*2), "gridmap_G2_256x16.png")
save_map(tb_map((64, 64), lambda r, c: c*128 + r*2), "gridmap_G3_64x64.png")
save_map(tb_map((128, 32), lambda r, c: r*256 + c*2), "gridmap_G4.png")
print("tb maps saved")

# ---- 2. CHR sheet at 0x37200: 512 tiles of 8x8 ----
def chr_tile(t, base):
    b = prg[base + t*16: base + t*16 + 16]
    lo = np.unpackbits(np.frombuffer(b[0:8], dtype=np.uint8)).reshape(8, 8)
    hi = np.unpackbits(np.frombuffer(b[8:16], dtype=np.uint8)).reshape(8, 8)
    return (lo | (hi << 1)).astype(np.uint8)
cols = 64; rowsn = 8
sheet = np.zeros((rowsn*8, cols*8), dtype=np.uint8)
for t in range(512):
    sheet[(t//cols)*8:(t//cols)*8+8, (t%cols)*8:(t%cols)*8+8] = chr_tile(t, CHR_BASE)
pal = [(255,255,255),(96,96,96),(160,160,160),(0,0,0)]
img = np.zeros((sheet.shape[0], sheet.shape[1], 3), dtype=np.uint8)
for v in range(4):
    img[sheet == v] = pal[v]
Image.fromarray(img).resize((cols*8*2, rowsn*8*2), Image.NEAREST).save(os.path.join(W, "chr_sheet_37200.png"))
print("chr sheet saved")

# ---- 3. group tables g=0..3: first 64 entries as 16x16 tiles ----
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x20, 0x22, 0x24]
def tbase(g, alt):
    return DA60[g % 4] * 0x2000 + (DA50[g % 4] - 0x80) * 0x100 + (0x300 if alt else 0)
tiles = []
for g in range(4):
    for ti in range(64):
        b = tbase(g, 0) + ti * 4
        rec = prg[b:b+4]
        pat = np.zeros((16, 16), dtype=np.uint8)
        pat[0:8, 0:8] = chr_tile(rec[0], CHR_BASE)
        pat[8:16, 0:8] = chr_tile(rec[1], CHR_BASE)
        pat[0:8, 8:16] = chr_tile(rec[2], CHR_BASE)
        pat[8:16, 8:16] = chr_tile(rec[3], CHR_BASE)
        tiles.append(pat)
grid = np.stack(tiles).reshape(4, 8, 8, 16, 16).transpose(0, 1, 3, 2, 4).reshape(4*128, 8*16)
img = np.zeros((grid.shape[0], grid.shape[1], 3), dtype=np.uint8)
for v in range(4):
    img[grid == v] = pal[v]
Image.fromarray(img).resize((grid.shape[1]*2, grid.shape[0]*2), Image.NEAREST).save(os.path.join(W, "gtables_sheet.png"))
print("group tables sheet saved (4 rows of 8x8=64 tiles each, g=0..3 top to bottom)")
