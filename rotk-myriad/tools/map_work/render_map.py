
# -*- coding: utf-8 -*-
import json, os, time
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
W = os.path.join(ROOT, "tools", "map_work")
t0 = time.time()

with open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8") as f:
    d = json.load(f)
lay = d["layout"]; NROW = 32; NCOL = 128

# 推断调色板（取自 tstd2 主色；非 ROM 调色板真值，详见 RENDER.md）
PAL = [
    (78, 124, 251),    # 0 底色：海蓝（tstd2 海洋主色）
    (58, 108, 0),      # 1 过渡：暗绿（tstd2 深绿）
    (143, 223, 0),     # 2 过渡：亮绿（tstd2 草地主色）
    (249, 206, 145),   # 3 高亮：沙色（tstd2 道路/浅地色）
    (0, 0, 0),         # 4 空白象限 -> 黑（按任务规定）
]

# 每瓦片预生成 16x16 索引补丁；象限序 rec[0]=TL, rec[1]=BL, rec[2]=TR, rec[3]=BR（qy + qx*2）
patches = {}
for t in d["tileset"]:
    pat = np.full((16, 16), 4, dtype=np.uint8)
    for qi, (oy, ox) in enumerate([(0, 0), (8, 0), (0, 8), (8, 8)]):  # TL,BL,TR,BR
        q = t["chr"][qi]  # [4][16]
        if any(q):
            lo = np.unpackbits(np.array(q[0:8], dtype=np.uint8)).reshape(8, 8)   # MSB 在左
            hi = np.unpackbits(np.array(q[8:16], dtype=np.uint8)).reshape(8, 8)
            pat[oy:oy+8, ox:ox+8] = (lo | (hi << 1)).astype(np.uint8)
    patches[t["id"]] = pat

H, Wd = NROW * 128, NCOL * 128
idx = np.full((H, Wd), 4, dtype=np.uint8)
for c in range(NCOL):
    for r in range(NROW):
        cell = lay[c * NROW + r]          # 扁平序 = D*32 + F（D=列, F=行，extract_world_map.py 实证）
        y0 = r * 128; x0 = c * 128
        for ty in range(8):
            row = cell[ty]
            yy = y0 + ty * 16
            for tx in range(8):
                xx = x0 + tx * 16
                idx[yy:yy+16, xx:xx+16] = patches[row[tx]]

vals = np.bincount(idx.ravel(), minlength=5)
tot = H * Wd
names = ["0 海蓝底", "1 暗绿", "2 亮绿", "3 沙色", "4 空白(黑)"]
print("pixel shares:")
for i in range(5):
    print("  %s: %.3f%% (%d px)" % (names[i], vals[i] / tot * 100, int(vals[i])))
land = (vals[1] + vals[2] + vals[3]) / tot * 100
print("land (non-sea non-black): %.2f%%" % land)

im = Image.fromarray(idx, mode="P")
pal = []
for c in PAL: pal += list(c)
pal += [0] * (768 - len(pal))
im.putpalette(pal)
im.save(os.path.join(W, "world_map_render.png"))
print("saved world_map_render.png", im.size, "elapsed %.1fs" % (time.time() - t0))
