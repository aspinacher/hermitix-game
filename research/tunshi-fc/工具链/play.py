#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""play.py — 脚本化试玩驱动：跑帧 + 定时截图 + VRAM 写取证统计
用法:
  python play.py --frames 240 --script "60:8:10,120:8" --outdir 跑测/run1 --every 30
按钮位: A=1 B=2 SELECT=4 START=8 UP=16 DOWN=32 LEFT=64 RIGHT=128
script 条目: frame:buttons[:hold帧]，省略 hold=常按；同帧多键用 + 叠加(如 60:8+16)
产出: screen_*.png(可见画面合成) nt0/nt1_*.png(命名表) chr.png(瓦片表)
      oam.png(精灵) nt_final.csv(瓦片索引矩阵) stats.txt(写流量/PC 热点)
"""
import argparse, os, sys, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from nesemu import NES, load_rom
import romcfg

BTN = {'A':1,'B':2,'SELECT':4,'START':8,'UP':16,'DOWN':32,'LEFT':64,'RIGHT':128}

def parse_script(s):
    out = []
    if not s:
        return out
    for item in s.split(','):
        item = item.strip()
        if not item:
            continue
        f_part, _, rest = item.partition(':')
        b_part, _, h_part = rest.partition(':')
        frame = int(f_part)
        btns = 0
        for tok in b_part.split('+'):
            tok = tok.strip().upper()
            if tok in BTN:
                btns |= BTN[tok]
            elif tok.isdigit():
                btns |= int(tok)
        out.append((frame, btns, int(h_part) if h_part.strip() else 9999))
    return out

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--rom', default=None, help='ROM 键名(replica/original)或完整路径；缺省用 rom_config.json 默认')
    ap.add_argument('--frames', type=int, default=120)
    ap.add_argument('--script', default='')
    ap.add_argument('--outdir', required=True)
    ap.add_argument('--every', type=int, default=30, help='每 N 帧截图(0=仅末帧)')
    ap.add_argument('--scale', type=int, default=2)
    ap.add_argument('--fixed', default='A', choices=['A','B'])
    args = ap.parse_args()

    import render
    os.makedirs(args.outdir, exist_ok=True)
    args.rom = romcfg.resolve_rom(args.rom)
    raw = open(args.rom, 'rb').read()

    snaps = set()
    if args.every > 0:
        snaps = set(range(0, args.frames + 1, args.every))
    snaps.add(args.frames)
    snaps.add(0)

    # 逐帧快照 + 统计(一次跑完, on_frame 回调落盘)
    nes2 = NES(raw, fixed_mode=args.fixed, trace=True)
    nes2.btn_script = parse_script(args.script)
    def on_frame(n):
        if n.frame in snaps:
            w, h, px = render.compose_screen(n, scale=args.scale)
            render.write_png(os.path.join(args.outdir, 'screen_%04d.png' % n.frame), w, h, px)
            w, h, px = render.render_nt(n, 0, scale=args.scale)
            render.write_png(os.path.join(args.outdir, 'nt0_%04d.png' % n.frame), w, h, px)
            w, h, px = render.render_nt(n, 1, scale=args.scale)
            render.write_png(os.path.join(args.outdir, 'nt1_%04d.png' % n.frame), w, h, px)
            with open(os.path.join(args.outdir, 'nt0_%04d.csv' % n.frame), 'w') as fo:
                for ty in range(30):
                    fo.write(','.join('%02X' % n.vram[ty*32+tx] for tx in range(32)) + '\n')
            with open(os.path.join(args.outdir, 'ntA_%04d.csv' % n.frame), 'w') as fo:
                for ay in range(8):
                    fo.write(','.join('%02X' % n.vram[0x3C0+ay*8+ax] for ax in range(8)) + '\n')
    ok = nes2.run_frames(args.frames, on_frame=on_frame)

    w, h, px = render.chr_tilesheet(nes2, scale=2)
    render.write_png(os.path.join(args.outdir, 'chr.png'), w, h, px)
    w, h, px = render.oam_overlay(nes2, scale=2)
    render.write_png(os.path.join(args.outdir, 'oam.png'), w, h, px)

    # ---------- 统计 ----------
    lines = []
    lines.append('frames=%d halted=%s halt_reason=%s' % (args.frames, ok, nes2.halt_reason or '-'))
    lines.append('mirror_vertical=%s scroll=(%d,%d) ctrl=%02X mask=%02X' % (
        nes2.mirror_vertical, nes2.scroll_x, nes2.scroll_y, nes2.ctrl, nes2.mask))
    lines.append('NMI=%d IRQ=%d OAMDMA=%d' % (len(nes2.log_nmi), len(nes2.log_irq), len(nes2.log_oam)))
    # VRAM 写分类
    chr_w = [e for e in nes2.log_vram if e[2] < 0x2000]
    nt_w = [e for e in nes2.log_vram if 0x2000 <= e[2] < 0x3F00]
    pal_w = [e for e in nes2.log_vram if e[2] >= 0x3F00]
    lines.append('VRAM writes: CHR=%d NT=%d PAL=%d' % (len(chr_w), len(nt_w), len(pal_w)))
    # 按 PC 聚合 NT 写(地图绘制例程定位)
    pccnt = collections.Counter((e[1], e[2] >> 10) for e in nt_w)
    lines.append('NT writers (pc,ntpage) -> count:')
    for (pc, pg), c in pccnt.most_common(20):
        lines.append('  %04X nt%d: %d' % (pc, pg, c))
    # 按 PC 聚合 CHR 写(瓦片/字体上传例程)
    pccnt2 = collections.Counter(e[1] for e in chr_w)
    lines.append('CHR writers pc -> count:')
    for pc, c in pccnt2.most_common(20):
        lines.append('  %04X: %d' % (pc, c))
    # 写前 PRG 读环(数据源追踪): 对 NT 写, 统计 recent_reads 里的 $8000+ 读地址
    srccnt = collections.Counter()
    for e in nt_w:
        for (ra, rv, rpc) in e[4]:
            if ra >= 0x8000:
                srccnt[(rpc, rv)] += 1
    lines.append('NT write preceding PRG reads (reader_pc,val) -> count:')
    for (rpc, rv), c in srccnt.most_common(30):
        lines.append('  pc=%04X val=%02X: %d' % (rpc, rv, c))
    # 分页事件
    lines.append('bank events=%d' % len(nes2.log_bank))
    for e in nes2.log_bank[:40]:
        lines.append('  f%d pc=%04X %s' % (e[0], e[1], e[2:]))
    # PC 直方图(最后 20000 pc)
    hist = collections.Counter(nes2.log_pc)
    lines.append('top PCs overall:')
    for pc, c in hist.most_common(15):
        lines.append('  %04X: %d' % (pc, c))
    with open(os.path.join(args.outdir, 'stats.txt'), 'w', encoding='utf-8') as fo:
        fo.write('\n'.join(lines))
    print('\n'.join(lines[:14]))
    print('[ok] outdir =', args.outdir)

if __name__ == '__main__':
    main()