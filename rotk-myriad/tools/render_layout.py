# -*- coding: utf-8 -*-
# 布局图案渲染：按 world_map_data.json v2（CL-222 口径）把每格 64 个 tile 索引
# 渲染为索引灰度图案（不依赖未闭合的 CHR 源）——用于与 tstd2 参照做布局比对。
# 用法：python render_layout.py [--render]   （--render 由子智能体执行生成 PNG）
import os, json, sys
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
d = json.load(open(os.path.join(ROOT, "extracted", "world_map_data.json"), encoding="utf-8"))
NCOL, NROW, CU = d["dims"]["cols"], d["dims"]["rows"], d["dims"]["cell_units"]
layout = d["layout"]
W, H = NCOL * 8, NROW * 8   # 1024 x 256（每 unit 1 像素，unit=16px → 全图 1/16 缩尺）
img = [[0] * W for _ in range(H)]
for col in range(NCOL):
    for row in range(NROW):
        cell = layout[col * NROW + row]
        for uc in range(64):
            uc_col, uc_row = uc // 8, uc % 8
            px_x = col * 8 + uc_col
            px_y = row * 8 + uc_row
            img[px_y][px_x] = cell[uc_row * 8 + uc_col]  # unit 内 2x2 象限同值（布局层）
stats = {}
for r in img:
    for v in r:
        stats[v] = stats.get(v, 0) + 1
top = sorted(stats.items(), key=lambda kv: -kv[1])[:12]
print("distinct tile ids:", len(stats))
print("top ids:", [(k, v, "%+.1f%%" % (v * 100.0 / (W * H))) for k, v in top])
# 海洋判定：最大占比 id 视为海洋
sea_id = top[0][0]
sea = [[1 if v == sea_id else 0 for v in r] for r in img]
def smooth(g):
    h, w = len(g), len(g[0])
    same = sum((g[y][x] == g[y][x+1]) for y in range(h) for x in range(w-1))
    same += sum((g[y][x] == g[y+1][x]) for y in range(h-1) for x in range(w))
    return same / (h*(w-1) + (h-1)*w)
print("layout smoothness (sea mask): %.3f" % smooth(sea))
# 转置假设对照（若 D/F 语义相反）
imgT = [[img[y][x] for y in range(H)] for x in range(W)]
seaT = [[1 if v == sea_id else 0 for v in r] for r in imgT]
print("transposed smoothness: %.3f" % smooth(seaT))
if "--render" in sys.argv:
    import zlib, struct
    def png(path, w, h, gray, pal):
        raw = bytearray()
        for y in range(h):
            raw.append(0)
            for x in range(w):
                raw += bytes(pal[gray[y][x] % len(pal)])
        def chunk(tag, data):
            c = struct.pack(">I", len(data)) + tag + data
            return c + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
        p = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 0, 0, 0, 0))
        p += chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")
        open(path, "wb").write(p)
    pal = [(20, 24, 40), (46, 74, 38), (90, 120, 60), (140, 160, 90), (200, 190, 120)]
    png(os.path.join(ROOT, "extracted", "world_layout_pattern.png"), W, H, img, pal)
    png(os.path.join(ROOT, "tools", "map_work", "layout_vs_ref.png"), W, H, sea, [(0, 0, 0), (230, 230, 230)])
    print("PNG written: extracted/world_layout_pattern.png + tools/map_work/layout_vs_ref.png")
