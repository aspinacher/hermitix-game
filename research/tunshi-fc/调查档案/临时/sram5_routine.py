#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""sram5_routine.py — 调查 $5000-$5FFF "克隆 RAM" 内是否驻留字形上传例程的第二副本。

动机:
  记录码界面上传 prg 0x84320 / 0x84730 时, monkeypatch 记录的取指 PC 是 $533E,
  而标题期同一上传例程的取指 PC 是 $C63E(固定 bank)。
  nesemu.py:47 明确注释 "self.sram5 = bytearray(0x1000) # $5000-$5FFF 克隆 RAM(本 ROM 实证使用)",
  故 $533E 疑为该 RAM 中另一份例程副本。

方法(实例级 monkeypatch, 不改 nesemu.py / play.py, 参照 title_font_recordcode2.py):
  - nes.fetch / nes.read 分离取指与数据读
  - nes.write 记录所有写往 $5000-$5FFF 的 (frame, pc, addr, val)
  - nes.read 统计 $5000-$5FFF 的读
  - 跑到帧 130, 转储 sram5 $5300-$5400
  - 与固定 bank prg 0x9C63A($C63A) 起的例程字节比对
"""
import os, sys, collections

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
TOOLS = os.path.join(ROOT, '工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
sys.path.insert(0, TOOLS)
from nesemu import NES           # noqa: E402
from play import parse_script     # noqa: E402

FRAMES = int(sys.argv[1]) if len(sys.argv) > 1 else 135
SCRIPT = sys.argv[2] if len(sys.argv) > 2 else '60:8:5,120:8:5'

raw = open(ROM, 'rb').read()
prg = raw[0x10:]
OUT = []


def P(s=''):
    OUT.append(s)
    print(s)


nes = NES(raw, fixed_mode='A', trace=False)
ST = {'frame': 0, 'pc': 0, 'cur': [], 'last': [], 'in_fetch': False}
_read, _fetch, _ppu_write, _write, _step = (nes.read, nes.fetch, nes.ppu_write,
                                            nes.write, nes.step)
SR5W = []
SR5R = collections.Counter()
CHR = []


def ft():
    ST['in_fetch'] = True
    try:
        return _fetch()
    finally:
        ST['in_fetch'] = False


def rd(a):
    v = _read(a)
    if 0x5000 <= a < 0x6000:
        SR5R[a] += 1
    if a >= 0x8000 and not ST['in_fetch']:
        ST['cur'].append({'pc': ST['pc'], 'addr': a, 'val': v,
                          'poff': nes.prg_off(a), 'foff': nes.prg_off(a) + 0x10})
    return v


def pw(addr, val):
    r = addr & 7
    if r == 7:
        a = nes.ppu_addr & 0x3FFF
        if a < 0x2000:
            src = ST['last']
            CHR.append({'frame': ST['frame'], 'pc': ST['pc'], 'ppu': a, 'val': val & 0xFF,
                        'src_pc': src[0]['pc'] if src else None,
                        'src_addr': src[0]['addr'] if src else None,
                        'src_poff': src[0]['poff'] if src else None,
                        'src_foff': src[0]['foff'] if src else None,
                        'r6': nes.r[6], 'r7': nes.r[7]})
        ST['last'] = []
    return _ppu_write(addr, val)


def wr(addr, val):
    addr &= 0xFFFF
    if 0x5000 <= addr < 0x6000:
        SR5W.append((ST['frame'], nes.pc, addr, val & 0xFF))
    return _write(addr, val)


def sp():
    ST['pc'] = nes.pc
    ST['cur'] = []
    _step()
    ST['last'] = ST['cur']


nes.read = rd
nes.fetch = ft
nes.ppu_write = pw
nes.write = wr
nes.step = sp
nes.btn_script = parse_script(SCRIPT)


def on_frame(n):
    ST['frame'] = n.frame


nes.run_frames(FRAMES, on_frame=on_frame)

P('=== 运行参数 ===')
P('frames=%d script=%s halt=%s' % (FRAMES, SCRIPT, nes.halt_reason or '-'))
P('CHR写=%d  $5xxx写=%d  $5xxx读(唯一地址)=%d 总读=%d' % (
    len(CHR), len(SR5W), len(SR5R), sum(SR5R.values())))

P()
P('=== $5000-$5FFF 写入明细 ===')
if SR5W:
    for f, pc, a, v in SR5W[:24]:
        P('frame %3d  pc=%04X  wr %04X = %02X' % (f, pc, a, v))
    if len(SR5W) > 24:
        P('... 共 %d 条' % len(SR5W))
    cov = sorted(set(a for _, _, a, _ in SR5W))
    segs = []
    s = p = cov[0]
    for a in cov[1:]:
        if a == p + 1:
            p = a
        else:
            segs.append((s, p)); s = p = a
    segs.append((s, p))
    P('被写过的连续段: ' + ', '.join('$%04X-$%04X(%dB)' % (a, b, b - a + 1)
                                     for a, b in segs))
    pcs = collections.Counter(pc for _, pc, _, _ in SR5W)
    P('写入者 PC 分布(前8): ' + ', '.join('$%04X:%d' % (pc, n) for pc, n in pcs.most_common(8)))
else:
    P('(无 $5xxx 写)')

P()
P('=== $5000-$5FFF 读热点(Top12) ===')
for a, n in SR5R.most_common(12):
    P('$%04X : %d 次' % (a, n))

P()
P('=== sram5 当前内容 $5300-$5400 ===')
blk = bytes(nes.sram5[0x300:0x400])
for i in range(0, len(blk), 16):
    P('$5%03X: %s' % (0x300 + i, ' '.join('%02X' % b for b in blk[i:i + 16])))

P()
P('=== 固定 bank 例程 prg 0x9C63A 起 64B (prg_off($C63A)=0x9C63A) ===')
ref = bytes(prg[0x9C63A:0x9C63A + 64])
for i in range(0, 64, 16):
    P('+%02X: %s' % (i, ' '.join('%02X' % b for b in ref[i:i + 16])))

P()
P('=== sram5 中关键指令模式检索 ===')
sr5 = bytes(nes.sram5)
for pat, name in ((b'\x8d\x07\x20', '8D 07 20  STA $2007'),
                  (b'\xb1\x10', 'B1 10     LDA ($10),Y'),
                  (b'\xa2\x08', 'A2 08     LDX #$08'),
                  (b'\x8d\x07\x20\xc8\xca\xd0', 'STA $2007;INY;DEX;BNE'),
                  (b'\x51\x10', '51 10     EOR ($10),Y')):
    i = sr5.find(pat); hits = []
    while i >= 0 and len(hits) < 8:
        hits.append(0x5000 + i)
        i = sr5.find(pat, i + 1)
    P('%s -> %s' % (name, ' '.join('$%04X' % h for h in hits) if hits else '(无)'))

P()
P('=== sram5 $5330-$5360 与 prg $C63A 起逐字节比对 ===')
for off in range(0x330, 0x360, 16):
    a = sr5[off - 0x100:off - 0x100 + 16]
    b = ref[off - 0x33A:off - 0x33A + 16] if 0x33A <= off < 0x37A else b'\x00' * 16
    P('$%04X: %s   |  prg+%02X: %s' % (0x5000 + off - 0x100, ' '.join('%02X' % x for x in a),
                                       off - 0x33A, ' '.join('%02X' % x for x in b)))

P()
P('=== 本片断 CHR 写: 取指 PC(src_pc) 分布 ===')
c = collections.Counter(x['src_pc'] for x in CHR)
for pc, n in c.most_common(10):
    P('src_pc=%s : %d 次' % (('%04X' % pc) if isinstance(pc, int) else str(pc), n))
if CHR:
    P('帧范围 %d - %d' % (min(x['frame'] for x in CHR), max(x['frame'] for x in CHR)))
    P('ppu 范围 $%04X - $%04X' % (min(x['ppu'] for x in CHR), max(x['ppu'] for x in CHR)))
    late = [x for x in CHR if x['frame'] > 120]
    P('帧>120 的 CHR 写: %d 条' % len(late))
    for x in late[:6]:
        P('  f%d pc=%04X ppu=%04X val=%02X src_pc=%s src_addr=%s file=%s r6=%d r7=%d' % (
            x['frame'], x['pc'], x['ppu'], x['val'],
            ('%04X' % x['src_pc']) if x['src_pc'] else '-',
            ('%05X' % x['src_addr']) if x['src_addr'] else '-',
            x['src_foff'] if x['src_foff'] else '-', x['r6'], x['r7']))

open(os.path.join(HERE, 'sram5_routine.txt'), 'w', encoding='utf-8').write('\n'.join(OUT))
P()
P('[written] 调查档案/临时/sram5_routine.txt')