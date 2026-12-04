import io, sys, collections
sys.path.insert(0,'工具链')
import romtool as R
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

p=romcfg.resolve_rom('original')
raw=io.open(p,'rb').read()
FIX=0x9C010
def foff(cpu): return FIX+(cpu-0xC000)
# disassemble from $C000 linearly, following branches/JSR targets (simple recursive)
start=0xC000
code={}
todo=[start]
end=0xC200
def dec(cpu):
    o=foff(cpu); prg=raw
    d=R.decode(prg,o,cpu)
    return d
# recursive traversal with instruction end awareness
seen=set(); res=[]
def walk(cpu,depth=0):
    if cpu in seen or cpu>=end or cpu<start: return
    seen.add(cpu)
    while True:
        d=dec(cpu)
        if d is None:
            print('%04X  ??'%cpu); return
        res.append(d)
        m=d['mnemonic']; nxt=cpu+d['length']
        if m in ('JMP','RTS','RTI','JMP_IND'):
            break
        if m=='JSR':
            if d.get('target'): walk(d['target'],depth+1)
            cpu=nxt; continue
        if m in ('BPL','BMI','BVC','BVS','BCC','BCS','BNE','BEQ'):
            if d.get('target'): walk(d['target'],depth+1)
            cpu=nxt; continue
        cpu=nxt
        if cpu>=end: break
walk(start)
for d in res[:300]:
    print('%04X  %-14s %s'%(d['op'], ' '.join('%02X'%b for b in d['bytes']), R.fmt_insn(d)))
print('---- total insn', len(res))
