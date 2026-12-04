# -*- coding: utf-8 -*-
# Deliverable: 数据表/文本/glyph-table.csv + 调查档案/跑测/glyph-table.png
import io,sys,csv,os
sys.path.insert(0,'工具链')
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM=romcfg.resolve_rom('original')
raw=io.open(ROM,'rb').read()
FONT=0x1D810            # bank14 CPU $9800 (page 0x0E)
assert raw[FONT:FONT+32][0:2]!=b'\x00\x00' or True
def glyph_bytes(g):
    return raw[FONT+g*32:FONT+g*32+32]
def glyph_rows(g):
    b=glyph_bytes(g)
    TL,BL,TR,BR=b[0:8],b[8:16],b[16:24],b[24:32]
    rows=[]
    for r in range(16):
        l=(TL if r<8 else BL)[r%8]; rt=(TR if r<8 else BR)[r%8]
        rows.append(''.join('#' if (l>>c)&1 else '.' for c in range(7,-1,-1))+
                    ''.join('#' if (rt>>c)&1 else '.' for c in range(7,-1,-1)))
    return rows
# 1) CSV
os.makedirs('数据表/文本',exist_ok=True)
with io.open('数据表/文本/glyph-table.csv','w',encoding='utf-8',newline='') as f:
    w=csv.writer(f)
    w.writerow(['glyph_id','file_offset','hex_32b','ascii_art_16x16','nonblank_rows','is_empty'])
    empty=0
    for g in range(256):
        b=glyph_bytes(g)
        rows=glyph_rows(g)
        nb=sum(1 for r in rows if '#' in r)
        if nb==0: empty+=1
        w.writerow([g,'%06X'%(FONT+g*32),' '.join('%02X'%x for x in b),
                    '|'.join(rows), nb, 'Y' if nb==0 else 'N'])
print('glyph-table.csv written; empty glyphs =',empty)
# also ascii dump for human reading
with io.open('调查档案/临时/glyph-ascii-all.txt','w',encoding='utf-8') as f:
    for s in range(0,256,4):
        ids=list(range(s,s+4)); grids=[glyph_rows(g) for g in ids]
        f.write(' | '.join('g%02X'%g for g in ids)+'\n')
        for r in range(16):
            f.write(' | '.join(grids[i][r] for i in range(len(ids)))+'\n')
        f.write('\n')
# 2) PNG 16x16 board
RED=(0xC0,0x20,0x20); DARK=(0x10,0x10,0x10); BG=(0xFF,0xFF,0xFF)
COLS,ROWS=16,16; SC=2; CELL=16*SC+2
W=COLS*CELL; H=ROWS*CELL
rgb=bytearray(BG*0)*0+b'\xff\xff\xff'*(W*H)
def setpx(x,y,c):
    if 0<=x<W and 0<=y<H:
        i=(y*W+x)*3; rgb[i:i+3]=bytes(c)
for g in range(256):
    gx,gy=g%COLS,g//COLS
    rows=glyph_rows(g)
    ox,oy=gx*CELL,gy*CELL
    for r in range(16):
        for c in range(16):
            if rows[r][c]=='#':
                for dy in range(SC):
                    for dx in range(SC):
                        setpx(ox+c*SC+dx,oy+r*SC+dy,RED)
            # dark border per cell
    # frame
    for c in range(16*SC):
        setpx(ox+c,oy+16*SC,(0x60,0x60,0x60)); setpx(ox+c,oy-1,(0x60,0x60,0x60))
sys.path.insert(0,'工具链')
import render
render.write_png('调查档案/跑测/glyph-table.png',W,H,bytes(rgb))
print('glyph-table.png',W,'x',H,os.path.getsize('调查档案/跑测/glyph-table.png'))
