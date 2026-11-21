# -*- coding: utf-8 -*-
"""libretro 产物工具：raw framebuffer(XRGB8888) → PNG + RAM hex dump 速览"""
import sys, struct
from pathlib import Path
from PIL import Image

try:
    sys.stdout.reconfigure(encoding='utf-8')
except Exception:
    pass

if __name__ == '__main__':
    mode, src = sys.argv[1], sys.argv[2]
    data = Path(src).read_bytes()
    if mode == 'raw2png':
        import sys as _s
        bpp = int(_s.argv[3]) if len(_s.argv) > 3 else 2
        w = 256; h = 240
        im = Image.new('RGB', (w, h))
        px = im.load()
        for y in range(h):
            for x in range(w):
                if bpp == 2:
                    # 0RGB1555
                    o = (y * w + x) * 2
                    v = data[o] | (data[o+1] << 8)
                    r = ((v >> 10) & 31) * 8; g = ((v >> 5) & 31) * 8; b = (v & 31) * 8
                    px[x, y] = (r, g, b)
                else:
                    o = (y * w + x) * 4
                    px[x, y] = (data[o+2], data[o+1], data[o])
        out = Path(src).with_suffix('.png')
        im = im.resize((w * 3, h * 3), Image.NEAREST)
        im.save(out)
        print('saved', out)
    elif mode == 'ramview':
        w = int(sys.argv[3]) if len(sys.argv) > 3 else 32
        for base in range(0, min(len(data), 0x800), w):
            row = data[base:base+w]
            print('%04X: %s  %s' % (base, ' '.join('%02X' % b for b in row), ''.join(chr(b) if 32 <= b < 127 else '.' for b in row)))
