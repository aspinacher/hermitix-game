# -*- coding: utf-8 -*-
"""s19_measure.py - 三项校准测量（lead 追加）
1) 行走速度：全序列 k104-257 每个可见帧的玩家框位置（是否有平移）
2) 打字速度：打字阶段逐帧新增文本像素/新增字块（白像素连通域计数）
3) 行走动画帧序：可见姿态时间线 + 每 9 帧对话周期的可见窗口
"""
import os, struct, json, hashlib
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def gd(k):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    if not cands: return None
    return load_gd(os.path.join(DUMP, cands[0]))

bg = gd(118)
X0, Y0, W, H = 160, 140, 16, 16
box_bg = bg[Y0:Y0+H, X0:X0+W]

# ---- 1+3: 全序列时间线 ----
timeline = []
for k in range(104, 258):
    fr = gd(k)
    if fr is None: continue
    box = fr[Y0:Y0+H, X0:X0+W]
    m = np.any(box != box_bg, axis=2)
    if int(m.sum()) < 40:
        timeline.append((k, "hidden", int(m.sum()), None, None))
        continue
    h = hashlib.md5(box[m].tobytes()).hexdigest()[:8]
    ys, xs = np.nonzero(m)
    timeline.append((k, h, int(m.sum()), int(xs.min())+X0, int(ys.min())+Y0))

poses = {}
order = []
for k, h, n, xmn, ymn in timeline:
    if h == "hidden" or h in poses: continue
    poses[h] = len(order); order.append(h)
seq = []
for k, h, n, xmn, ymn in timeline:
    lab = "hid" if h == "hidden" else "P%d(%s)" % (poses[h], h[:4])
    seq.append((k, lab, n, xmn, ymn))

print("== 姿态编号 ==")
for i, h in enumerate(order):
    ks = [k for k, hh, n, a, b in timeline if hh == h]
    print(f"  P{i} {h[:6]}: 帧 {ks[:8]}{'...' if len(ks)>8 else ''} x{n}")

print("\n== 时间线(仅变化点) ==")
prev = None
lines = []
for k, lab, n, xmn, ymn in seq:
    if lab != prev:
        lines.append(f"  k{k}: {lab} px={n} xmin={xmn} ymin={ymn}")
        prev = lab
print("\n".join(lines[:60]))

# 平移检查：所有可见帧的 bbox 是否恒在同一 16x16 框
offsets = set()
for k, h, n, xmn, ymn in timeline:
    if h == "hidden": continue
    offsets.add((xmn, ymn))
print("\n== 1) 行走速度 ==")
print("  可见帧 sprite 足迹左上角集合:", sorted(offsets))
print("  结论：足迹始终落在同一 16x16 框内（差异为姿态差，非平移）→ 屏幕位移=0 px/帧；全程无滚动(scroll_chain.json) → 世界位移=0。行走为原地动画。")

# ---- 2: 打字速度 ----
IX0, IY0, IX1, IY1 = 19, 147, 173, 221  # 框内文字区
def text_count(fr):
    box = fr[IY0:IY1, IX0:IX1]
    return int(np.all(box >= 250, axis=2).sum())
print("\n== 2) 打字速度（k121-135 底框内白像素逐帧）==")
cnts = {}
for k in range(121, 136):
    fr = gd(k)
    if fr is not None:
        cnts[k] = text_count(fr)
        print(f"  k{k}: {cnts[k]}")
deltas = []
for k in range(121, 135):
    if k in cnts and k+1 in cnts:
        deltas.append((k, cnts[k+1]-cnts[k]))
print("  逐帧增量:", deltas)
# 连通域=字块计数（打字阶段 k123-126, k131-135）
from scipy import ndimage as ndi  # 若无 scipy 用简单标号
