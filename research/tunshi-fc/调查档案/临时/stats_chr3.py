import io
raw=io.open(r'D:/Desktop/吞食天地2 诸葛孔明传.nes','rb').read()
BASE=0x10+17*0x4000
def f(cpu): return BASE+(cpu-0x8000)
for i in range(0x9CA0,0x9D60,16):
    off=f(i)
    print('cpu=%04X f=%06X %s'%(i,off,' '.join('%02X'%x for x in raw[off:off+16])))
print()
print('--- 30-byte records from $9CBE (WRAM $60D8 + 30n) ---')
for k in range(6):
    cpu=0x9CBE+30*k
    off=f(cpu)
    d=raw[off:off+30]
    print('slot%d cpu=%04X f=%06X %s'%(k,cpu,off,' '.join('%02X'%x for x in d)))
