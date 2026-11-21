# -*- coding: utf-8 -*-
"""ROM 地图阵列渲染器 v4（复刻机制 引擎B，2026-11-21）。

把 meta 阵列（rom_extract_v3.py meta_scan 候选，如 @026000）按宽 W 的 tile id
阵列渲染成 PNG：每字节=tile id，从指定图形段（bank:off，16B 对齐 2bpp tile 表）
取 tile，NES 2bpp 四灰阶着色。多源各渲染一张，供目验定性质（哪个图形段是
该阵列的 tile 表）。

用法: python rom_render_meta.py <rom.nes> --meta 0x26000 --width 16
      [--banks 14:0x2000,25:0x0000,00:0x3000,09:0x2000,31:0x0000] [--rows 636]
      [--out 绝对路径目录]
合规: 产物仅本地研究（.rom-research/，不入库）；结论回写 docs/01-总览/调研/ROM解析.md
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

PAL = [(255, 255, 255), (170, 170, 170), (85, 85, 85), (0, 0, 0)]  # NES 灰阶

def read_rom(p):
    data = Path(p).read_bytes()
    assert data[:4] == b'NES\x1a', 'not iNES'
    prg16 = data[4]
    off = 16 + (16 if data[6] & 0x04 else 0)
    return data[off:off + prg16 * 16384]

def parse_banks(s):
    out = []
    for tok in s.split(','):
        b, o = tok.split(':')
        out.append((int(b, 16) if b.lower().startswith('0x') else int(b), int(o, 0)))
    return out

def tile_pixels(tile16):
    px = []
    for y in range(8):
        lo, hi = tile16[y], tile16[y + 8]
        px.append([(lo >> (7 - x) & 1) | ((hi >> (7 - x) & 1) << 1) for x in range(8)])
    return px

def render(prg, meta_off, width, rows, bank, boff, out_dir):
    tbl_off = bank * 0x4000 + boff
    n_tiles = 0x100
    tiles = [tile_pixels(prg[tbl_off + i * 16: tbl_off + i * 16 + 16]) for i in range(n_tiles)]
    img = Image.new('P', (width * 8, rows * 8))
    img.putpalette([c for p in PAL for c in p] + [0] * (768 - 12))
    pix = img.load()
    for r in range(rows):
        for c in range(width):
            tid = prg[meta_off + r * width + c]
            t = tiles[tid]
            for y in range(8):
                for x in range(8):
                    pix[c * 8 + x, r * 8 + y] = t[y][x]
    for r in range(0, rows // 16 + 1):
        y = r * 16 * 8 - 1
        if 0 <= y < rows * 8:
            for x in range(width * 8):
                pix[x, y] = 1
    p = Path(out_dir) / ('meta_bank%02d_off%04X.png' % (bank, boff))
    img.save(p)
    return str(p)
def render_blocks(prg, meta_off, width, block_rows, bank, boff, out_dir, cols=8):
    """逐块切分渲染：每 block_rows 行一块（默认 6 行=96B），拼 contact sheet，块序号=物件 id。"""
    tbl_off = bank * 0x4000 + boff
    n_tiles = 0x100
    tiles = [tile_pixels(prg[tbl_off + i * 16: tbl_off + i * 16 + 16]) for i in range(n_tiles)]
    total_bytes = 10178
    block_bytes = width * block_rows
    n_blocks = (total_bytes + block_bytes - 1) // block_bytes
    cw, ch = width * 8, block_rows * 8
    gap = 2
    rows_n = (n_blocks + cols - 1) // cols
    img = Image.new('P', (cols * (cw + gap) + gap, rows_n * (ch + 14 + gap) + gap), 3)
    img.putpalette([c for p in PAL for c in p] + [0] * (768 - 12))
    dr = ImageDraw.Draw(img)
    pix = img.load()
    for b in range(n_blocks):
        bx = b % cols
        by = b // cols
        x0 = gap + bx * (cw + gap)
        y0 = gap + by * (ch + 14 + gap)
        for r in range(block_rows):
            for c in range(width):
                idx = meta_off + b * block_bytes + r * width + c
                tid = prg[idx] if idx < meta_off + total_bytes else 0
                t = tiles[tid]
                for y in range(8):
                    for x in range(8):
                        pix[x0 + c * 8 + x, y0 + r * 8 + y] = t[y][x]
        dr.text((x0 + 2, y0 + ch + 1), '#%02d' % b, fill=0)
    p = Path(out_dir) / ('blocks_bank%02d_off%04X.png' % (bank, boff))
    img.save(p)
    return str(p), n_blocks

def main():
    a = sys.argv[1:]
    rom_path = a[0]
    get = lambda k, d: a[a.index(k) + 1] if k in a else d
    meta_off = int(get('--meta', '0x26000'), 0)
    width = int(get('--width', '16'))
    rows = int(get('--rows', '636'))
    banks = parse_banks(get('--banks', '14:0x2000,25:0x0000,00:0x3000,09:0x2000,31:0x0000,12:0x0000'))
    out_dir = get('--out', '.')
    Path(out_dir).mkdir(parents=True, exist_ok=True)
    prg = read_rom(rom_path)
    assert meta_off % 16 == 0, 'meta off not 16B aligned'
    mode = get('--mode', 'full')
    if mode == 'blocks':
        block_rows = int(get('--block-rows', '6'))
        for bank, boff in banks:
            p, nb = render_blocks(prg, meta_off, width, block_rows, bank, boff, out_dir)
            print('rendered', p, '(%d blocks x %d rows, table bank%02d+%04X)' % (nb, block_rows, bank, boff))
        return
    for bank, boff in banks:
        assert (bank * 0x4000 + boff) % 16 == 0, 'tile table not 16B aligned'
        p = render(prg, meta_off, width, rows, bank, boff, out_dir)
        print('rendered', p, '(tile table bank%02d+%04X)' % (bank, boff))

if __name__ == '__main__':
    main()