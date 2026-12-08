#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""world_map_render.py —— 从 ROM 静态表渲染世界地图（CL-216 修订版）。

数据链（全部 ROM 直读，字节级实证见 docs/数据资料/世界地图块链字节级定案-20261208.md）：
  世界网格 PRG $65000（CPU $9000，bank $32）：$0D=列(0..127) × $0F=行(0..31)，
    每格 2 字节 = (block_index, tile_bank)。
  块：bank*0x2000 + **72**×block_index；块 = 64 字节 tile 索引 + 8 字节属性。
    块内单位（16×16 px）按**列主序**索引：unit[8×列 + 行]。
  属性：块+0x40+列 → 每列 1 字节；bit(7-行) = 1 选主表(+0x400)，0 选备用表(+0x000)。
  tile 表：group = (列<80 ? 0 : 7)；CPU 基址 = $DA50[group]×0x100；
    表项 = 基址 + tile×4 + (属性位?0x400:0)；bank = $DA60[group]；
    PRG = bank×0x2000 + (CPU-0x8000)。记录 4 字节序 = TL,TR,BL,BR。
  CHR：**运行态 CHR-RAM**（默认取 .tmp/mesen_out/worldmap/w0/chr.bin；
    实测与 PRG 0x37200 标题字库相差 2416 字节 ⇒ 标题字库不可用作世界地图 CHR 源）。
    可用 --chr 指定其它采集帧的 chr.bin。

用法：
  python world_map_render.py --out .tmp/world-full.png --meta rotk-myriad/data/rom/world-cells.json --scale 4
  python world_map_render.py --out .tmp/world-d0.png --crop 0,0,8,4 --scale 2
  python world_map_render.py --selftest          # 客观指标（接缝连续率），不依赖肉眼
  python world_map_render.py --selftest --legacy # 复现旧口径（×64 步长等）作对照
