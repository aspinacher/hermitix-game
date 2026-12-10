# -*- coding: utf-8 -*-
"""勘察字库 PNG 与映射缺口。只读分析，输出到 font_work/explore_report.txt。"""
import json, os, sys
from collections import Counter
import numpy as np
from PIL import Image

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(ROOT, "game", "assets")
OUT = os.path.join(HERE, "explore_report.txt")

lines = []
def p(*a):
    s = " ".join(str(x) for x in a)
    lines.append(s)
    print(s)

cm = {int(k): v for k, v in json.load(open(os.path.join(ASSETS, "char_map.json"), encoding="utf-8")).items()}
ext_raw = json.load(open(os.path.join(ASSETS, "char_map_ext.json"), encoding="utf-8"))
ext = {int(k): v for k, v in ext_raw.items() if k != "_meta"}

p("char_map entries:", len(cm))
p("ext entries:", len(ext), "idx:", sorted(ext))
p("char_map first 8:", list(cm.items())[:8])
p("char_map last 8:", list(cm.items())[-8:])
vals = list(cm.values()) + list(ext.values())
p("unique chars mapped:", len(set(vals)))
p("sample chars:", "".join(list(dict.fromkeys(vals))[:80]))

img = Image.open(os.path.join(ASSETS, "font_hanzi.png"))
p("font png:", img.size, img.mode)
arr = np.array(img.convert("L"))
hist = np.bincount(arr.flatten(), minlength=256)
top = np.argsort(hist)[::-1][:5]
p("top pixel values:", [(int(v), int(hist[v])) for v in top])

CW, CH = 11, 11
cols, rows = img.size[0] // CW, img.size[1] // CH
p("grid:", cols, "x", rows, "=", cols * rows, "cells")

covered = set(cm) | set(ext)
all_idx = list(range(cols * rows))
uncovered = [i for i in all_idx if i not in covered]
p("covered:", len(covered), "uncovered:", len(uncovered))

f_region = [i for i in range(0x100, 0xB2F) if i % 16 == 15]
f_uncovered = [i for i in f_region if i not in covered]
p("?F region(0x100-0xB2E, low nibble F): total", len(f_region), "uncovered", len(f_uncovered))

c = Counter(i % 16 for i in uncovered)
p("uncovered low-nibble dist:", sorted(c.items()))

bg = int(top[0])
def cell_block(idx):
    r, c2 = idx // cols, idx % cols
    return arr[r*CH:(r+1)*CH, c2*CW:(c2+1)*CW]
def ink_mask(idx):
    return cell_block(idx) != bg
def ascii_cell(idx):
    m = ink_mask(idx)
    return "\n".join("".join("#" if v else "." for v in row) for row in m)

# 已知字校验：取几个有辨识度的字
probe = []
for idx, ch in cm.items():
    if ch in ("劉", "備", "大", "力", "一", "王", "口", "回", "國", "軍"):
        probe.append((idx, ch))
p("probe known cells:")
for idx, ch in probe[:6]:
    p("cell %d (0x%X) '%s':" % (idx, idx, ch))
    p(ascii_cell(idx))

p("ext cells:")
for idx in sorted(ext):
    p("cell %d (0x%X) '%s':" % (idx, idx, ext[idx]))
    p(ascii_cell(idx))

# 空白格统计
blank = [i for i in uncovered if int(ink_mask(i).sum()) <= 1]
p("uncovered blank (ink<=1px):", len(blank))
nonblank = [i for i in uncovered if i not in set(blank)]
p("uncovered nonblank:", len(nonblank))

# 保存两张预览图：27 ext 格 + 部分未知格，8x 放大
def save_sheet(idxs, fname, per_row=9, scale=8):
    n = len(idxs)
    rows_n = (n + per_row - 1) // per_row
    W = per_row * (CW * scale + 8)
    H = rows_n * (CH * scale + 16)
    sheet = Image.new("L", (W, H), 128)
    from PIL import ImageDraw
    d = ImageDraw.Draw(sheet)
    for k, idx in enumerate(idxs):
        r, c2 = k // per_row, k % per_row
        x0, y0 = c2 * (CW * scale + 8), r * (CH * scale + 16)
        block = Image.fromarray(cell_block(idx)).resize((CW*scale, CH*scale), Image.NEAREST)
        sheet.paste(block, (x0, y0))
        d.text((x0, y0 + CH*scale + 2), str(idx), fill=255 if bg > 127 else 0)
    sheet.save(os.path.join(HERE, fname))
    p("saved", fname, "for", len(idxs), "cells")

save_sheet(sorted(ext), "preview_ext27.png")
save_sheet(f_uncovered[:54], "preview_F_0_53.png")

open(OUT, "w", encoding="utf-8").write("\n".join(lines))
p("report written:", OUT)
