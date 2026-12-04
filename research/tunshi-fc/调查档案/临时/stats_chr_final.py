# -*- coding: utf-8 -*-
# Deliverable: 数据表/角色/characters.csv + growth-notes.md
import io,csv
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

raw=io.open(romcfg.resolve_rom('original'),'rb').read()
BASE=0x10+17*0x4000
def f(cpu): return BASE+(cpu-0x8000)
SRCS=[(0x9CBE,0x60D8,30),(0x9CDC,0x612C,30),(0x9CA5,0x6078,7),(0x9CAC,0x6012,18)]
rows=[]
for k,(cpu,wram,n) in enumerate(SRCS):
    off=f(cpu); d=raw[off:off+n]
    rows.append(dict(char_id=k, source_cpu='%04X'%cpu, source_bank=17,
        source_file_offset='%06X'%off, copy_target_wram='%04X'%wram, record_bytes=n,
        record_hex=' '.join('%02X'%x for x in d), status='LOCATED',
        evidence='bank17 f%06X = cpu $%04X; copy loop bank17 $9A5D (LDY #$%02X / LDA $%04X,Y / STA $%04X,Y)'%(off,cpu,n-1,cpu,wram)))
# WRAM slot map (40 slots x 30B starting $60D8)
for i in range(40):
    w=0x60D8+30*i
    if i<2: continue
    rows.append(dict(char_id=i, source_cpu='', source_bank='', source_file_offset='',
        copy_target_wram='%04X'%w, record_bytes=30, record_hex='', status='NOT_LOCATED',
        evidence='WRAM slot %d of 40 (stride 30 from bank17 $9A5D code); static ROM default not found'))
rows.sort(key=lambda r:(r['status']!='LOCATED', r['char_id']))
with io.open('数据表/角色/characters.csv','w',encoding='utf-8',newline='') as fp:
    w=csv.DictWriter(fp,fieldnames=['char_id','source_cpu','source_bank','source_file_offset','copy_target_wram','record_bytes','record_hex','status','evidence'])
    w.writeheader(); w.writerows(rows)
print('characters.csv rows =',len(rows))
print('LOCATED',sum(1 for r in rows if r['status']=='LOCATED'))
