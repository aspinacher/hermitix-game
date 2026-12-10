# -*- coding: utf-8 -*-
"""s18_title_fixjson.py - 标题屏 1x/4x 产物 + 对话框 JSON 修正（边框结构精确化）"""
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

# ---- 标题屏 ----
t = load_gd(os.path.join(DUMP, "f_01_title.gd"))
im = Image.fromarray(t)
os.makedirs(ASSETS, exist_ok=True)
p1 = os.path.join(ASSETS, "title_screen_1x.png"); im.save(p1)
p4 = os.path.join(ASSETS, "title_screen_4x.png")
im.resize((1024, 960), Image.NEAREST).save(p4)
uc = sorted(set(map(tuple, t.reshape(-1, 3).tolist())))
print("title saved:", im.size, "4x", "独特色:", uc)

# ---- 对话框 JSON 修正 ----
with open(os.path.join(WORK, "dialog_box_truth.json"), "r", encoding="utf-8") as fh:
    dj = json.load(fh)

def border_profile(frame, x0, y0, x1, y1):
    white = np.all(frame >= 250, axis=2)
    sub = white[y0:y1+1, x0:x1+1]
    rows_full = sub.sum(axis=1); cols_full = sub.sum(axis=0)
    return {
        "outer_rect": [x0, y0, x1-x0+1, y1-y0+1],
        "top_rows_white_counts": [int(rows_full[0]), int(rows_full[1])],
        "bottom_rows_white_counts": [int(rows_full[-2]), int(rows_full[-1])],
        "left_cols_white_counts": [int(cols_full[0]), int(cols_full[1]), int(cols_full[2])],
        "right_cols_white_counts": [int(cols_full[-3]), int(cols_full[-2]), int(cols_full[-1])],
        "corner_pixel_top_left_white": bool(sub[0, 0]),
        "inner_black_rect": [x0+2, y0+2, x1-2, y1-2],
        "inner_size_wh": [x1-x0+1-4, y1-y0+1-4],
    }

# story: png_09 框 (49,145)-(206,222)
arr9 = np.asarray(Image.open(os.path.join(DUMP, "png_09_story_1.png")).convert("RGB"))
story_prof = border_profile(arr9, 49, 145, 206, 222)
# palace: k122 框 (17,145)-(174,222)
k122 = None
for f in os.listdir(DUMP):
    if f.startswith("a_bright_k122_"):
        k122 = load_gd(os.path.join(DUMP, f))
palace_prof = border_profile(k122, 17, 145, 174, 222)
print("story border:", json.dumps(story_prof))
print("palace border:", json.dumps(palace_prof))

dj["border_structure"] = {
    "story_png09": story_prof,
    "palace_k122": palace_prof,
    "conclusion": "两框同尺寸 158x78；白边 2px（上下 y145-146 / y221-222，左右 x17-18 / x173-174），四角外角 1px 为黑色圆角缺口；内部纯黑 (0,0,0)。palace 框位于 x17，story 框位于 x49，y 相同 (145..222)。",
}
dj["verify"]["palace_border_2px"] = palace_prof["top_rows_white_counts"] == [156, 158] and palace_prof["bottom_rows_white_counts"] == [158, 156]
with open(os.path.join(WORK, "dialog_box_truth.json"), "w", encoding="utf-8") as fh:
    json.dump(dj, fh, indent=1, ensure_ascii=False)
with open(os.path.join(ASSETS, "dialog_box_truth.json"), "w", encoding="utf-8") as fh:
    json.dump(dj, fh, indent=1, ensure_ascii=False)
print("dialog json updated x2")
