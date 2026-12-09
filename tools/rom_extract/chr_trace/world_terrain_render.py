#!/usr/bin/env python3
# W4 dedicated terrain renderer: CHR-number -> PRG0x20080 source -> 4 quadrants -> attr palette -> 8x PNG
# Semantics are explicit: chr numbers are NES PPU tile indices (0..255), NOT tile-table row indices.
import json, sys
from pathlib import Path
from PIL import Image
ROOT = Path('D:/WorkSpace/hermitix-game')
prg = (ROOT/'.rom-research/roms/吞食天地2 诸葛孔明传.nes').read_bytes()[0x10:]
SRC = 0x20080
NES_PAL = [
 (84,84,84),(0,30,116),(8,16,144),(48,0,136),(68,0,100),(92,0,48),(84,4,0),(60,24,0),
 (32,42,0),(8,58,0),(0,64,0),(0,60,0),(0,50,60),(0,0,0),(0,0,0),(0,0,0),
 (152,150,152),(8,76,196),(48,50,236),(92,30,228),(136,20,176),(160,20,100),(152,34,32),(120,60,0),
 (84,90,0),(40,114,0),(8,124,0),(0,118,40),(0,102,120),(0,0,0),(0,0,0),(0,0,0),
 (236,238,236),(76,154,236),(120,124,236),(176,98,236),(228,84,236),(236,88,180),(236,106,100),(212,136,32),
 (160,170,0),(116,196,0),(76,208,32),(56,204,108),(56,180,204),(60,60,60),(0,0,0),(0,0,0),
]
pal = json.loads((ROOT/'rotk-myriad/data/assets/palette.json').read_text(encoding='utf-8'))['raw']
def chr_pixels(n):
    # n = PPU tile index. World terrain tiles 0x80..0xFF map to source SRC+(n-0x80)*16
    if n >= 0x80: off = SRC + (n-0x80)*16
    else: off = SRC + n*16
    d = prg[off:off+16]
    return [[((d[r]>>(7-c))&1)|(((d[r+8]>>(7-c))&1)<<1) for c in range(8)] for r in range(8)]
def selftest():
    t=chr_pixels(0x80)
    ink=sum(1 for r in range(8) for c in range(8) if t[r][c]>0)
    print('SELFTEST chr0x80 ink=',ink,'pattern=',''.join('X' if t[r][c] else '.' for r in range(8) for c in range(8))[:32])
    assert ink>0
def render(chrnum, palgroup, outp, scale=8):
    t=chr_pixels(chrnum)
    cols=[pal[palgroup*4+i] for i in range(4)]
    img=Image.new('RGB',(8*scale,8*scale))
    px=img.load()
    for r in range(8):
        for c in range(8):
            rgb=tuple(cols[t[r][c]])
            for dy in range(scale):
                for dx in range(scale): px[c*scale+dx,r*scale+dy]=rgb
    img.save(outp)
    print('render chr=%02X pal=%d -> %s %dx%d' % (chrnum,palgroup,outp,img.width,img.height))
if __name__=='__main__':
    selftest()
    outdir=ROOT/'.tmp/w14_dedicated'
    outdir.mkdir(exist_ok=True)
    for n in [0x80,0x82,0x88,0x50,0x03]:
        render(n,0,outdir/('chr%02X_g0.png'%n))