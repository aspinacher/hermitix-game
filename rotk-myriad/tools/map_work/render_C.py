
# -*- coding: utf-8 -*-
import os, time
import numpy as np
from PIL import Image
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
W = os.path.join(ROOT, "tools", "map_work")
t0 = time.time()
prg = open(os.path.join(ROOT, "extracted", "prg.bin"), "rb").read()
GRID = 0x32 * 0x2000 + 0x1000
CHR_BASE = 0x37200
DA50 = [0x80, 0x8D, 0x9A, 0xA7]
DA60 = [0x1E, 0x20, 0x22, 0x24]

def tbase(g, alt):
    # disasm: alt bit set -> +0x300 ; else +0  (extractor had this inverted)
    return DA60[g % 4] * 0x2000 + (DA50[g % 4] - 0x80) * 0x100 + (0x300 if alt else 0)

_cc = {}
def chr_tile(t):
    p = _cc.get(t)
    if p is None:
        b = prg[CHR_BASE + t*16: CHR_BASE + t*16 + 16]
        lo = np.unpackbits(np.frombuffer(b[0:8], dtype=np.uint8)).reshape(8, 8)
        hi = np.unpackbits(np.frombuffer(b[8:16], dtype=np.uint8)).reshape(8, 8)
        p = (lo | (hi << 1)).astype(np.uint8)
        _cc[t] = p
    return p

def render(order, tag):
    _tc = {}
    def tile16(g, ti, alt):
        k = (g, ti, alt)
        p = _tc.get(k)
        if p is None:
            b = tbase(g, alt) + ti * 4
            rec = prg[b:b+4]
            pat = np.zeros((16, 16), dtype=np.uint8)
            pat[0:8, 0:8] = chr_tile(rec[0])    # TL
            pat[8:16, 0:8] = chr_tile(rec[1])   # BL
            pat[0:8, 8:16] = chr_tile(rec[2])   # TR
            pat[8:16, 8:16] = chr_tile(rec[3])  # BR
            _tc[k] = p = pat
        return p
    H, Wd = 4096, 16384
    idx = np.zeros((H, Wd), dtype=np.uint8)
    for col in range(128):
        for row in range(32):
            off = GRID + col*64 + row*2
            bi, tb = prg[off], prg[off+1]
            base = tb*0x2000 + bi*72
            blk = prg[base:base+72]
            g = 0 if col < 80 else 3   # g=7 ≡ slot7 -> (bank 0x24, sub 0x2700) = g%4==3
            y0 = row*128; x0 = col*128
            for ty in range(8):
                yy = y0 + ty*16
                for tx in range(8):
                    if order == "row":
                        ti = blk[ty*8 + tx]
                        a = ty; bcol = tx
                    else:
                        ti = blk[tx*8 + ty]
                        a = tx; bcol = ty
                    alt = (blk[64 + a] >> (7 - bcol)) & 1
                    idx[yy:yy+16, x0+tx*16:x0+tx*16+16] = tile16(g, ti, alt)
    vals = np.bincount(idx.ravel(), minlength=4)
    print("model %s shares: v0=%.1f%% v1=%.1f%% v2=%.1f%% v3=%.1f%%" % (tag, *(vals[i]/idx.size*100 for i in range(4))))
    im = Image.fromarray(idx, mode="P")
    PAL = [(78,124,251),(58,108,0),(143,223,0),(249,206,145)]
    pal = []
    for c in PAL: pal += list(c)
    pal += [0]*(768-len(pal))
    im.putpalette(pal)
    im.save(os.path.join(W, "world_map_render_C_%s.png" % tag))
    im.convert("RGB").resize((2048, 512), Image.BOX).save(os.path.join(W, "preview_C_%s.png" % tag))
    print("saved model C-%s elapsed %.1fs" % (tag, time.time()-t0))

render("row", "rowmajor")
render("col", "colmaj")
