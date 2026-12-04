import pickle, collections, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
import glob
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM,'rb').read(); prg = data[0x10:]
cover = pickle.load(open('cover.pkl','rb'))
rows=[]
for b,d in cover.items():
    if b not in (20,28,29,30,11,17): continue
    for a,ins in sorted(d.items()):
        m=ins.get('mnemonic'); md=ins.get('mode'); tgt=ins.get('target')
        if md in ('abx','aby','izy') and isinstance(tgt,int) and 0x8000<=tgt<0xC000:
            rows.append((b,a,m,tgt))
c=collections.Counter((b,tgt) for b,a,m,tgt in rows)
print('bank  target   cpu      refs   file_off  bytes-at-target(16)')
for (b,tgt),n in c.most_common(45):
    f=0x10+b*0x4000+tgt-0x8000
    bs=' '.join('%02X'%x for x in prg[f:f+16])
    sites=[(bb,aa) for bb,aa,m,tt in rows if (bb,tt)==(b,tgt)][:3]
    print('b%02d  $%04X  cpu=$%04X  x%d  0x%05X  %s  sites=%s'%(b,tgt,tgt,n,f,bs,
        [(hex(bb),hex(aa)) for bb,aa in sites]))
