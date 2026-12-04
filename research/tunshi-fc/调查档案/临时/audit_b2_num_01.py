# -*- coding: utf-8 -*-
"""B2 数值表重校 ROM 取证（只读）：#70 阶段B2「一周目核按正本逐件重校」数值表组
复现既有锚点 + 补测 N-01 兵法表结构（双切法），结果写 stdout 供报告引用。
口径：file = 0x10 + 8KB页号*0x2000 + (cpu-$8000)；bank 号一律注明是 8KB 页号还是 16KB bank。
"""
import csv, sys
from pathlib import Path

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = Path(romcfg.resolve_rom('original'))
data = ROM.read_bytes()
PRG = 0x10

def page_off(pg, cpu):  # 8KB 页
    return PRG + pg * 0x2000 + (cpu - 0x8000)

def bank16_off(b, cpu):  # 16KB bank
    return PRG + b * 0x4000 + (cpu - 0x8000)

def hx(b):
    return " ".join(f"{x:02X}" for x in b)

# ---------- glyph 映射（译码优先级 hanzi_worker > hanzi_myread > hanzi_old_fontmap） ----------
GLYPH = {}
gt = Path(r"D:/workspace/hermitix-game/research/tunshi-fc/数据表/角色/glyph-table.csv")
with gt.open(encoding="utf-8") as f:
    for r in csv.DictReader(f):
        gid = int(r["glyph_id_dec"])
        hanzi = (r["hanzi_worker"] or r["hanzi_myread"] or r["hanzi_old_fontmap"] or "").strip()
        GLYPH[gid] = (hanzi if hanzi else None, r["confidence"], r["note"][:14])

def dec(seq):
    out = []
    for b in seq:
        h, conf, note = GLYPH.get(b, ("?", "?", ""))
        out.append(h if h else f"<g{b:02X}>")
    return "".join(out)

print("=" * 78)
print("§0 ROM 身份")
print(f"size={len(data)} sha_head={data[:4].hex()} PRG={len(data)-0x10}B = {(len(data)-0x10)//0x4000}x16KB")

# ---------- §1 六组合法码 bank0x22(页34) $9D2A file 0x45D3A ----------
off = page_off(0x22, 0x9D2A)
seg = data[off:off + 24]
expect = ["14 42 46 0A", "1A 13 3C 10", "88 98 AA BD",
          "4D 9E AA A9", "50 8D 40 65", "EE 80 65 A9"]
got = [hx(seg[i*4:i*4+4]) for i in range(6)]
print("=" * 78)
print("§1 六组合法码 页0x22(34) $9D2A -> file 0x%X  MATCH=%s" % (off, got == expect))
if got != expect:
    print("  expect:", expect, "\n  got   :", got)

# ---------- §2 四段默认数据 bank34 $9CA5-$9CFA（实测序 7B/18B/30B/30B = 85B） ----------
base = page_off(0x22, 0x9CA5)
seg85 = data[base:base + 85]
D11 = ("06 FF FF FF FF FF FF",
       "02 01 00 02 0D 00 06 29 07 0E 0D 4B 01 14 0E 01 0A 01",
       "08 24 2C 31 00 00 12 24 2C 31 00 00 12 24 2C 31 00 00 1C 24 2C 31 54 00 08 24 2C 31 62 00",
       "01 01 01 01 00 00 01 01 01 01 00 00 01 01 01 01 00 00 01 01 01 01 03 00 01 01 01 01 02 00")
sizes = [len(d.split()) for d in D11]
print("=" * 78)
print("§2 四段默认数据 页0x22(34) $9CA5 file 0x%X 起 85B 与 D-11 §3 声明逐段比对" % base)
cur = 0
for i, d in enumerate(D11):
    want = bytes(int(x, 16) for x in d.split())
    got = seg85[cur:cur + len(want)]
    print(f"  段{i+1}({len(want)}B @+{cur}) MATCH={got == want}")
    if got != want:
        print("    want:", d, "\n    got :", hx(got))
    cur += len(want)
print(f"  合计 {cur}B == 85B: {cur == 85}")
# 30B 段按 6B+2B 模式切片看语义（字形号+尾巴）
s3 = seg85[25:55]; s4 = seg85[55:85]
def split6(b):
    return [b[i:i+6] for i in range(0, len(b), 6)]
print("  30B#1 按 8B 行:", [hx(x) for x in split6(s3)][:3], "...")
print("  30B#1 字形槽列(每行+0..5):", " ".join(dec(b[:1]) + "/" + dec(b[1:2]) + " " + "".join(f"{x:02X} " for x in b[2:]) for b in split6(s3)))
print("  30B#2 按 6B 行字形+2B尾:", [(dec(b[:6]), hx(b[6:])) for b in split6(s4)])

