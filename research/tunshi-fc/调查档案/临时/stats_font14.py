# -*- coding: utf-8 -*-
import sys, glob, json
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

path = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(path,'rb').read()
PGSZ=0x2000
def pg(page, cpu): return 0x10 + page*PGSZ + (cpu-0x8000)
# page54 = $8000-$9FFF (lo ptr array @ $9E00), page55 = $A000-$BFFF (records)
lo = data[pg(54,0x9E00):pg(54,0x9E00)+256]
hi = data[pg(54,0x9F00):pg(54,0x9F00)+256]
ptrs = [lo[i]|hi[i]<<8 for i in range(256)]
print('=== 256 string-record pointers (page54/55 = file 0x6C010-0x7000F) ===')
print('first: %s' % ['%04X'%p for p in ptrs[:16]])
print('last : %s' % ['%04X'%p for p in ptrs[240:]])
recs = {}
for i,p in enumerate(ptrs):
    f = pg(55,p)
    out=[]
    j=f
    while data[j] != 0xFF and j < f+0x60:
        out.append(data[j]); j+=1
    recs[i]=out
# save
json.dump({str(k):v for k,v in recs.items()}, open('font_records.json','w'))
print()
print('=== records containing consecutive runs (>=5) ===')
for i,r in recs.items():
    runs=[]; s=0
    if len(r)<2: continue
    for k in range(1,len(r)+1):
        if k==len(r) or r[k]!=r[k-1]+1:
            if k-s>=5: runs.append((s,r[s:k]))
            s=k
    if runs:
        print(' rec[%3d] len=%2d : %s   runs=%s' % (i, len(r), ' '.join('%02X'%x for x in r),
              ['%s' % ' '.join('%02X'%x for x in rr) for _,rr in runs]))