"""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_ROM = ROOT / ".rom-research" / "roms" / "吞食天地2 诸葛孔明传.nes"
DEFAULT_CHR = ROOT / ".tmp" / "mesen_out" / "worldmap" / "w0" / "chr.bin"

GRID = 0x32 * 0x2000 + 0x1000      # CPU $9000 (bank $32)
NCOL, NROW = 128, 32
DA50 = [0x80, 0x8D, 0x9A, 0xA7] * 4          # CPU $DA50 16 项
DA60 = [0x1E]*4 + [0x20]*4 + [0x22]*4 + [0x24]*4   # CPU $DA60 16 项

CMAP = {(0, 0): (0x18, 0x18, 0x28), (1, 0): (0x2E, 0x4A, 0x24),
        (0, 1): (0x7A, 0x8B, 0x5A), (1, 1): (0xF0, 0xF0, 0xD8)}

class World:
    def __init__(self, rom_path, chr_path=None, legacy=False):
        raw = Path(rom_path).read_bytes()
        self.prg = raw[0x10:]
        if chr_path and Path(chr_path).exists():
            self.chr = Path(chr_path).read_bytes()
            self.chr_src = str(chr_path)
        else:
            # 兜底：PRG 0x37200 标题字库（已知与世界地图不符，仅为无采集帧时可用）
            self.chr = self.prg[0x37200:0x37200 + 0x2000]
            self.chr_src = "PRG 0x37200（标题字库兜底，非世界地图真值）"
        self.legacy = legacy
        self._blk = {}
        self._tbl = {}

    def grid_cell(self, d, f):
        off = GRID + d * 64 + f * 2
        return self.prg[off], self.prg[off + 1]

    def block(self, bank, index):
        """返回 (64 字节 tile 索引, 8 字节属性)。旧口径为 128 字节块（步长 64）。"""
        stride = 64 if self.legacy else 72
        key = (bank, index)
        v = self._blk.get(key)
        if v is None:
            p = bank * 0x2000 + stride * index
            if self.legacy:
                v = (self.prg[p:p + 64], self.prg[p + 64:p + 128])
            else:
                v = (self.prg[p:p + 64], self.prg[p + 64:p + 72])
            self._blk[key] = v
        return v

    def table(self, group, idx, main):
        key = (group, idx, main)
        v = self._tbl.get(key)
        if v is None:
            if self.legacy:
                cpu = DA50[group % 4] * 256 + idx * 4 + (0x300 if main else 0x000)
                bank = DA60[group % 4]
            else:
                cpu = DA50[group] * 256 + idx * 4 + (0x400 if main else 0x000)
                bank = DA60[group]
            p = bank * 0x2000 + (cpu - 0x8000)
            v = tuple(self.prg[p:p + 4])
            self._tbl[key] = v
        return v

    def unit_quads(self, d, f, uc, ur):
        """世界格 (d,f) 的单位 (列 uc, 行 ur) → 4 象限 CHR 号（TL,TR,BL,BR）。"""
        group = 0 if d < 80 else 7
        bi, tb = self.grid_cell(d, f)
        if tb == 0x36:
            ov = self.prg[0x32 * 0x2000 + 0x320:0x32 * 0x2000 + 0x320 + 0x100]
            if ov[bi]:
                tb = 0x38
        idxs, attrs = self.block(tb, bi)
        if self.legacy:
            t = idxs[ur * 8 + uc]
            ab = attrs[ur * 8 + uc]
            bit = (ab >> (ur & 3)) & 1
        else:
            t = idxs[8 * uc + ur]
            ab = attrs[uc]
            bit = (ab >> (7 - ur)) & 1
        return self.table(group, t, bit)

    def chr_tile(self, n):
        off = n * 16
        if off + 16 > len(self.chr):
            return b"\x00" * 16
        return self.chr[off:off + 16]

    def cell_image(self, d, f):
        """世界格 → 128×128 px（8×8 单位 × 16×16 px，每单位 4 个 8×8 CHR 象限）。"""
        from PIL import Image
        img = Image.new("RGB", (128, 128), (0, 0, 0))
        px = img.load()
        for uc in range(8):
            for ur in range(8):
                rec = self.unit_quads(d, f, uc, ur)
                for hx in range(2):
                    for hy in range(2):
                        t = rec[2 * hx + hy]      # 记录序 TL,TR,BL,BR
                        tile = self.chr_tile(t)
                        ox0 = uc * 16 + hx * 8
                        oy0 = ur * 16 + hy * 8
                        for y in range(8):
                            p0 = tile[y]
                            p1 = tile[8 + y]
                            for x in range(8):
                                bit = 7 - x
                                px[ox0 + x, oy0 + y] = CMAP[((p0 >> bit) & 1, (p1 >> bit) & 1)]
        return img

    def selftest(self):
        """客观接缝指标。两种判据必须分开看：

        结构指标：接缝两侧 CHR **号**相等 —— 只检验 tile 表选对了吗，与 CHR 内容无关。
        像素指标：接缝两侧 CHR **像素**相等 —— 检验 CHR 内容与 CHR 号→CHR-RAM 映射。
        """
        h_ok = h_tot = 0
        ph_ok = ph_tot = 0
        for d in range(NCOL - 1):
            for f in range(NROW):
                for ur in range(8):
                    a = self.unit_quads(d, f, 7, ur)
                    b = self.unit_quads(d + 1, f, 0, ur)
                    for ka, kb in ((1, 0), (3, 2)):
                        h_tot += 1
                        if a[ka] == b[kb]:
                            h_ok += 1
                        ph_tot += 1
                        if self.chr_tile(a[ka]) == self.chr_tile(b[kb]):
                            ph_ok += 1
        v_ok = v_tot = 0
        pv_ok = pv_tot = 0
        for d in range(NCOL):
            for f in range(NROW - 1):
                for uc in range(8):
                    a = self.unit_quads(d, f, uc, 7)
                    b = self.unit_quads(d, f + 1, uc, 0)
                    for ka, kb in ((2, 0), (3, 1)):
                        v_tot += 1
                        if a[ka] == b[kb]:
                            v_ok += 1
                        pv_tot += 1
                        if self.chr_tile(a[ka]) == self.chr_tile(b[kb]):
                            pv_ok += 1
        nums = []
        for d in range(0, NCOL, 4):
            for f in range(0, NROW, 2):
                for uc in range(8):
                    for ur in range(8):
                        nums.extend(self.unit_quads(d, f, uc, ur))
        print("[selftest] 口径=%s" % ("旧(×64/128B块/+0x300/行主序/属性按格)" if self.legacy else "新(×72/72B块/+0x400/列主序/属性按列)"))
        print("[selftest] CHR 源=%s" % self.chr_src)
        print("[selftest] [结构] 水平接缝 CHR号一致率 = %.4f (%d/%d)" % (h_ok / h_tot, h_ok, h_tot))
        print("[selftest] [结构] 垂直接缝 CHR号一致率 = %.4f (%d/%d)" % (v_ok / v_tot, v_ok, v_tot))
        print("[selftest] [结构] 合计 = %.4f" % ((h_ok + v_ok) / (h_tot + v_tot)))
        print("[selftest] [像素] 水平接缝像素一致率 = %.4f (%d/%d)" % (ph_ok / ph_tot, ph_ok, ph_tot))
        print("[selftest] [像素] 垂直接缝像素一致率 = %.4f (%d/%d)" % (pv_ok / pv_tot, pv_ok, pv_tot))
        print("[selftest] CHR 号域 = %d..%d，<=0xDF 比例 %.4f，种类 %d" % (min(nums), max(nums), sum(1 for v in nums if v <= 0xDF) / len(nums), len(set(nums))))

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rom", default=str(DEFAULT_ROM))
    ap.add_argument("--chr", default=str(DEFAULT_CHR), help="CHR-RAM 来源（采集帧 chr.bin）")
    ap.add_argument("--out", help="输出 PNG")
    ap.add_argument("--meta", default=None, help="输出每格 (block,bank) 元数据 JSON")
    ap.add_argument("--scale", type=int, default=4, help="每世界格边长像素（128=原始；4=1/32 缩略）")
    ap.add_argument("--crop", default=None, help="裁剪 D0,F0,W,H（世界格坐标）")
    ap.add_argument("--selftest", action="store_true", help="只跑客观指标")
    ap.add_argument("--legacy", action="store_true", help="旧口径（对照用）")
    args = ap.parse_args()
    w = World(args.rom, args.chr, legacy=args.legacy)
    if args.selftest and not args.out:
        w.selftest()
        return
    if not args.out:
        ap.error("需要 --out 或 --selftest")
    from PIL import Image
    if args.crop:
        d0, f0, wc, hc = [int(x) for x in args.crop.split(",")]
    else:
        d0, f0, wc, hc = 0, 0, NCOL, NROW
    canvas = Image.new("RGB", (wc * 128, hc * 128), (0, 0, 0))
    meta_cells = []
    for d in range(d0, d0 + wc):
        for f in range(f0, f0 + hc):
            bi, tb = w.grid_cell(d, f)
            meta_cells.append({"d": d, "f": f, "block": bi, "bank": tb})
            canvas.paste(w.cell_image(d, f), ((d - d0) * 128, (f - f0) * 128))
    if args.scale != 1:
        canvas = canvas.resize((canvas.width // args.scale, canvas.height // args.scale), Image.NEAREST)
    outp = Path(args.out)
    outp.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(outp)
    print("[world_map_render] %s %dx%d（世界格 %dx%d @ 1/%d）" % (outp, canvas.width, canvas.height, wc, hc, args.scale))
    if args.meta:
        mp = Path(args.meta)
        mp.parent.mkdir(parents=True, exist_ok=True)
        mp.write_text(json.dumps({
            "source": "ROM 世界网格直读（GRID=0x65000，128x32 格，每格 128x128 px；块步长 72 字节）",
            "chr_source": w.chr_src,
            "cols": NCOL, "rows": NROW, "cell_px": 128,
            "cells": meta_cells}, ensure_ascii=False, indent=1), encoding="utf-8")
        print("[world_map_render] -> %s（%d 格）" % (mp, len(meta_cells)))

if __name__ == "__main__":
    main()
