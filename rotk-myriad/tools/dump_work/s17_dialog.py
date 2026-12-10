# -*- coding: utf-8 -*-
"""s17_dialog.py v2 - 对话框真值（修正边厚测量）
A) png_09~14 文字屏对话框 -> dialog_box_truth.png (1x)
B) 宫殿底部对话框 k122 -> palace_dialog_box_truth.png (1x)
JSON: 矩形/边厚/边色/内衬色/黑色衬底矩形。
"""
import os, struct, json
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
ASSETS = os.path.join(ROOT, "game", "assets")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def run(lst):
    n = 0
    for v in lst:
        if v: n += 1
        else: break
    return n

def measure_box(frame, search=None):
    if search is not None:
        (sy0, sy1, sx0, sx1) = search
        view = frame[sy0:sy1, sx0:sx1]
        offy, offx = sy0, sx0
    else:
        view = frame; offy = offx = 0
    white = np.all(view >= 250, axis=2)
    if not white.any():
        return None
    rowcnt = white.sum(axis=1); colcnt = white.sum(axis=0)
    rows = np.nonzero(rowcnt > 80)[0]; cols = np.nonzero(colcnt > 40)[0]
    y0, y1 = int(rows.min()), int(rows.max())
    x0, x1 = int(cols.min()), int(cols.max())
    # 边厚：完整白行/列
    rows_full = np.all(white[y0:y1+1, x0:x1+1], axis=1)
    cols_full = np.all(white[y0:y1+1, x0:x1+1], axis=0)
    t_top = run(rows_full.tolist()); t_bot = run(rows_full[::-1].tolist())
    t_left = run(cols_full.tolist()); t_right = run(cols_full[::-1].tolist())
    inner = view[y0+t_top:y1-t_bot+1, x0+t_left:x1-t_right+1]
    uc = {}
    if inner.size:
        for c in map(tuple, inner.reshape(-1, 3).tolist()):
            uc[c] = uc.get(c, 0) + 1
    # 黑色衬底：框外扩搜索黑色矩形（全黑行/列）
    black = np.all(view <= 60, axis=2)
    res = {"rect_xywh": [int(x0+offx), int(y0+offy), int(x1-x0+1), int(y1-y0+1)],
           "border_thickness": {"top": t_top, "bottom": t_bot, "left": t_left, "right": t_right},
           "border_color": [255, 255, 255],
           "inner_colors_top3": [[list(c), int(n)] for c, n in sorted(uc.items(), key=lambda kv: -kv[1])[:3]],
           "inner_unique_colors": len(uc)}
    if inner.size:
        iy0, iy1, ix0, ix1 = y0+t_top, y1-t_bot, x0+t_left, x1-t_right
        b_rows = np.all(black[iy0:iy1+1, ix0:ix1+1], axis=1)
        b_cols = np.all(black[iy0:iy1+1, ix0:ix1+1], axis=0)
        res["black_backdrop_full_rows_in_inner"] = int(b_rows.sum())
        res["black_backdrop_full_cols_in_inner"] = int(b_cols.sum())
    return res

os.makedirs(ASSETS, exist_ok=True)
resA = {}
for i in range(9, 15):
    p = os.path.join(DUMP, "png_%02d_story_%d.png" % (i, i - 8))
    arr = np.asarray(Image.open(p).convert("RGB"))
    resA["png_%02d" % i] = measure_box(arr)
    print("png_%02d:" % i, resA["png_%02d" % i])

b = resA["png_09"]["rect_xywh"]
arr9 = np.asarray(Image.open(os.path.join(DUMP, "png_09_story_1.png")).convert("RGB"))
crop = arr9[b[1]:b[1]+b[3], b[0]:b[0]+b[2]]
Image.fromarray(crop).save(os.path.join(ASSETS, "dialog_box_truth.png"))
print("saved dialog_box_truth.png", crop.shape)

k122 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k122_"):
        k122 = load_gd(os.path.join(DUMP, f))
resB = measure_box(k122, search=(130, 236, 0, 190))
print("palace k122:", resB)
pb = resB["rect_xywh"]
cropB = k122[pb[1]:pb[1]+pb[3], pb[0]:pb[0]+pb[2]]
Image.fromarray(cropB).save(os.path.join(ASSETS, "palace_dialog_box_truth.png"))
print("saved palace_dialog_box_truth.png", cropB.shape)

# 宫殿黑色衬底外沿（相对白框）
wm = np.all(k122 >= 250, axis=2)
bm = np.all(k122 <= 60, axis=2)
reg_b = bm[130:236, 0:190]
rr = np.nonzero(reg_b.sum(axis=1) > 100)[0]; cc = np.nonzero(reg_b.sum(axis=0) > 60)[0]
black_rect = [int(cc.min()), int(rr.min())+130, int(cc.max()-cc.min()+1), int(rr.max()-rr.min()+1)]
print("palace black backdrop rect:", black_rect)

rects = {k: tuple(v["rect_xywh"]) for k, v in resA.items() if v}
out = {"story_screens_png09_14": resA,
       "palace_bottom_dialog_k122": resB,
       "palace_black_backdrop_rect_xywh": black_rect,
       "notes": "story=png_09~14 文字屏对话框；palace=行走序列底部对话框(k122 全开未打字)。png_12 无框(过场)。裁切=白框矩形含边框。",
       "verify": {"story_rect_consistent": len(set(rects.values())) == 1, "story_rects": {k: list(v) for k, v in rects.items()}}}
with open(os.path.join(WORK, "dialog_box_truth.json"), "w") as fh:
    json.dump(out, fh, indent=1, ensure_ascii=False)
with open(os.path.join(ASSETS, "dialog_box_truth.json"), "w") as fh:
    json.dump(out, fh, indent=1, ensure_ascii=False)
print("saved dialog_box_truth.json x2")
