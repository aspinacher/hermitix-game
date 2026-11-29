# -*- coding: utf-8 -*-
import sys, glob
sys.path.insert(0,'D:/workspace/hermitix-game/吞食复刻/工具链')
import romtool as R
path = glob.glob('D:/Desktop/*.nes')[0]
data = open(path,'rb').read()
prg = data[0x10:]
def d(start, end, label=''):
    print('=== %s  $%04X-$%04X ===' % (label, start, end))
    po = 39*0x4000 + (start-0xC000); a = start
    while a < end:
        dd = R.decode(prg, po, a)
        if dd is None:
            print('  $%04X: %02X ???' % (a, prg[po])); po+=1; a+=1; continue
        t = dd.get('target'); extra=''
        if t: extra = '  ; -> $%04X' % t
        print('  $%04X f 0x%X: %-16s %s%s' % (a, po+0x10, ' '.join('%02X'%b2 for b2 in dd['bytes']), R.fmt_insn(dd), extra))
        po += dd['length']; a += dd['length']
d(0xE4BF, 0xE580, 'E489 tail: glyph source pointer setup')
print()
d(0xC4B0, 0xC4E0, 'C4B0/C4CB pointer readers')
