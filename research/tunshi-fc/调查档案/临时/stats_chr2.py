import io
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
targets={b'\xd8\x60':'$60D8',b'\x2c\x61':'$612C',b'\x78\x60':'$6078',b'\x12\x60':'$6012',
         b'\xbe\x9c':'$9CBE',b'\xdc\x9c':'$9CDC',b'\xa5\x9c':'$9CA5',b'\xac\x9c':'$9CAC',
         b'\xd1\x9d':'$9D1A'}
for pat,name in targets.items():
    hits=[]
    i=0x10
    while True:
        k=raw.find(pat,i)
        if k<0: break
        hits.append(k); i=k+1
    print(name, 'hits:',[hex(h) for h in hits[:12]], 'count',len(hits))
    for h in hits[:4]:
        print('   f=%06X ctx: %s'%(h,' '.join('%02X'%x for x in raw[h-8:h+12])))
