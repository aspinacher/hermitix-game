import glob, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM=glob.glob(romcfg.resolve_rom('original'))[0]
data=open(ROM,'rb').read(); prg=data[0x10:]
# bank12 文件区间
B12=(0x30010-0x10, 0x34010-0x10)
print('--- 全 PRG 搜索指向 bank12 的 u16 LE 指针 ($9888/$9890/$9880/$98A0/$98A8) ---')
for t in (0x9880,0x9888,0x9890,0x9898,0x98A0,0x98A8,0x98B0):
    pat=bytes([t&0xFF,t>>8])
    i=0
    while True:
        i=prg.find(pat,i)
        if i<0: break
        bank=i//0x4000
        if bank==12 and 0x18D8<=i%0x4000<=0x18E0: i+=1; continue
        print('  ptr $%04X @ prg 0x%05X bank%02d boff=0x%04X cpu=$%04X (file 0x%05X)'%(t,i,bank,i%0x4000,0x8000+i%0x4000,i+0x10))
        i+=1
print()
print('--- bank12 文件 0x30010-0x3400F 内有哪些 u16 LE 指针（-> 自身 $8000-$BFFF 或 bank 内） ---')
cnt=0
for f in range(B12[0],B12[1]-1):
    lo,hi=prg[f],prg[f+1]
    if hi==0x98 or hi==0x99 or hi==0x9A or hi==0x9B or hi==0x8A or hi==0x8B:
        v=lo|(hi<<8)
        if 0x8000<=v<0xC000:
            cnt+=1
            if cnt<=25: print('  $%04X @ prg 0x%05X (file 0x%05X)'%(v,f,f+0x10))
print('  total in-bank ptrs:',cnt)
