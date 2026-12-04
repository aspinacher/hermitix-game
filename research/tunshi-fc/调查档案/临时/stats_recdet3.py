import glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=glob.glob(romcfg.resolve_rom('original'))[0]
data=open(ROM,'rb').read(); prg=data[0x10:]
NP=len(prg)
def ok(off,L):
    n=(NP-off)//L
    if n<20: return 0
    w=min(n,200)
    blk=prg[off:off+w*L]
    small=sum(1 for x in blk if x<100)
    if small < 0.70*w*L: return 0
    # 至少 1 列小值多变，且至少 1 列出现 u16 LE 落在 [100,99999]
    vary=0; stat=0
    for c in range(L):
        col=set(blk[c::L])
        if len(col)>=5: vary+=1
    if vary==0: return 0
    for c in range(L-1):
        vals=[blk[r*L+c]|(blk[r*L+c+1]<<8) for r in range(w)]
        if all(100<=v<=99999 for v in vals) and len(set(vals))>=5:
            stat+=1
    if stat==0: return 0
    return w
hits=[]
for L in (12,16,20):
    off=0
    while off+L*20<=NP:
        w=ok(off,L)
        if w:
            hits.append((L,w,off)); off+=w*L
        else: off+=1
hits.sort(key=lambda t:-t[1])
print('hits',len(hits))
for L,w,off in hits[:30]:
    print('L=%2d rows=%3d file=0x%05X bank%02d boff=0x%04X cpu=$%04X'%(L,w,off+0x10,off//0x4000,off%0x4000,0x8000+off%0x4000))
