# -*- coding: utf-8 -*-
# 固定 bank $C000-$FFFF 递归遍历反汇编 (worklist) -> 指令地图 + 引用表
import io,sys,json
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
FIX=0x9C010
def foff(cpu): return FIX+(cpu-0xC000)
VB=0xA000A
NMI=raw[VB]|(raw[VB+1]<<8); RESET=raw[VB+2]|(raw[VB+3]<<8); IRQ=raw[VB+4]|(raw[VB+5]<<8)
seeds=sorted(set([NMI,RESET,IRQ,0xC000,0xC004,0xC0C0]))
print('NMI=%04X RESET=%04X IRQ=%04X seeds=%s'%(NMI,RESET,IRQ,[hex(s) for s in seeds]))

insns={}
work=list(seeds)
while work:
    cpu=work.pop()
    if cpu in insns or not (0xC000<=cpu<=0xFFFF): continue
    d=R.decode(raw,foff(cpu),cpu)
    if d is None: continue
    insns[cpu]=d
    m=d['mnemonic']
    if m in ('RTS','RTI','JMP'): pass
    else: work.append(cpu+d['length'])
    t=d.get('target')
    if t is not None and 0xC000<=t<=0xFFFF:
        work.append(t)   # JSR/JMP/branch target
print('覆盖指令数:',len(insns))
order=sorted(insns)
print('覆盖范围: $%04X .. $%04X'%(order[0],order[-1]))
# 找空洞
holes=[]
prev=None
for c in order:
    if prev is not None and insns[prev]['mnemonic'] not in ('JMP',):
        if prev+insns[prev]['length']!=c:
            holes.append((prev+insns[prev]['length'],c))
    prev=c
print('空洞数:',len(holes),'总空洞字节:',sum(b-a for a,b in holes))
for h in holes[:30]: print('   hole %04X..%04X (%dB)'%(h[0],h[1],h[1]-h[0]))

refs={}
for c,d in insns.items():
    t=d.get('target')
    if t is not None and 0xC000<=t<=0xFFFF:
        refs.setdefault(t,[]).append((c,d['mnemonic']))
json.dump({str(k):v for k,v in refs.items()},io.open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/fixrefs.json','w'))
json.dump({str(c):[d['mnemonic'],d['length'],d.get('target'),list(d['bytes'])] for c,d in insns.items()},
          io.open(r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/临时/fixinsns.json','w'))

print()
print('===== 指令对齐的引用: 目标 $C000-$C1FF =====')
for t in sorted(refs):
    if 0xC000<=t<=0xC200 and refs[t]:
        print('$%04X  <-'%t, ', '.join('$%04X(%s)'%(c,m) for c,m in refs[t]))
print()
print('===== 高扇入固定 bank 例程 (>=8 引用) =====')
for t in sorted(refs,key=lambda k:-len(refs[k])):
    if len(refs[t])>=8:
        d=insns.get(t)
        print('$%04X  %-14s %s   <-%d'%(t,' '.join('%02X'%x for x in d['bytes']) if d else '?', R.fmt_insn(d) if d else '', len(refs[t])))