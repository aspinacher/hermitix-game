# -*- coding: utf-8 -*-
"""跑测：抓 固定bank $C000-$C0FF 文本渲染器 的调用者 PC
用法: python hunt_text_caller.py [frames] [input_script]
输入脚本同 play.py 格式: frame:buttons[:hold]
"""
import sys, os, collections
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

from nesemu import NES, load_rom
ROM=romcfg.resolve_rom('original')
BTN={'A':1,'B':2,'SELECT':4,'START':8,'UP':16,'DOWN':32,'LEFT':64,'RIGHT':128}
def parse(s):
    out=[]
    for it in s.split(','):
        it=it.strip()
        if not it: continue
        f,_,rest=it.partition(':'); b,_,h=rest.partition(':')
        v=0
        for t in b.split('+'):
            t=t.strip().upper()
            if t in BTN: v|=BTN[t]
            elif t.isdigit(): v|=int(t)
        out.append((int(f),v,int(h) if h.strip() else 9999))
    return out
FRAMES=int(sys.argv[1]) if len(sys.argv)>1 else 3000
SCRIPT=sys.argv[2] if len(sys.argv)>2 else '150:8:6,300:8:6,600:8:6,900:1:6'
sched=parse(SCRIPT)
raw=open(ROM,'rb').read()
nes=NES(raw, fixed_mode='A', trace=False)
nes.btn_script=[(sf,sb,sh) for (sf,sb,sh) in sched]
nes.reset()
hot=__import__('collections').Counter()
hits=collections.Counter()
firstcall={}
frame_of_hit=collections.Counter()
pc_ring=[]
def snap():
    return list(pc_ring[-24:])
for f in range(FRAMES):
    nes.apply_input()
    target=nes.cycles+29780
    while nes.cycles<target:
        if nes.irq_line and not (nes.p & 0x04) and not nes.halt:
            nes.irq()
        if nes.halt: break
        pc0=nes.pc
        nes.step()
        if nes.halt: break
        nes.scanline_tick(pc0)
        pc_ring.append(pc0)
        hot['%04X'%pc0]+=1
        if len(pc_ring)>64: del pc_ring[0]
        if 0xC000<=pc0<=0xC0FF:
            hits['%04X'%pc0]+=1
            frame_of_hit['%04X'%pc0]=f
            if 'CALLER' not in firstcall:
                firstcall['CALLER']=(f,snap())
    if nes.halt: break
    nes.vblank=True
    if (nes.ctrl & 0x80) and not nes.halt: nes.nmi()
    nes.frame+=1
print('TOP PC:')
for k,v in hot.most_common(25): print('   $%s x%d'%(k,v))
print('PC range hist:', {r:sum(v for k,v in hot.items() if r[0]<=int(k,16)<=r[1]) for r in [(0x8000,0x9FFF),(0xA000,0xBFFF),(0xC000,0xCFFF),(0xD000,0xDFFF),(0xE000,0xFFFF)]})
print('frames run=%d halt=%s reason=%s'%(nes.frame,nes.halt,getattr(nes,'halt_reason','')))
print('text-renderer PC hits:',sum(hits.values()))
for k,v in hits.most_common(20): print('   $%s x%d (frame %d)'%(k,v,frame_of_hit[k]))
if 'CALLER' in firstcall:
    f,ring=firstcall['CALLER']
    print('first hit frame %d, preceding PCs:'%f)
    print('  '+' <- '.join('%04X'%p for p in ring[-16:]))
else:
    print('未抓到 $C000-$C0FF 执行；调整输入脚本再试')
# 顺带打点：PC 落在 $C5B2/$C5BB/$C5C4 的次数说明 mode4 上传活跃
