#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""cropshot.py — 跑到指定帧后, 把可见画面 4 倍放大并切四象限落盘, 供人眼读小字/logo"""
import argparse, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from nesemu import NES
import romcfg
import render
from play import parse_script

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--rom', default=None, help='ROM 键名(replica/original)或完整路径；缺省用 rom_config.json 默认')
    ap.add_argument('--frames', type=int, default=240)
    ap.add_argument('--script', default='')
    ap.add_argument('--out', required=True)
    ap.add_argument('--scale', type=int, default=4)
    args = ap.parse_args()

    args.rom = romcfg.resolve_rom(args.rom)
    raw = open(args.rom, 'rb').read()
    nes = NES(raw, fixed_mode='A', trace=False)
    nes.btn_script = parse_script(args.script)
    ok = nes.run_frames(args.frames)
    W, H, px = render.compose_screen(nes, scale=args.scale)
    print('run ok=%s frame=%d screen=%dx%d' % (ok, nes.frame, W, H))
    s = args.scale
    # 四象限 (每象限 = 16x15 tile 区)
    quads = {'q1_tl': (0, 0), 'q2_tr': (W // 2, 0), 'q3_bl': (0, H // 2), 'q4_br': (W // 2, H // 2)}
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    for name, (ox, oy) in quads.items():
        qw, qh = W // 2, H // 2
        crop = bytearray(qw * qh * 3)
        for y in range(qh):
            src = ((oy + y) * W + ox) * 3
            dst = y * qw * 3
            crop[dst:dst + qw * 3] = px[src:src + qw * 3]
        path = '%s_%s.png' % (args.out, name)
        render.write_png(path, qw, qh, bytes(crop))
        print('wrote', path, '%dx%d' % (qw, qh))
    W, H, px = render.chr_tilesheet(nes, scale=4)
    render.write_png(args.out + '_chr.png', W, H, px)
    print('wrote', args.out + '_chr.png', '%dx%d' % (W, H))

if __name__ == '__main__':
    main()