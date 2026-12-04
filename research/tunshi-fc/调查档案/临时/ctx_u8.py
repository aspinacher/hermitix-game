import csv
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

rom = open(romcfg.resolve_rom('original'), "rb").read()
tbl = {}
with open(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv", encoding="utf-8") as f:
    for r in csv.DictReader(f):
        tbl[int(r["glyph_id_hex"], 16)] = (r["hanzi_myread"] or r["hanzi_worker"] or r["hanzi_old_fontmap"] or "?", r["confidence"])
def dec(b):
    h, c = tbl.get(b, ("?", "?"))
    return h if c in ("H", "M", "L") else f"<{b:02X}{c}>"
for gid in (0xDC, 0xE6, 0xEF):
    print(f"===== glyph {gid:02X} =====")
    hits = 0
    i = 0
    while True:
        i = rom.find(bytes([gid]), i)
        if i < 0: break
        ctx = rom[i-8:i+9]
        # 过滤：上下文中 >60% 是已知字形（排除代码/数据噪声）
        known = sum(1 for b in ctx if 1 <= b <= 0xFF and tbl.get(b, (None, "?"))[1] in ("H", "M", "L"))
        if known >= 9:
            print(f"  @{i:#x}: " + "".join(dec(b) for b in ctx))
            hits += 1
        i += 1
    print(f"  (hits={hits})")
