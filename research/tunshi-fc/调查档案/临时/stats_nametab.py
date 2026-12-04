import glob
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
prg = data[0x10:]
NP = len(prg)

def rec_ok(rec):
    # 全部字节 < 0x80（低瓦片号），至少有 2 种取值，且不是全递增（排除 ladder 假阳性）
    if len(set(rec)) < 2:
        return False
    return all(b < 0x80 for b in rec)

def not_ladder(rec):
    # 排除单纯递增游程
    asc = all(rec[i] < rec[i+1] for i in range(len(rec)-1))
    return not asc

best = []
for L in (8, 12, 16):
    off = 0
    while off + L*10 <= NP:
        k = 0
        while off+(k+1)*L <= NP and rec_ok(prg[off+k*L:off+(k+1)*L]):
            k += 1
        if k >= 10:
            # 检查前 10 条里是否多数非 ladder
            nl = sum(1 for r in range(min(k,10)) if not_ladder(prg[off+r*L:off+(r+1)*L]))
            if nl >= min(k,10)//2:
                best.append((L, k, off, nl))
            off += k*L
        else:
            off += 1
best.sort(key=lambda t: -t[1])
print('clusters (L, entries, file_off, nonladder):')
for L,k,off,nl in best[:25]:
    print('  L=%2d n=%3d file=0x%05X bank%02d boff=0x%04X cpu=$%04X nl=%d' %
          (L,k,off+0x10,off//0x4000,off%0x4000,0x8000+off%0x4000,nl))
