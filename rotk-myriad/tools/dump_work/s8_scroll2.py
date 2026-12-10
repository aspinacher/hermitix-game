# -*- coding: utf-8 -*-
"""s8_scroll2.py — 重估 a_bright 行走窗滚动量（接手 s7，输出落盘 JSON）
方法：与 s7 相同——对相邻帧做差分掩膜（膨胀8px 排除玩家/UI），在 ±40px 内暴力搜索
使未掩膜区域一致率最大的 (dy,dx)。结果存 scroll_chain.json 并打印。
"""
import os, struct, json
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

_cache = {}
def gd(k):
    if k in _cache: return _cache[k]
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    fr = load_gd(os.path.join(DUMP, cands[0]))
    _cache[k] = fr
    return fr

def est_shift(a, b, rng=40):
    d = np.any(a != b, axis=2)
    m = d.copy()
    for _ in range(8):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    inv = ~m
    tot = int(inv.sum())
    best = (0, 0, -1.0)
    for dy in range(-rng, rng+1):
        for dx in range(-rng, rng+1):
            bs = np.roll(np.roll(b, dy, axis=0), dx, axis=1)
            agree = int((np.logical_and(inv, np.all(a == bs, axis=2))).sum())
            sc = agree / tot
            if sc > best[2]:
                best = (dy, dx, sc)
    return best

pairs = []
for w0 in (118, 127, 136):
    for k in range(w0, w0+5):
        pairs.append((k, k+1))
# 跨窗衔接（中间有对话/关闭滚动，掩膜应能处理，一致率低则说明链断了）
for a, b in ((117,118),(122,127),(131,136),(122,123)):
    pairs.append((a, b))

res = {}
print("pair        dy   dx   agree%   diffpx")
for a, b in pairs:
    fa, fb = gd(a), gd(b)
    dpx = int(np.any(fa != fb, axis=2).sum())
    dy, dx, sc = est_shift(fa, fb)
    res[f"{a}->{b}"] = {"dy": dy, "dx": dx, "agree": round(sc*100, 2), "diffpx": dpx}
    print(f"k{a}->k{b}:  {dy:+3d} {dx:+3d}  {sc*100:6.2f}  {dpx}")

with open(os.path.join(WORK, "scroll_chain.json"), "w") as fh:
    json.dump(res, fh, indent=1)
print("saved scroll_chain.json")
