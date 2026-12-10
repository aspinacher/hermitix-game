# -*- coding: utf-8 -*-
import os, struct
import numpy as np
from PIL import Image
from collections import Counter, defaultdict

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")
NAMES = ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"]

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def load_bin(name): return open(os.path.join(DUMP, name), "rb").read()

def decode_tiles(chrdata, table):
    base = table * 4096
    tiles = np.zeros((256, 8, 8), np.uint8)
    for t in range(256):
        ch = chrdata[base + t*16: base + t*16 + 16]
        lo = np.unpackbits(np.frombuffer(ch[0:8], np.uint8).reshape(8, 1), axis=1)
        hi = np.unpackbits(np.frombuffer(ch[8:16], np.uint8).reshape(8, 1), axis=1)
        tiles[t] = (lo | (hi << 1)).astype(np.uint8)
    return tiles

def bg_index_image(nt, tiles, attr_mode=0):
    img = np.zeros((240, 256), np.uint8)
    for ty in range(30):
        for tx in range(32):
            t = nt[ty*32 + tx]
            at = nt[960 + (ty//4)*8 + (tx//4)]
            if attr_mode == 0:      # standard
                shift = ((ty % 4)//2)*4 + ((tx % 4)//2)*2
            elif attr_mode == 1:    # swapped ty/tx
                shift = ((tx % 4)//2)*4 + ((ty % 4)//2)*2
            elif attr_mode == 2:    # reversed quadrants
                shift = 6 - (((ty % 4)//2)*4 + ((tx % 4)//2)*2)
            else:                   # all group0
                shift = 0
            group = (at >> shift) & 3
            v = tiles[t]
            img[ty*8:ty*8+8, tx*8:tx*8+8] = np.where(v == 0, 0, group*4 + v).astype(np.uint8)
    return img

def iou(mask_a, mask_b):
    inter = np.logical_and(mask_a, mask_b).sum(); union = np.logical_or(mask_a, mask_b).sum()
    return inter / union if union else 1.0

print("== structure check: predicted-nonblank vs actual-nonblack ==")
for i in (1, 9, 12):
    nm = f"f_{i:02d}_{NAMES[i-1]}"
    fr = load_gd(os.path.join(DUMP, nm + ".gd"))
    nonblack = np.any(fr != 0, axis=2)
    nt = load_bin("nt_0_title.bin" if i == 1 else f"nt_{i-1}.bin")
    ch = load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin")
    for tbl in (0, 1):
        tiles = decode_tiles(ch, tbl)
        for am in (0, 1, 2, 3):
            idx = bg_index_image(nt, tiles, am)
            pred = idx != 0
            print(f"  {nm} t{tbl} attr{am}: IoU={iou(pred, nonblack)*100:.1f}% pred={int(pred.sum())} actual={int(nonblack.sum())}")
    # border slot histogram for story frames
    if i == 9:
        idx = bg_index_image(nt, decode_tiles(ch, 0), 0)
        h = Counter(idx[nonblack].ravel().tolist())
        print("  f_09 nonblack-pixel slot histogram:", dict(h))
        # where are slot2 pixels?
        ys, xs = np.nonzero(idx == 2)
        print("  slot2 pixel count:", len(ys), " sample coords:", list(zip(ys[:5].tolist(), xs[:5].tolist())))

# attr variant IoU across ALL scenes, table0
print("\n== attr variant IoU all scenes (t0) ==")
for i in range(1, 14):
    nm = f"f_{i:02d}_{NAMES[i-1]}"
    fr = load_gd(os.path.join(DUMP, nm + ".gd"))
    nonblack = np.any(fr != 0, axis=2)
    nt = load_bin("nt_0_title.bin" if i == 1 else f"nt_{i-1}.bin")
    tiles = decode_tiles(load_bin(f"c_{i:02d}_{NAMES[i-1]}.bin"), 0)
    row = []
    for am in (0, 1, 2, 3):
        idx = bg_index_image(nt, tiles, am)
        row.append(f"a{am}={iou(idx != 0, nonblack)*100:.0f}%")
    print(f"  {nm}: " + "  ".join(row))
