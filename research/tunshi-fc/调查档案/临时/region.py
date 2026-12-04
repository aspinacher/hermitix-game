# 只读扫描：把 recdet2 命中聚成"极大区间"，只报区间起点，并 dump 区间内容供人工判读
import sys, glob, hashlib
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
assert hashlib.sha256(open(ROM, 'rb').read()).hexdigest().startswith('5277e958')
prg = bytearray(open(ROM, 'rb').read()[0x10:])

STRIDES = [4, 6, 8, 10, 12, 14, 16, 18, 20, 24]

def ok_block(block, L):
    w = len(block) // L
    if w < 20:
        return False
    small = sum(1 for x in block if x < 100)
    if small < 0.85 * w * L:
        return False
    vary = sum(1 for c in range(L) if len(set(block[c::L])) >= 6)
    return vary > 0

# 逐点扫描，只保留"区间起点"：该点命中且前一点不命中
hits = []
n = len(prg)
for off in range(0, n):
    b = prg[off]
    if b >= 100:
        continue
    for L in STRIDES:
        w = min((n - off) // L, 300)
        if w < 20:
            continue
        if ok_block(prg[off:off + w * L], L):
            # 前一点同 stride 是否也命中 -> 若是则跳过（只报起点）
            if off > 0:
                prev_ok = False
                for L2 in STRIDES:
                    w2 = min((n - (off - 1)) // L2, 300)
                    if w2 >= 20 and ok_block(prg[off - 1:off - 1 + w2 * L2], L2):
                        prev_ok = True
                        break
                if prev_ok:
                    break
            hits.append((off, L, w))
            break

print('region-start hits', len(hits))
# 合并相距 <64B 的同 stride 命中
merged = []
for off, L, w in hits:
    if merged and off - merged[-1][0] < 64 and L == merged[-1][1]:
        merged[-1][2] = max(merged[-1][2], w)
        merged[-1][3] = off
        continue
    merged.append([off, L, w, off])
print('merged', len(merged))
for off, L, w, last in merged:
    bank = off // 0x4000
    boff = off % 0x4000
    print('--- L=%d start=file0x%05X bank%02d boff=0x%04X cpu=$%04X (cluster end %05X, span %dB)' %
          (L, off + 0x10, bank, boff, 0x8000 + boff, last + 0x10, last - off))