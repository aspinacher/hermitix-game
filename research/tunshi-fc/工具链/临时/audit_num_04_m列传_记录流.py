# -*- coding: utf-8 -*-
# audit_num_04: 名将列传 + 页36/37 记录流 + 初始阵容名字槽 + BanG1NIN& 定位
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM=romcfg.resolve_rom('original')
d=open(ROM,'rb').read()
# ---------- 字形号 -> 汉字 ----------
import csv
g={}
for r in csv.DictReader(open('../../数据表/角色/glyph-table.csv',encoding='utf-8-sig')):
    g[int(r['glyph_id_dec'])]=r
def hz(x):
    r=g.get(x)
    if not r: return '<g%02X>'%x
    s=r.get('hanzi_myread') or r.get('hanzi_worker') or r.get('hanzi_old_fontmap') or ''
    return s if s else '<g%02X>'%x
def dec(bs):
    return ''.join(hz(x) for x in bs)

# ---------- 5. 名将列传 ----------
print('=== 5. 名将列传：file 0x68E50 起 256 条 x 14B ===')
base=0x68E50
recs=[]
for i in range(256):
    b=d[base+i*14:base+(i+1)*14]
    recs.append(b)
zero=sum(1 for b in recs if all(x==0 for x in b))
print('全零条数:',zero)
for i in list(range(10))+[63,64,65]:
    b=recs[i]
    print('  rec%-3d @0x%X hex=%s  dec=%s  zero=%s'%(i,base+i*14,' '.join('%02X'%x for x in b),dec(b),all(x==0 for x in b)))
print('  高阶(FF/FE)出现次数统计: FF=%d FE=%d'%(sum(b.count(0xFF) for b in recs),sum(b.count(0xFE) for b in recs)))
print()
# ---------- 6. 页36/37 记录流 ----------
print('=== 6. 页0x37 记录流 file 0x6E0F0-0x6FD25 ===')
lo=d[0x6DE10:0x6DE10+256]; hi=d[0x6DF10:0x6DF10+256]
ptrs=[lo[i]|(hi[i]<<8) for i in range(256)]
print('指针表值域: $%04X-$%04X  唯一值 %d'%(min(ptrs),max(ptrs),len(set(ptrs))))
seg=d[0x6E0F0:0x6FD25]
# 按 FF 切
recs2=[]; cur=[]; start=0
for i,b in enumerate(seg):
    if b==0xFF:
        recs2.append((start,bytes(cur))); cur=[]
    else:
        if not cur: start=0x6E0F0+i
        cur.append(b)
print('按 $FF 切分条数:',len(recs2))
onstart=sum(1 for off,b in recs2 if 0x6E0F0+ (off-0x6E0F0) in [0x6E010+(p-0xA000) for p in ptrs])
# 更直接：判断每个 rec 起点是否有指针指向
starts=set(0x6E010+(p-0xA000) for p in ptrs)
hit=sum(1 for off,b in recs2 if off in starts)
print('落在指针表所指记录头的条数:',hit,'/',len(recs2))
import collections
pat=collections.Counter()
for off,b in recs2:
    if len(b)>=0x14:
        pat[' '.join('%02X'%x for x in b[0x0E:0x14])]+=1
print('6 字形槽模式 top20:')
for p,c in pat.most_common(20): print('  %3d  %s  -> %s'%(c,p,dec([int(x,16) for x in p.split()])))
print('  目标模式计数: 00-05=%d  24-29=%d  06-0B=%d  0C-11=%d  2A-2F=%d  A9 x6=%d'%(
  pat.get('00 01 02 03 04 05',0),pat.get('24 25 26 27 28 29',0),pat.get('06 07 08 09 0A 0B',0),
  pat.get('0C 0D 0E 0F 10 11',0),pat.get('2A 2B 2C 2D 2E 2F',0),pat.get('A9 A9 A9 A9 A9 A9',0)))
print()
# ---------- 7. BanG1NIN& ----------
print('=== 7. BanG1NIN& 定位 ===')
needle=bytes.fromhex('41E64542616E49314E494E26')
i=d.find(needle)
print('字节串',needle.hex(' ').upper(),'文件偏移:', hex(i) if i>=0 else 'NOT FOUND')
if i>=0:
    print('  上下文 -32..+32:')
    print('  ',' '.join('%02X'%x for x in d[i-32:i+32]))
    print('  ASCII:', ''.join(chr(x) if 32<=x<127 else '.' for x in d[i-32:i+32]))
    print('  PRG 偏移 = ', hex(i-0x10))
    # 该偏移所在 8KB 页
    print(' 所属 8KB 页(十进制):', (i-0x10)//0x2000, '页内偏移', hex((i-0x10)%0x2000))