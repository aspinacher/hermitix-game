#!/usr/bin/env python3
# 宫殿像素级 1:1 门禁：真值 city_chr.bin vs 现役 fcTile PNG（2bpp 图案逐像素）
import json, re, sys
from pathlib import Path
from PIL import Image
ROOT = Path('D:/WorkSpace/hermitix-game')
CHR = ROOT/'.workbuddy/tools/out/world_probe/city_chr.bin'
PAL = ROOT/'.workbuddy/tools/out/world_probe/city_pal.txt'
def verify(map_id='xuzhou_palace'):
    chrb = CHR.read_bytes()
    palraw = json.loads((ROOT/'rotk-myriad/data/assets/palette.json').read_text(encoding='utf-8'))['raw']
    nespal = [int(x,16) for x in PAL.read_text(encoding='utf-8-sig').split(',') if x.strip()]
    tiles = json.loads((ROOT/'rotk-myriad/data/assets/tiles.json').read_text(encoding='utf-8'))
    ch2t = {t['tile']: t for t in tiles if t.get('tileValue')}
    mapj = json.loads((ROOT/f'rotk-myriad/data/maps/{map_id}.json').read_text(encoding='utf-8'))
    def truth(tv):
        d = chrb[int(tv,16)*16:int(tv,16)*16+16]
        return [[((d[r]>>(7-c))&1)|(((d[r+8]>>(7-c))&1)<<1) for c in range(8)] for r in range(8)]
    def actual(t):
        p = ROOT/'rotk-myriad'/t['path']
        if not p.exists(): return None
        im = Image.open(p).convert('RGB'); px = im.load(); w,h = im.size
        g = int(t.get('palette',0))
        cols = [tuple(palraw[nespal[(g*4+i)%64]]) for i in range(4)]
        return [[(lambda rgb: cols.index(rgb) if rgb in cols else -1)(px[int((c+0.5)*w/8),int((r+0.5)*h/8)]) for c in range(8)] for r in range(8)]
    same = diff = 0; bad = []
    for y,row in enumerate(mapj['tiles']):
        for x,ch in enumerate(row):
            t = ch2t.get(ch)
            if not t: continue
            a, b = truth(t['tileValue']), actual(t)
            if b is None: continue
            d = sum(1 for r in range(8) for c in range(8) if a[r][c] != b[r][c])
            if d == 0: same += 1
            else: diff += 1; bad.append((y,x,ch,str(t['tileValue']),d))
    print(f'{map_id}: 2bpp 图案 same={same} diff={diff}')
    if bad: print('  差异样例=', bad[:10]); return 1
    return 0
if __name__ == '__main__':
    sys.exit(verify(sys.argv[1] if len(sys.argv)>1 else 'xuzhou_palace'))