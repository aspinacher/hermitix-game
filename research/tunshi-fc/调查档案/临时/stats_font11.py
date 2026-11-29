# -*- coding: utf-8 -*-
import sys, glob
sys.path.insert(0,'D:/workspace/hermitix-game/吞食复刻/工具链')
import romtool as R
path = glob.glob('D:/Desktop/*.nes')[0]
data = open(path,'rb').read()
prg = data[0x10:]
def f(a): return 0x10 + 39*0x4000 + (a-0xC000)
def d(start, end, label=''):
    print('=== %s  $%04X-$%04X ===' % (label, start, end))
    po = 39*0x4000 + (start-0xC000); a = start
    while a < end:
        dd = R.decode(prg, po, a)
        if dd is None:
            print('  $%04X f 0x%X: %02X ???' % (a, f(a), prg[po])); po+=1; a+=1; continue
        t = dd.get('target'); extra=''
        if t: extra = '  ; -> $%04X' % t
        print('  $%04X f 0x%X: %-16s %s%s' % (a, f(a), ' '.join('%02X'%b2 for b2 in dd['bytes']), R.fmt_insn(dd), extra))
        po += dd['length']; a += dd['length']
d(0xC000, 0xC0B0, 'C000 setup A')
print()
d(0xDF00, 0xDF90, 'DF00 setup B')
