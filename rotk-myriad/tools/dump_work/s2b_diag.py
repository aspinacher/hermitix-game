# -*- coding: utf-8 -*-
import os, struct, binascii
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")
os.makedirs(os.path.join(WORK, "view"), exist_ok=True)

NAMES = ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"]

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def load_bin(name): return open(os.path.join(DUMP, name), "rb").read()

print("== c_XX: table0 vs table1 identical? ==")
for i in range(1, 15):
    d = load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin")
    t0nz = int(np.count_nonzero(np.frombuffer(d[:4096], np.uint8)))
    t1nz = int(np.count_nonzero(np.frombuffer(d[4096:], np.uint8)))
    print(f"  c_{i:02d}: t0==t1 {d[:4096]==d[4096:]}  nz t0={t0nz} t1={t1nz}")

print("== chr_N vs c_XX differing bytes ==")
for i in range(1, 14):
    n = i - 1
    nm = "chr_0_title.bin" if n == 0 else ("chr_1_afterstart.bin" if n == 1 else f"chr_{n}.bin")
    d1 = np.frombuffer(load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin"), np.uint8)
    d2 = np.frombuffer(load_bin(nm), np.uint8)
    diff = int((d1 != d2).sum())
    half = "half" if (d1[:4096] != d2[:4096]).sum() == 0 or (d1[4096:] != d2[4096:]).sum() == 0 else "both"
    print(f"  c_{i:02d} vs {nm}: diff={diff} ({(d1[:4096]!=d2[:4096]).sum()} t0 / {(d1[4096:]!=d2[4096:]).sum()} t1)")

print("== palettes hex ==")
for i in (1, 2, 9, 12):
    print(f"  p_{i:02d}:", binascii.hexlify(load_bin(f"p_{i:02d}_{NAMES[i-1]}.bin")).decode())
print("  palette.bin:", binascii.hexlify(load_bin("palette.bin")).decode())
print("  oam_cpu.bin:", binascii.hexlify(load_bin("oam_cpu.bin")).decode())

def decode_tiles(chrdata, table):
    base = table * 4096
    tiles = np.zeros((256, 8, 8), np.uint8)
    for t in range(256):
        ch = chrdata[base + t*16: base + t*16 + 16]
        lo = np.unpackbits(np.frombuffer(ch[0:8], np.uint8).reshape(8, 1), axis=1)
        hi = np.unpackbits(np.frombuffer(ch[8:16], np.uint8).reshape(8, 1), axis=1)
        tiles[t] = (lo | (hi << 1)).astype(np.uint8)
    return tiles

def bg_index_image(nt, tiles):
    img = np.zeros((240, 256), np.uint8)
    for ty in range(30):
        for tx in range(32):
            t = nt[ty*32 + tx]
            at = nt[960 + (ty//4)*8 + (tx//4)]
            shift = ((ty % 4)//2)*4 + ((tx % 4)//2)*2
            group = (at >> shift) & 3
            v = tiles[t]
            img[ty*8:ty*8+8, tx*8:tx*8+8] = np.where(v == 0, 0, group*4 + v).astype(np.uint8)
    return img

def consistency(frame, idx_img):
    votes = {}
    fi = idx_img.ravel().tolist()
    fc = frame.reshape(-1, 3)
    from collections import Counter, defaultdict
    vd = defaultdict(Counter)
    for slot, c in zip(fi, map(tuple, fc.tolist())):
        vd[slot][c] += 1
    agree = sum(cnt.most_common(1)[0][1] for cnt in vd.values())
    return agree / fi.__len__()

# test which chr set reproduces f_09 text: consistency per chr source
print("== f_09 BG consistency: c_09 vs chr_8 (both tables) ==")
f09 = load_gd(os.path.join(DUMP, "f_09_story_1.gd"))
nt8 = load_bin("nt_8.bin")
c09 = load_bin("c_09_story_1.bin"); chr8 = load_bin("chr_8.bin")
for tag, ch in (("c_09", c09), ("chr_8", chr8)):
    for tbl in (0, 1):
        idx = bg_index_image(nt8, decode_tiles(ch, tbl))
        print(f"  {tag} t{tbl}: cons={consistency(f09, idx)*100:.2f}%")

# save view images for f_09 and title
for i, nm in ((9, "f_09_story_1"), (1, "f_01_title")):
    fr = load_gd(os.path.join(DUMP, nm + ".gd"))
    Image.fromarray(fr).save(os.path.join(WORK, "view", f"{nm}_frame.png"))
    ntname = "nt_0_title.bin" if i == 1 else "nt_8.bin"
    nt = load_bin(ntname)
    ch = load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin")
    rend = np.zeros((240, 256, 3), np.uint8)
    idx = bg_index_image(nt, decode_tiles(ch, 0))
    # simple: render slot->modal color
    from collections import Counter, defaultdict
    vd = defaultdict(Counter)
    for slot, c in zip(idx.ravel().tolist(), map(tuple, fr.reshape(-1, 3).tolist())):
        vd[slot][c] += 1
    for slot, cnt in vd.items():
        rend[idx == slot] = cnt.most_common(1)[0][0]
    Image.fromarray(rend).save(os.path.join(WORK, "view", f"{nm}_recon_t0.png"))
    dm = np.any(rend != fr, axis=2)
    mimg = np.zeros((240, 256, 3), np.uint8); mimg[dm] = (255, 0, 0)
    Image.fromarray(mimg).save(os.path.join(WORK, "view", f"{nm}_diffmask.png"))
    print(f"  {nm}: recon match={100*(1-dm.mean()):.2f}%  diffPx={int(dm.sum())}")
