import csv, os, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

rom = open(romcfg.resolve_rom('original'), "rb").read()
tbl = {}
with open(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv", encoding="utf-8") as f:
    for r in csv.DictReader(f):
        tbl[int(r["glyph_id_hex"],16)] = (r["hanzi_myread"] or r["hanzi_worker"] or r["hanzi_old_fontmap"] or "", r["confidence"])

TEXT_BANKS = [14,17,21,22,23,24,25,26,27,28,29,31,33,34,37]
def in_text_bank(off):
    b = (off - 0x10) // 0x2000
    return b in TEXT_BANKS

targets = [int(x,16) for x in sys.argv[1:]]
for t in targets:
    print(f"===== glyph {t:02X} =====")
    i = 0
    shown = 0
    while shown < 12:
        i = rom.find(bytes([t]), i+1) if i else rom.find(bytes([t]))
        if i < 0: break
        if not in_text_bank(i): continue
        # 向左右扩展到 $FF/$FE 或非文本边界
        lo = i
        while lo > 0 and rom[lo-1] not in (0x00, 0xFF, 0xFE) and rom[lo-1] >= 0x01 and lo > i-40: lo -= 1
        hi = i
        while hi < len(rom)-1 and rom[hi] not in (0xFF, 0xFE) and rom[hi] >= 0x01 and hi < i+40: hi += 1
        run = rom[lo:hi]
        if len(run) < 6: continue
        # 邻字置信度
        nb = [tbl.get(b,("","?"))[1] for b in run if b != t]
        strong = sum(1 for c in nb if c in ("H","M"))
        if strong >= 2:
            dec = "".join((tbl.get(b,("?","?"))[0] or f"<{b:02X}>" if tbl.get(b,("","?"))[1] in ("H","M","L") else f"<{b:02X}{tbl.get(b,('?','?'))[1]}>") for b in run)
            print(f"  @{i:#x}: {dec}")
            shown += 1
