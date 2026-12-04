# 只读校验：从 CSV 回读 hex_bytes_sample，与 ROM 实际字节逐字节比对
import csv, glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=glob.glob(romcfg.resolve_rom('original'))[0]
data=open(ROM,'rb').read()
bad=0; n=0
with open('D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/located-tables.csv',newline='',encoding='utf-8') as f:
    for r in csv.DictReader(f):
        off=int(r['file_offset_dec']); hx=r['hex_bytes_sample'].split()
        act=['%02X'%b for b in data[off:off+len(hx)]]
        n+=1
        if act!=hx: bad+=1; print('MISMATCH',r['table_id'],hx,act)
print('located-tables.csv verified rows=%d mismatches=%d'%(n,bad))
bad=0;n=0
with open('D:/workspace/hermitix-game/research/tunshi-fc/数据表/数值/menu-strings-bank12.csv',newline='',encoding='utf-8') as f:
    for r in csv.DictReader(f):
        off=int(r['file_offset_dec']); hx=r['hex_bytes'].split()
        act=['%02X'%b for b in data[off:off+len(hx)]]
        n+=1
        if act!=hx: bad+=1; print('MISMATCH',r['record_index'])
print('menu-strings-bank12.csv verified rows=%d mismatches=%d'%(n,bad))
