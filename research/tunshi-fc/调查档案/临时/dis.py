import sys
sys.path.insert(0, r'D:/workspace/hermitix-game/吞食复刻/工具链')
import romtool as R
raw = open(r'D:/Desktop/吞食天地2 诸葛孔明传.nes','rb').read()
prg = raw[0x10:]
lo = int(sys.argv[1],16); hi = int(sys.argv[2],16)
o = 0x9C000 + (lo - 0xC000)
cpu = lo
while cpu < hi:
    d = R.decode(prg, o, cpu)
    if d is None:
        o += 1; cpu += 1
        continue
    t = ('$%04X' % d['target']) if d['target'] is not None else ''
    print('C:%04X file:0x%05X %-10s %-11s %s' % (cpu, o+0x10, R.fmt_insn(d), t, d['mode']))
    o += d['length']; cpu += d['length']
