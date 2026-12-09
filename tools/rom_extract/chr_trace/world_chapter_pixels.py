#!/usr/bin/env python3
# W4 pixel-level map export: full 4-quadrant CHR numbers per unit (not just dominant).
# Source: world_map_render.unit_quads() (ROM static, CL-222 axis=rom).
# NOTE: quadrant numbers are tile-table CHR indices; NT tile-byte mapping is a SEPARATE unresolved layer.
import importlib.util, json, sys
from pathlib import Path
ROOT = Path('D:/WorkSpace/hermitix-game')
spec = importlib.util.spec_from_file_location('wmr', ROOT/'tools/rom_extract/world_map_render.py')
wmr = importlib.util.module_from_spec(spec); spec.loader.exec_module(wmr)
ROM = ROOT/'.rom-research/roms/吞食天地2 诸葛孔明传.nes'
world = wmr.World(str(ROM), axis='rom')
ROMDIR = ROOT/'rotk-myriad/data/rom'
mem = json.loads((ROMDIR/'map-event-map.json').read_text(encoding='utf-8'))
epts = json.loads((ROMDIR/'event-points.json').read_text(encoding='utf-8'))['events']
OUT = ROOT/'rotk-myriad/data/maps/pixel_candidates'
OUT.mkdir(parents=True, exist_ok=True)
def quads_for_cell(d, f):
    # 8x8 units per 128x128 world cell; each unit -> (TL,BL,TR,BR) CHR numbers
    return [[list(world.unit_quads(d, f, uc, ur)) for uc in range(8)] for ur in range(8)]
def main():
    map_id = int(sys.argv[1]) if len(sys.argv)>1 else 3
    m = next(x for x in mem['map_to_event'] if x['map_id']==map_id)
    ev = next(e for e in epts if e['event_idx']==m['event_idx'])
    pts = [p for p in ev['points'] if 0<=p['x']<wmr.NCOL and 0<=p['y']<wmr.NROW]
    cells = sorted(set((p['x'],p['y']) for p in pts))
    grid = {}
    for d,f in cells:
        grid['%d,%d'%(d,f)] = quads_for_cell(d,f)
    data = {
      'id': 'pixel-mapid%s'%map_id,
      'source': 'ROM static world grid via world_map_render.unit_quads (axis=rom)',
      'map_id': map_id, 'event_idx': m['event_idx'], 'tile_group': m['tile_group'],
      'unit_count': 8, 'quad_order': 'TL,BL,TR,BR',
      'levels': 'full 4-quadrant CHR indices per 8x8 unit',
      'note': 'quadrant numbers are tile-table CHR indices; NT tile-byte mapping unresolved (see docs/数据资料/NT写入链静态定案-20261210.md)',
      'cells': grid,
    }
    p = OUT/('pixel-mapid%s.json'%map_id)
    p.write_text(json.dumps(data, ensure_ascii=False), encoding='utf-8')
    total_q = sum(8*8*4 for _ in cells)
    print('exported %s: cells=%d quad_numbers=%d bytes=%d'%(p.name,len(cells),total_q,p.stat().st_size))
if __name__=='__main__': main()