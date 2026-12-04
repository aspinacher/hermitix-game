# -*- coding: utf-8 -*-
# 跑测: 捕获 $5000-$5FFF 克隆RAM 的加载过程与最终内容, 反汇编 RAM 驻留解释器
import io,sys
sys.path.insert(0,'工具链')
import romtool as R
import nesemu
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=io.open(ROM,'rb').read()
nes=nesemu.NES(bytearray(raw),fixed_mode='A',trace=False)
nes.reset()

writes=[]          # (frame,pc,addr,val)
orig_write=nes.write
def hook(addr,val):
    if 0x5000<=addr<0x6000 and not (0x5000<=addr<0x6000 and len(writes)==0 and False):
        pass
    if 0x5000<=addr<0x6000:
        writes.append((nes.frame,nes.pc,addr,val&0xFF))
    return orig_write(addr,val)
nes.write=hook

FRAMES=180
try:
    nes.run_frames(FRAMES)
except Exception as e:
    print('run stopped:',e)

print('=== $5000-$5FFF 写次数: %d (frame 0..%d) ==='%(len(writes),nes.frame))
# 按写者PC聚合
from collections import Counter,defaultdict
pcs=Counter(w[1] for w in writes)
print('写者PC top20:')
for pc,n in pcs.most_common(20): print('   $%04X  %d 次'%(pc,n))
# 被写地址范围
addrset=sorted(set(w[2] for w in writes))
print('被写地址 span: $%04X .. $%04X  (唯一 %d 个)'%(addrset[0],addrset[-1],len(addrset)))
print('前 30 条写:')
for w in writes[:30]: print('   f%-4d pc=$%04X -> $%04X = $%02X'%w)
print('后 10 条写:')
for w in writes[-10:]: print('   f%-4d pc=$%04X -> $%04X = $%02X'%w)

sram=bytes(nes.sram5)
nonzero=sum(1 for b in sram if b)
print()
print('=== 最终 RAM $5000-$5FFF: 非零字节 %d / 4096 ==='%nonzero)
io.open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/sram5.bin','wb').write(sram)

# 与 ROM 各页比对, 找拷贝源
best=[]
for p in range(0,120):
    fo=0x10+p*0x2000
    seg=raw[fo:fo+0x1000]
    if len(seg)<0x1000: continue
    m=sum(1 for i in range(0x1000) if seg[i]==sram[i])
    if m>=0x200: best.append((m,p))
best.sort(reverse=True)
print('最佳匹配页(>=512/4096 字节相同):')
for m,p in best[:8]: print('   page %d (f0x%06X): %d/4096'%(p,0x10+p*0x2000,m))
if not best: print('   无')