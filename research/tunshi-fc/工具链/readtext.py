#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""readtext.py — 文本解码器：跑到指定帧后, 从 NameTable 组装 16x16 汉字并放大成条带图
规律(实证): 每个 16x16 字符 = 4 个瓦片, NT 四角分别为
  [r][c]=T, [r][c+1]=T+2, [r+1][c]=T+1, [r+1][c+1]=T+3  (列主序)
用法:
  python readtext.py --frames 600 --script "90:8:5" --rows "10-11,12-13,16,18,20-21,23" \
      --out 调查档案/跑测/m600_text --scale 8
输出: *_r<start>.png 每条行对一个条带图(每行最多 12 字) + stdout 打印每个字的四角瓦片号
"""
import argparse, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from nesemu import NES
import romcfg
import render
from play import parse_script

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--rom', default=None, help='ROM 键名(replica/original)或完整路径；缺省用 rom_config.json 默认')
    ap.add_argument('--frames', type=int, required=True)
    ap.add_argument('--script', default='')
    ap.add_argument('--rows', default='all', help='行对列表: "10-11,20-21" 或 all')
    ap.add_argument('--out', required=True)
    ap.add_argument('--scale', type=int, default=8)
    ap.add_argument('--blank', type=int, default=0x0A)
    args = ap.parse_args()

    args.rom = romcfg.resolve_rom(args.rom)
    raw = open(args.rom, 'rb').read()
    nes = NES(raw, trace=False)
    nes.btn_script = parse_script(args.script)
    ok = nes.run_frames(args.frames)
    print('run ok=%s frame=%d' % (ok, nes.frame))

    if args.rows == 'all':
        pairs = [(r, r + 1) for r in range(0, 29, 2)]
    else:
        pairs = []
        for tok in args.rows.split(','):
            a, sep, b = tok.strip().partition('-')
            if b == '':
                pairs.append((int(a), int(a)))   # 单行 = 8x8 拉丁/数字字模
            else:
                pairs.append((int(a), int(b)))

    os.makedirs(os.path.dirname(args.out) or '.', exist_ok=True)
    S = args.scale
    for (r0, r1) in pairs:
        if r0 < 0 or r1 > 29:
            continue
        # 找非空列, 按连续段分组, 每段必须偶数宽(2 的倍数), 配对成字
        cols = [c for c in range(32) if nes.vram[r0*32+c] != args.blank or nes.vram[r1*32+c] != args.blank]
        groups = []
        for c in cols:
            if groups and c == groups[-1][-1] + 1:
                groups[-1].append(c)
            else:
                groups.append([c])
        chars = []  # (col, TL,TR,BL,BR) 16x16 四角, 或 (col, T,0,0,0) 8x8 单瓦片
        if r0 == r1:
            for c in cols:
                if nes.vram[r0*32+c] != args.blank:
                    chars.append((c, nes.vram[r0*32+c], 0, 0, 0))
        else:
            for g in groups:
                for i in range(0, len(g) - 1, 2):
                    c = g[i]
                    chars.append((c, nes.vram[r0*32+c], nes.vram[r0*32+c+1],
                                  nes.vram[r1*32+c], nes.vram[r1*32+c+1]))
        if not chars:
            continue
        # 每条最多 12 字, 横向排布
        per = 12
        for page in range(0, len(chars), per):
            batch = chars[page:page+per]
            W, H = len(batch) * 16 * S, 16 * S
            dst = bytearray(W * H * 3)
            for i, (c, tl, tr, bl, br) in enumerate(batch):
                if r0 == r1:
                    quads = [(tl, 0, 0)]
                else:
                    quads = [(tl, 0, 0), (bl, 0, 8), (tr, 8, 0), (br, 8, 8)]
                for (t, ox, oy) in quads:
                    tp = render.tile_pixels(nes.chrram, t)
                    for rr in range(8):
                        for cc in range(8):
                            ci = tp[rr][cc]
                            rgb = (0, 0, 0) if ci == 0 else (255, 255, 255)
                            for yy in range(S):
                                for xx in range(S):
                                    px = (i * 16 + ox + cc) * S + xx
                                    py = (oy + rr) * S + yy
                                    p = (py * W + px) * 3
                                    dst[p:p+3] = bytes(rgb)
            path = '%s_r%d-%d%s.png' % (args.out, r0, r1, ('_p%d' % (page//per)) if page else '')
            render.write_png(path, W, H, bytes(dst))
            print('  wrote %s  chars: %s' % (path, ' '.join(
                '%02X/%02X/%02X/%02X' % ch[1:] for ch in batch)))

if __name__ == '__main__':
    main()