# ---------- §3 兵法表 8KB 页 0x17(十进制23) $9BA2 起 400B ----------
b0 = page_off(0x17, 0x9BA2)
tbl = data[b0:b0 + 400]
print("=" * 78)
print("§3 兵法表 页0x17(23) $9BA2 file 0x%X 起 400B dump（N-01 补测）" % b0)
print("  头 64B:", hx(tbl[:64]))
def selfalign(tbl, stride, fieldoff, fieldlen, thresh=0x60):
    """字段列在 stride 网格上的『可打印值域/低字节』自对齐：取每列 min==0 或 max<thresh 的比例"""
    n = len(tbl) // stride
    cols = []
    good = 0
    for c in range(fieldlen):
        vals = [tbl[r * stride + fieldoff + c] for r in range(n)]
        if max(vals) < thresh:
            good += 1
        cols.append(min(vals) if max(vals) >= thresh else max(vals))
    return n, good, cols
for stride in (17, 20):
    n, good, cols = selfalign(tbl, stride, 0, 8)
    print(f"  stride={stride}: 条数={n} 首8B全列<0x60 的条占比按行计 "
          f"rowsSmall={sum(1 for r in range(n) if all(tbl[r*stride+c] < 0x60 for c in range(8)))}/{n}")
    print(f"    首字段(ID?) 每行 8B: ", end="")
    print(" | ".join(hx(tbl[r*stride:r*stride+8]) for r in range(min(4, n))))
print("  -- stride17 每条的 ID(1B)+name(8B):")
for r in range(400 // 17):
    rec = tbl[r*17:(r+1)*17]
    print(f"   r{r:02d} ID={rec[0]:3d}(0x{rec[0]:02X}) name8={hx(rec[1:9])} -> {dec(rec[1:9])}  rest={hx(rec[9:])}")
print("  -- stride20 每条的 ID(1B)+name(8B):")
for r in range(400 // 20):
    rec = tbl[r*20:(r+1)*20]
    print(f"   r{r:02d} ID={rec[0]:3d}(0x{rec[0]:02X}) name8={hx(rec[1:9])} -> {dec(rec[1:9])}  rest={hx(rec[9:20])}")
# 兵法名关键字检索：字形号流含 0x0B(計) 的三连模式
hits = []
for r in range(len(tbl) - 3):
    if tbl[r+2] == 0x0B and tbl[r] < 0x60 and tbl[r+1] < 0x60:
        hits.append((r, hx(tbl[r:r+3]), dec(tbl[r:r+3])))
print("  含 計(0x0B) 结尾的三连候选(前40):")
for h in hits[:40]:
    print("   ", h)

# ---------- §4 money-score bank30 $93F5/$93F9 ----------
FP39 = 0x9C010  # 固定 bank39 base（CPU $C000-$FFFF）
for tag, off in (
        ("16KB bank30 前半(页60) $93F5", page_off(60, 0x93F5)),
        ("16KB bank30 后半(页61) $93F5", page_off(61, 0x93F5)),
        ("8KB 页30 $93F5", page_off(30, 0x93F5)),
        ("16KB bank30 前半(页60) $93F9", page_off(60, 0x93F9))):
    seg = data[off:off + 16]
    print("=" * 78)
    print(f"§4 {tag} file 0x{off:X}: {hx(seg)}")
    for a in (0x93F5, 0x93F9):
        be = int.from_bytes(data[off + (a - 0x93F5):off + (a - 0x93F5) + 4], "big")
        print(f"     若按$03F{'5' if a==0x93F5 else '9'}读32位大端 = {be}")

# ---------- §4b 兵法表范围2 $9D32 起 800B（页0x17 口径） ----------
b2 = page_off(0x17, 0x9D32)
tbl2 = data[b2:b2 + 800]
print("=" * 78)
print("§4b 兵法表范围2 页0x17(23) $9D32 file 0x%X 起 800B" % b2)
print("  头 64B:", hx(tbl2[:64]))
for stride in (17, 20):
    print(f"  stride={stride} 前 6 条首8B:", " | ".join(hx(tbl2[r*stride:r*stride+8]) for r in range(6)))
print("  含 計(0x0B) 结尾三连候选:", [(r, hx(tbl2[r:r+3]), dec(tbl2[r:r+3]))
      for r in range(len(tbl2) - 2) if tbl2[r+2] == 0x0B][:20])

# ---------- §5 B11-01 bank11 $8933 32B 非线性表 ----------
off = bank16_off(11, 0x8933)
seg = data[off:off + 32]
print("=" * 78)
print("§5 B11-01 16KB bank11 $8933 file 0x%X 32B: %s" % (off, hx(seg)))
print("   dec:", list(seg))

# ---------- §6 E-FIX-04 固定bank39 $E53A 48B u16LE（base=$C000） ----------
off = FP39 + (0xE53A - 0xC000)
seg = data[off:off + 48]
vals = [seg[i] | (seg[i + 1] << 8) for i in range(0, 48, 2)]
print("=" * 78)
print("§6 E-FIX-04 固定bank39 $E53A file 0x%X 头 48B: %s" % (off, hx(seg)))
print("   dec:", list(seg))

# ---------- §7 tactics/items 由 generals 引用的装备存在性在主比对脚本做 ----------
print("=" * 78)
print("done")