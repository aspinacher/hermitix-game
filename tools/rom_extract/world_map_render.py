#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
world_map_render.py —— 从 ROM 静态表渲染**完整**世界地图（CL-215）。

数据链（全部 ROM 直读，见 research/tunshi-fc/设计文档/地图复刻方案.md）：
  世界网格 PRG $9000（GRID_BASE = 0x32*0x2000+0x1000）：每格 2 字节 = (block_index, tile_bank)
  块：tile_bank*0x2000 + block_index*64 起 128 字节 = 64 个 tile 索引(8×8) + 64 个属性字节
  tile 表：group $1D 选表（$DA50/$DA60 → bank 0x1E/0x20/0x22/0x24），每索引 4 字节 = TL/BL/TR/BR 象限
  CHR：PRG 0x37200 起 0x2000 字节（运行时 CHR-RAM 位图源）

与 research 侧旧脚本的差异：**渲染整格 8×8 tile 索引**（旧脚本像素缓冲只有 16×16，
只画出了每格左上角 1 个 tile 索引，故 world-map-overview.png 只是缩略示意，不是完整地图）。

用法:
  python world_map_render.py --out .tmp/world-full.png --meta rotk-myriad/data/rom/world-cells.json --scale 2
  python world_map_render.py --out .tmp/world-region.png --crop 60,4,8,8 --scale 8
"""

import argparse
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"

GRID_BASE = 0x32 * 0x2000 + 0x1000
NCOL, NROW = 128, 32
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x1E, 0x1E, 0x1E, 0x20, 0x20, 0x20, 0x20,
        0x22, 0x22, 0x22, 0x22, 0x24, 0x24, 0x24, 0x24]

# 近似配色（与 research 侧 worldmap_render.py 同口径：结构真值、颜色近似）
CMAP = {(0, 0): (0x18, 0x18, 0x28), (1, 0): (0x2E, 0x4A, 0x24),
        (0, 1): (0x7A, 0x8B, 0x5A), (1, 1): (0xF0, 0xF0, 0xD8)}


class World:
    def __init__(self, rom_path):
        raw = Path(rom_path).read_bytes()
        self.prg = raw[0x10:]
        self.chr = self.prg[0x37200:0x37200 + 0x2000]
        self._block_cache = {}
        self._tile_cache = {}

    def grid_cell(self, d, f):
        off = GRID_BASE + d * 64 + f * 2
        return self.prg[off], self.prg[off + 1]

    def block(self, tb, bi):
        key = (tb, bi)
        if key not in self._block_cache:
            boff = tb * 0x2000 + bi * 64
            self._block_cache[key] = self.prg[boff:boff + 128]
        return self._block_cache[key]

    def tile_rec(self, g, idx, attr=False):
        """tile 表条目（4 字节 = TL/BL/TR/BR 象限 CHR 号）。

        CL-215 按设计文档 §3.5 修正偏移方向：属性位为 0 时跳过 'ADC #$03'，
        tile 表基址 = 去掉 +0x300 的地址；属性位为 1 = 主路径（含 +0x300）。
        （此前实现把两者写反，已订正。）
        """
        key = (g, idx, attr)
        if key not in self._tile_cache:
            base = DA60[g % 4] * 0x2000 + ((DA50[g % 4] - 0x80) * 0x100) + idx * 4
            if attr:
                base += 0x300
            self._tile_cache[key] = list(self.prg[base:base + 4])
        return self._tile_cache[key]

    @staticmethod
    def attr_bit(attr_byte, qy, ty):
        """属性字节里与当前象限相关的位（设计文档 §3.2：bit($0E/2)）。

        $0E = 16px tile 内像素行（0..15）→ bit = y/2（0..7）。
        象限 qy=0 覆盖 y 0..7（bit 0..3），qy=1 覆盖 y 8..15（bit 4..7）。
        取该象限区间的任一位（此处取低位）作为「属性位=1」判据。
        """
        shift = qy * 4
        return (attr_byte >> shift) & 1

    def cell_image(self, d, f):
        """世界格 → 128x128 像素 PIL 图（8x8 tile 索引，每索引 16x16）。"""
        bi, tb = self.grid_cell(d, f)
        blk = self.block(tb, bi)
        g = 0 if d < 80 else 7
        img = Image.new("RGB", (128, 128), (0, 0, 0))
        px = img.load()
        for ty in range(8):
            for tx in range(8):
                ti = blk[ty * 8 + tx]
                attr = blk[64 + ty * 8 + tx]
                # 属性位语义（设计文档 §3.2）：位掩码，bit = 16px tile 内的 8 像素行对
                # （bit(y/2)，y = 象限内 0..15 像素行 + qy*8）。此bit选 tile 表 +$300 偏移。
                for qy in range(2):
                    rec = self.tile_rec(g, ti, attr=self.attr_bit(attr, qy, ty))
                    for qx in range(2):
                        t = rec[qy * 2 + qx]
                        base = t * 16
                        if base + 15 >= len(self.chr):
                            continue
                        for y in range(8):
                            p0 = self.chr[base + y]
                            p1 = self.chr[base + 8 + y]
                            oy = (ty * 2 + qy) * 8 + y
                            for x in range(8):
                                bit = 7 - x
                                c = CMAP[((p0 >> bit) & 1, (p1 >> bit) & 1)]
                                ox = (tx * 2 + qx) * 8 + x
                                px[ox, oy] = c
        return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rom", default=str(DEFAULT_ROM))
    ap.add_argument("--out", required=True, help="输出 PNG")
    ap.add_argument("--meta", default=None, help="输出每格 (block,bank) 元数据 JSON")
    ap.add_argument("--scale", type=int, default=2, help="每世界格边长像素（128=原始；2=1/2 缩略）")
    ap.add_argument("--crop", default=None, help="裁剪 D0,F0,W,H（世界格坐标）")
    args = ap.parse_args()

    w = World(args.rom)
    if args.crop:
        d0, f0, wc, hc = [int(x) for x in args.crop.split(",")]
    else:
        d0, f0, wc, hc = 0, 0, NCOL, NROW
    cell_px = 128
    out_w, out_h = wc * cell_px, hc * cell_px
    canvas = Image.new("RGB", (out_w, out_h), (0, 0, 0))
    meta_cells = []
    for d in range(d0, d0 + wc):
        for f in range(f0, f0 + hc):
            bi, tb = w.grid_cell(d, f)
            meta_cells.append({"d": d, "f": f, "block": bi, "bank": tb})
            canvas.paste(w.cell_image(d, f), ((d - d0) * cell_px, (f - f0) * cell_px))
    if args.scale != 1:
        canvas = canvas.resize((out_w // args.scale, out_h // args.scale), Image.NEAREST)
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(outp)
    print(f"[world_map_render] {outp} {canvas.width}x{canvas.height}（世界格 {wc}x{hc} @ 1/{args.scale}）")
    if args.meta:
        mp = Path(args.meta)
        mp.parent.mkdir(parents=True, exist_ok=True)
        mp.write_text(json.dumps({
            "source": "ROM 世界网格直读（GRID_BASE=0x32*0x2000+0x1000，128x32 格，每格 128x128 px）",
            "cols": NCOL, "rows": NROW, "cell_px": cell_px,
            "cells": meta_cells}, ensure_ascii=False, indent=1), encoding="utf-8")
        print(f"[world_map_render] -> {mp}（{len(meta_cells)} 格）")


if __name__ == "__main__":
    main()
