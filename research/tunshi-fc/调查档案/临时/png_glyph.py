#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""png_glyph.py — 纯 Python PNG 编码 + NES 字形渲染（无 PIL）。

公共 API:
  write_png(path, w, h, rows)      rows: list[bytes], 每行 w*3 字节 RGB
  glyph16(g32, order)              32B 1bpp 字形 -> 16x16 的 0/1 矩阵
  render_cells(cells, hyp, scale, cols, path)  网格渲染
"""
import os
import struct
import zlib

BASE = r"D:/workspace/hermitix-game/research/tunshi-fc"
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
OUTDIR = os.path.join(BASE, "调查档案", "临时")

rom = open(ROM, "rb").read()
PRG = rom[16:16 + 640 * 1024]


def _chunk(tag, d):
    c = tag + d
    return struct.pack(">I", len(d)) + c + struct.pack(">I", zlib.crc32(c) & 0xFFFFFFFF)


def write_png(path, w, h, rows):
    assert len(rows) == h, (len(rows), h)
    for r in rows:
        assert len(r) == w * 3, (len(r), w * 3)
    raw = b"".join(b"\x00" + bytes(r) for r in rows)
    blob = b"\x89PNG\r\n\x1a\n"
    blob += _chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
    blob += _chunk(b"IDAT", zlib.compress(raw, 9))
    blob += _chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(blob)
    return path


def tile8(b8):
    out = []
    for y in range(8):
        v = b8[y]
        out.append([(v >> (7 - x)) & 1 for x in range(8)])
    return out


def glyph16(g32, order):
    """order[k] = 放在位置 k 的 tile 块下标。位置: 0=TL 1=TR 2=BL 3=BR"""
    assert len(g32) == 32
    tiles = [tile8(g32[i * 8:i * 8 + 8]) for i in range(4)]
    m = [[0] * 16 for _ in range(16)]
    pos = {0: (0, 0), 1: (0, 8), 2: (8, 0), 3: (8, 8)}
    for k, t in enumerate(tiles):
        oy, ox = pos[order[k]]
        for y in range(8):
            for x in range(8):
                m[oy + y][ox + x] = t[y][x]
    return m


HYPS = {
    "H1_rowmajor": (0, 1, 2, 3),
    "H2_colmajor": (0, 2, 1, 3),
    "H3_rowrev": (0, 1, 3, 2),
    "H4_colrev": (0, 3, 2, 1),
}

KNOWN = {"个": 0x82A00, "哪": 0x82A80, "登": 0x84320, "记": 0x84340, "录": 0x84720}


def render_cells(cells, hyp, scale, cols, path, bg=255, gap=10, bar_h=22, bar_v=200):
    """cells: [(label, g32)]。label: str（会以 bar 高度标记区分，不渲染文字）。"""
    n = len(cells)
    nrows = (n + cols - 1) // cols
    cw = 16 * scale
    w = cols * cw + (cols - 1) * gap
    h = nrows * (cw + bar_h) + (nrows - 1) * gap
    grid = [bytearray([bg]) * (w * 3) for _ in range(h)]

    def put(gx, gy, v):
        if 0 <= gx < w and 0 <= gy < h:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v

    for i, (lbl, g32) in enumerate(cells):
        r, c = divmod(i, cols)
        ox = c * (cw + gap)
        oy = r * (cw + bar_h + gap)
        m = glyph16(g32, hyp)
        ink = 0
        for y in range(16):
            for x in range(16):
                v = 0 if m[y][x] else bg
                if m[y][x]:
                    ink += 1
                for dy in range(scale):
                    for dx in range(scale):
                        put(ox + x * scale + dx, oy + y * scale + dy, v)
        # label bar: 用笔画密度 + 首字符编码画一条标记带，便于人眼对应编号
        bar_y = oy + cw + 4
        dens = ink / 256
        for x in range(cw):
            on = (x / cw) < dens
            for dy in range(bar_h - 8):
                put(ox + x, bar_y + dy, bar_v if on else bg)
    write_png(path, w, h, grid)
    return path, w, h


def libA(i):
    return PRG[0x1D810 + i * 32:0x1D810 + i * 32 + 32]


if __name__ == "__main__":
    os.makedirs(OUTDIR, exist_ok=True)
    kc = [(hz, PRG[o:o + 32]) for hz, o in KNOWN.items()]
    for hn, hy in HYPS.items():
        p, w, h = render_cells(kc, hy, 14, 5, os.path.join(OUTDIR, f"calib_{hn}.png"))
        print(f"calib_{hn}.png  {w}x{h}")
    for hn in ("H1_rowmajor", "H2_colmajor"):
        cells = [(f"{i}", libA(i)) for i in range(24)]
        p, w, h = render_cells(cells, HYPS[hn], 8, 6, os.path.join(OUTDIR, f"libA_first24_{hn}.png"))
        print(f"libA_first24_{hn}.png  {w}x{h}")

# ---------- 补充：位序反转 + 全变体矩阵 ----------
def glyph16b(g32, order, msb_first=True):
    assert len(g32) == 32
    def rd(b8):
        out = []
        for y in range(8):
            v = b8[y]
            if msb_first:
                out.append([(v >> (7 - x)) & 1 for x in range(8)])
            else:
                out.append([(v >> x) & 1 for x in range(8)])
        return out
    tiles = [rd(g32[i * 8:i * 8 + 8]) for i in range(4)]
    m = [[0] * 16 for _ in range(16)]
    pos = {0: (0, 0), 1: (0, 8), 2: (8, 0), 3: (8, 8)}
    for k, t in enumerate(tiles):
        oy, ox = pos[order[k]]
        for y in range(8):
            for x in range(8):
                m[oy + y][ox + x] = t[y][x]
    return m


def render_matrix(variants, cells, scale, path, gap=8, sep=14):
    """variants: [(label, order, msb)]  cells: [(label,g32)]
    渲染 rows=len(variants) x cols=len(cells) 的矩阵，行间用分隔带隔开。"""
    nv, nc = len(variants), len(cells)
    cw = 16 * scale
    w = nc * cw + (nc - 1) * gap
    rowh = cw + sep
    h = nv * rowh
    grid = [bytearray([255]) * (w * 3) for _ in range(h)]

    def put(gx, gy, v):
        if 0 <= gx < w and 0 <= gy < h:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v

    for vi, (vlab, order, msb) in enumerate(variants):
        oy = vi * rowh
        for ci, (clab, g32) in enumerate(cells):
            ox = ci * (cw + gap)
            m = glyph16b(g32, order, msb)
            for y in range(16):
                for x in range(16):
                    v = 0 if m[y][x] else 255
                    for dy in range(scale):
                        for dx in range(scale):
                            put(ox + x * scale + dx, oy + y * scale + dy, v)
    # 分隔带（灰）
    for vi in range(1, nv):
        gy = vi * rowh - sep // 2
        for y in range(3):
            for x in range(w):
                put(x, gy + y, 150)
    write_png(path, w, h, grid)
    return path, w, h


# ---------- 定案渲染参数 ----------
CORRECT = (0, 2, 1, 3)   # tile0=TL tile1=BL tile2=TR tile3=BR (列优先)
MSB = False              # LSB-first

DIGIT = {
    '0': ["111", "101", "101", "101", "111"],
    '1': ["010", "110", "010", "010", "111"],
    '2': ["111", "001", "111", "100", "111"],
    '3': ["111", "001", "111", "001", "111"],
    '4': ["101", "101", "111", "001", "001"],
    '5': ["111", "100", "111", "001", "111"],
    '6': ["111", "100", "111", "101", "111"],
    '7': ["111", "001", "010", "010", "010"],
    '8': ["111", "101", "111", "101", "111"],
    '9': ["111", "101", "111", "001", "111"],
    ' ': ["000", "000", "000", "000", "000"],
}


def draw_digits(grid, w, h, x0, y0, text, scale=2, color=120):
    def put(gx, gy, v):
        if 0 <= gx < w and 0 <= gy < h:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v
    cx = x0
    for ch in text:
        pat = DIGIT.get(ch, DIGIT[' '])
        for r in range(5):
            for c in range(3):
                if pat[r][c] == '1':
                    for dy in range(scale):
                        for dx in range(scale):
                            put(cx + c * scale + dx, y0 + r * scale + dy, color)
        cx += 4 * scale


def render_glyph_sheet(cells, path, cols=8, scale=11, start_idx=0):
    """cells: [(gid, g32)]，每格上/下方标注 gid 十进制。"""
    n = len(cells)
    nrows = (n + cols - 1) // cols
    cw = 16 * scale
    lab = 14
    gap = 9
    w = cols * cw + (cols - 1) * gap
    h = nrows * (cw + lab) + (nrows - 1) * gap
    grid = [bytearray([255]) * (w * 3) for _ in range(h)]

    def put(gx, gy, v):
        if 0 <= gx < w and 0 <= gy < h:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v

    for i, (gid, g32) in enumerate(cells):
        r, c = divmod(i, cols)
        ox = c * (cw + gap)
        oy = r * (cw + lab + gap)
        m = glyph16b(g32, CORRECT, MSB)
        for y in range(16):
            for x in range(16):
                v = 0 if m[y][x] else 255
                for dy in range(scale):
                    for dx in range(scale):
                        put(ox + x * scale + dx, oy + y * scale + dy, v)
        # 顶部编号条
        txt = str(start_idx + gid) if isinstance(gid, int) else str(gid)
        draw_digits(grid, w, h, ox + 3, oy + 3, txt, scale=2, color=110)
    write_png(path, w, h, grid)
    return path, w, h


def libA_slice(i, n=1):
    return [PRG[0x1D810 + j * 32:0x1D810 + j * 32 + 32] for j in range(i, i + n)]


# ---------- 文本渲染（独立于任何汉字映射） ----------
def render_text_line(codes, path, scale=12, cols=None, gap=4):
    """codes: list[int] 字形码；按 libA 位图横向渲染成一行中文。"""
    n = len(codes)
    cw = 16 * scale
    w = n * cw + (n - 1) * gap
    h = cw
    grid = [bytearray([255]) * (w * 3) for _ in range(h)]

    def put(gx, gy, v):
        if 0 <= gx < w and 0 <= gy < h:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v

    for i, code in enumerate(codes):
        g32 = PRG[0x1D810 + code * 32: 0x1D810 + code * 32 + 32]
        m = glyph16b(g32, CORRECT, MSB)
        ox = i * (cw + gap)
        for y in range(16):
            for x in range(16):
                v = 0 if m[y][x] else 255
                for dy in range(scale):
                    for dx in range(scale):
                        put(ox + x * scale + dx, y * scale + dy, v)
    write_png(path, w, h, grid)
    return path, w, h


# ---------- 带编号批量图鉴 ----------
def render_atlas(codes, path, cols=6, scale=10, start=None, gap=7, lab_h=16):
    """codes: list[int] 字形码；cols 列；每格上方画编号（十进制约3位）。"""
    n = len(codes)
    rows = (n + cols - 1) // cols
    cw = 16 * scale
    W = cols * cw + (cols - 1) * gap
    H = rows * (cw + lab_h) + (rows - 1) * gap
    grid = [bytearray([255]) * (W * 3) for _ in range(H)]

    def put(gx, gy, v):
        if 0 <= gx < W and 0 <= gy < H:
            i = gx * 3
            grid[gy][i] = grid[gy][i + 1] = grid[gy][i + 2] = v

    for i, c in enumerate(codes):
        r, col = divmod(i, cols)
        ox = col * (cw + gap)
        oy = r * (cw + lab_h + gap)
        txt = str(c if start is None else start + c)
        draw_digits(grid, W, H, ox + 2, oy + 2, txt, scale=2, color=100)
        g = PRG[0x1D810 + c * 32:0x1D810 + c * 32 + 32]
        m = glyph16b(g, CORRECT, MSB)
        for y in range(16):
            for x in range(16):
                v = 0 if m[y][x] else 255
                for dy in range(scale):
                    for dx in range(scale):
                        put(ox + x * scale + dx, oy + lab_h + y * scale + dy, v)
    write_png(path, W, H, grid)
    return path, W, H
