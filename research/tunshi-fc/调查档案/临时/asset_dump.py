#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_dump.py — 插桩 nesemu：记录每次 CHR/PAL $2007 写及其紧前 PRG 读的文件偏移(真源字节)。
用法:
  python asset_dump.py --frames 240 --script "" --outdir <dir> --label title
产出: <outdir>/chrram.bin, pal.hex, upload-<label>.txt (写流量+源区间分析), meta.txt
"""
import argparse, os, sys, struct
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import nesemu
from nesemu import NES, load_rom

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')

class Dumper(NES):
    def __init__(self, rombytes, fixed_mode='A'):
        super().__init__(rombytes, fixed_mode=fixed_mode, trace=False)  # trace off 省内存
        self.chr_writes = []   # (frame, dest_a, val, src_cpu, src_fileoff)
        self.pal_writes = []
        self._last_prg = None  # (cpu, fileoff, val)
    def read(self, addr):
        v = super().read(addr)
        addr &= 0xFFFF
        # 上传循环代码全在固定 bank $C000+；切换窗口 $8000-$BFFF 的读=真数据源
        if 0x8000 <= addr < 0xC000:
            try: fo = self.prg_off(addr) + 0x10
            except Exception: fo = -1
            self._last_prg = (addr, fo, v)
        return v
    def ppu_write(self, addr, val):
        a = self.ppu_addr & 0x3FFF
        if (addr & 7) == 7:
            if a < 0x2000:
                lp = self._last_prg or (-1, -1, -1)
                self.chr_writes.append((self.frame, a, val & 0xFF, lp[0], lp[1], lp[2], self.pc))
            elif a >= 0x3F00:
                self.pal_writes.append((self.frame, a & 0x1F, val & 0xFF, self.pc))
        super().ppu_write(addr, val)

def parse_script(s):
    out = []
    if s:
        for it in s.split(','):
            it = it.strip()
            if not it: continue
            f, _, rest = it.partition(':')
            b, _, h = rest.partition(':')
            out.append((int(f), int(b or 0), int(h) if h.strip() else 9999))
    return out

def analyze_runs(chr_writes):
    """把 CHR 写聚成连续 run: 按 (dest连续+源文件偏移连续+写PC连续) 分段。返回 (runs, mismatch_count)。"""
    runs = []
    mismatch = 0
    cur = None
    for (fr, da, val, scpu, sfo, sval, wpc) in chr_writes:
        if sval != -1 and sval != val:
            mismatch += 1
        if (cur is not None and da == cur['dest_end']+1 and sfo == cur['src_end']+1
                and wpc == cur['wpc']):
            cur['dest_end'] = da; cur['src_end'] = sfo; cur['n'] += 1
            cur['frames'] = (cur['frames'][0], fr)
        else:
            if cur: runs.append(cur)
            cur = {'dest0':da,'dest_end':da,'src0':sfo,'src_end':sfo,
                   'n':1,'frames':(fr,fr),'src_cpu0':scpu,'wpc':wpc}
    if cur: runs.append(cur)
    return runs, mismatch

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--frames', type=int, required=True)
    ap.add_argument('--script', default='')
    ap.add_argument('--outdir', required=True)
    ap.add_argument('--label', default='run')
    ap.add_argument('--fixed', default='A')
    args = ap.parse_args()
    os.makedirs(args.outdir, exist_ok=True)
    raw = open(ROM, 'rb').read()
    nes = Dumper(raw, fixed_mode=args.fixed)
    nes.btn_script = parse_script(args.script)
    ok = nes.run_frames(args.frames)

    # 落盘 chrram / pal
    with open(os.path.join(args.outdir, 'chrram.bin'), 'wb') as f:
        f.write(bytes(nes.chrram))
    with open(os.path.join(args.outdir, 'pal.hex'), 'w') as f:
        f.write(' '.join('%02X' % b for b in nes.pal))

    # 分析 CHR 上传
    runs, mismatch = analyze_runs(nes.chr_writes)
    with open(os.path.join(args.outdir, 'upload-%s.txt' % args.label), 'w') as f:
        f.write('label=%s frames=%d halted=%s reason=%s\n' % (args.label, args.frames, ok, nes.halt_reason or '-'))
        f.write('ctrl=%02X mask=%02X scroll=(%d,%d) mirror_v=%s\n' % (
            nes.ctrl, nes.mask, nes.scroll_x, nes.scroll_y, nes.mirror_vertical))
        f.write('total CHR writes=%d  PAL writes=%d  src-value mismatches=%d\n' % (
            len(nes.chr_writes), len(nes.pal_writes), mismatch))
        f.write('CHR contiguous runs (dest range / src ROM-file range / bytes / writer_pc):\n')
        for r in sorted(runs, key=lambda x: x['frames'][0]):
            f.write('  frames[%d..%d] dest 0x%04X-0x%04X  src file 0x%05X-0x%05X  bytes=%d  writer_pc=%04X (src_cpu0=%04X)\n' % (
                r['frames'][0], r['frames'][1], r['dest0'], r['dest_end'],
                r['src0'], r['src_end'], r['n'], r['wpc'], r['src_cpu0']))
        # 每 writer_pc 的去重写入值(验 plane1 填充常量/字表1bpp)
        wvals = {}
        for (fr, da, val, scpu, sfo, sval, wpc) in nes.chr_writes:
            wvals.setdefault(wpc, set()).add(val)
        f.write('\nwriter_pc -> distinct written bytes:\n')
        for wpc in sorted(wvals):
            s = sorted(wvals[wpc])
            showz = s if len(s) <= 12 else (s[:11] + ['...'])
            f.write('  pc=%04X: n_distinct=%d %s\n' % (wpc, len(s), showz))
        # PAL 写摘要
        f.write('\nPAL writes (idx 0..31 <- val):\n')
        if nes.pal_writes:
            by_frame = {}
            for (fr, idx, val, wpc) in nes.pal_writes:
                by_frame.setdefault((fr, wpc), []).append((idx, val))
            for (fr, wpc) in sorted(by_frame):
                f.write('  frame %d pc=%04X: %s\n' % (fr, wpc, ' '.join('n%02X=%02X' % (i,v) for i,v in by_frame[(fr,wpc)])))
        else:
            f.write('  (none)\n')
    with open(os.path.join(args.outdir, 'meta-%s.txt' % args.label), 'w') as f:
        f.write('pal=' + ' '.join('%02X'%b for b in nes.pal) + '\n')
    print('[ok] label=%s CHR_writes=%d runs=%d PAL_writes=%d -> %s' % (
        args.label, len(nes.chr_writes), len(runs), len(nes.pal_writes), args.outdir))

if __name__ == '__main__':
    main()