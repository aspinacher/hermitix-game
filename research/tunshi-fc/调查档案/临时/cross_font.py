import csv, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from png_glyph import glyph16b, CORRECT, MSB
rom = open(r"D:/Desktop/吞食天地2 诸葛孔明传.nes", "rb").read()
FA, FB = 0x1D820, 0x84210

# fontB 身份表
bmap = {}
with open(r"D:/workspace/hermitix-game/吞食复刻/数据表/角色/fontB-identity.csv", encoding="utf-8") as f:
    for r in csv.DictReader(f):
        gid = int(r["fontB_id_hex"], 16)
        h = r["hanzi_final"] if r["hanzi_final"] not in ("无","") else (r["inferred_hanzi"] if r["inferred_hanzi"] not in ("无","") else r["visual_hanzi"])
        bmap[gid] = (h, r["evidence_level"])

def bm32(off):
    return glyph16b(rom[off:off+32], CORRECT, MSB)
def sim(a, b):
    inter = sum(1 for ra, rb in zip(a, b) for x, y in zip(ra, rb) if x and y)
    union = sum(1 for ra, rb in zip(a, b) for x, y in zip(ra, rb) if x or y)
    return inter / union if union else 0.0

for gid in (0xDC, 0xE6, 0xEF):
    m = bm32(FA + gid * 32)
    scores = []
    for n in range(160):
        k = bm32(FB + n * 0x20)
        s = sim(m, k)
        h, lv = bmap.get(n, ("?", "?"))
        scores.append((s, n, h, lv))
    scores.sort(reverse=True)
    print(f"=== 主字库 {gid:02X} vs 页66 字库B top6 ===")
    for s, n, h, lv in scores[:6]:
        print(f"  {s:.3f}  fontB {n:02X} = {h} ({lv})")
