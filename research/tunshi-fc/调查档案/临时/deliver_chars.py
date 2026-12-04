# -*- coding: utf-8 -*-
import csv, io, collections
ROOT='D:/workspace/hermitix-game/research/tunshi-fc/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=open(ROM,'rb').read(); prg=raw[0x10:]
fm=list(csv.DictReader(io.open(ROOT+'数据表/数值/font-map.csv',encoding='utf-8-sig')))
HZ={int(r['tile号dec']):(r['推测汉字'],r['汉字证据']) for r in fm}
CTRL=set(range(0xB0,0xBB))
def dec(bs):
    return ''.join('⏐' if b==0xFF else ('<%02X>'%b if b in CTRL else HZ.get(b,('□','U'))[0]) for b in bs)

# ---- 名字池：f 0x6E0F0 - 0x6E2CB（页37 前段，25B/条，+$0E..+$13 = 6 字形号）----
pool=[]
f=0x6E0F0
while f<0x6E2CB:
    bs=prg[f:f+25]
    if bs[-1]!=0xFF: f+=25; continue
    pool.append((f,bs))
    f+=25
with io.open(ROOT+'数据表/角色/name-pool.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['pool_idx','prg_offset','cpu_ptr','glyph_hex_6','decoded_6','header_hex_14','tail_hex_4','evidence'])
    for i,(f,bs) in enumerate(pool):
        w.writerow([i,'0x%06X'%f,'$%04X'%(0xA000+(f-0x6E0F0)),
                    ' '.join('%02X'%b for b in bs[0x0E:0x14]),dec(bs[0x0E:0x14]),
                    ' '.join('%02X'%b for b in bs[0:0x0E]),
                    ' '.join('%02X'%b for b in bs[0x14:0x18]),
                    '页37 f 0x%06X 25B 记录（+$0E..+$13 6 字形号），FF 终止'%f])
print('name-pool rows',len(pool))

# ---- characters.csv ----
rows=[]
# 1) bank17 已定位 ROM 源块
blk=[('0','$9CBE','045CCE','$60D8',30,'08 24 2C 31 00 00 12 24 2C 31 00 00 12 24 2C 31 00 00 1C 24 2C 31 54 00 08 24 2C 31 62 00'),
     ('1','$9CDC','045CEC','$612C',30,'01 01 01 01 00 00 01 01 01 01 00 00 01 01 01 01 00 00 01 01 01 01 03 00 01 01 01 01 02 00'),
     ('2','$9CA5','045CB5','$6078',7,'06 FF FF FF FF FF FF'),
     ('3','$9CAC','045CBC','$6012',18,'02 01 00 02 0D 00 06 29 07 0E 0D 4B 01 14 0E 01 0A 01')]
for cid,cpu,fo,wram,ln,hx in blk:
    rows.append([cid,'LOCATED',wram,'30(拷贝循环 LDY #$1D)','UNRESOLVED','UNRESOLVED','UNRESOLVED',
        'UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED',
        'bank17 %s (cpu %s) 30B/段 ROM 默认值 → %s (bank17 $9A5D 拷载例程)'%(fo,cpu,wram),hx])
# 2) bank17 零散 WRAM 默认值写入点（O）
for wram,val,cpu in [('$608C','80','$9A4F-ish'),('$609A','01','$9A56-ish'),('$6010','—','' ),('$602B','—',''),
                     ('$602C','C8','' ),('$6072','0A','' ),('$60F0','4F','$9A4F'),('$6144','01','$9A54'),
                     ('$6207','—',''),('$62F1','—',''),('$6217','—',''),('$6213','—',''),('$6221','—',''),
                     ('$620C','—',''),('$6209','—',''),('$62F8','—',''),('$64C4','—',''),('$602C','C8','')]:
    rows.append(['-','WRAM_WRITE',wram,'—','—','—','—','—','—','—','—','—','—','—','—',
        'bank17 静态反汇编: STA %s（立即数 %s）'%(wram,val),''])
# 3) 40 槽假设（U）
for i in range(40):
    wram='$%04X'%(0x60D8+30*i)
    rows.append([str(i),'NOT_LOCATED',wram,'30(仅由 bank17 $9A5D 拷载步长推得)','UNRESOLVED','UNRESOLVED','UNRESOLVED',
        'UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED','UNRESOLVED',
        '假设: 40 槽 × 30B 起于 $60D8；ROM 默认表未定位; $0500 基址/步长0x40 的说法无 ROM 证据',''])
with io.open(ROOT+'数据表/角色/characters.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['idx','status','wram_base','stride','name_hanzi','hp_wram_off','mp_wram_off','atk_wram_off',
                'def_wram_off','int_wram_off','spd_wram_off','lv_wram_off','exp_wram_off','recruit_condition',
                'skill_list','evidence','record_hex'])
    for r in rows: w.writerow(r)
print('characters.csv rows',len(rows))

# ---- 角色/glyph-table.csv ----
rows=[]
for r in fm:
    gid=int(r['tile号dec']); f=0x1D810+gid*32
    rows.append([r['tile号_hex'] if 'tile号_hex' in r else r['tile号hex'],gid,'%02X'%gid,
        '14(页14 $9800)','$%04X'%(0x9800+gid*32 if gid*32<0x800 else 0x9800+gid*32),
        '0x%06X'%f,f,
        r['CHR目标'],'plane0 only(1bpp)',r['推测汉字'],r['汉字证据'],
        '字形数据 f 0x%06X 直读; 32B/字; 上传目标 %s'%(f,r['CHR目标'])])
with io.open(ROOT+'数据表/角色/glyph-table.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['glyph_id_hex','glyph_id_dec','glyph_id_hex2','bank','cpu_addr','prg_offset_hex','prg_offset_dec',
                'chr_target','plane','hanzi','confidence','note'])
    for r in rows: w.writerow(r)
print('glyph-table rows',len(rows))
# 反查表（前 300 高频字 —— 字体仅 256 个不同汉字，故最多 256 行）
seen={}
for r in fm:
    h=r['推测汉字']
    if h and h not in seen: seen[h]=int(r['tile号dec'])
with io.open(ROOT+'数据表/角色/hanzi-to-glyph.csv','w',encoding='utf-8',newline='') as fo:
    w=csv.writer(fo)
    w.writerow(['rank','hanzi','glyph_id_hex','glyph_id_dec','prg_offset_hex','confidence'])
    for k,(h,g) in enumerate(sorted(seen.items(), key=lambda x:x[1])):
        w.writerow([k+1,h,'%02X'%g,g,'0x%06X'%(0x1D810+g*32),
                    next(r['汉字证据'] for r in fm if int(r['tile号dec'])==g)])
print('hanzi-to-glyph rows',len(seen))
