# audit_maps event boundary + attr stats
import csv
base = 'D:/workspace/hermitix-game/research/tunshi-fc/数据表/maps/'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

rom = open(romcfg.resolve_rom('original'), 'rb').read()

lo = rom[0x68810:0x68910]
hi = rom[0x68850:0x68950]
ptrs = [(hi[i] << 8) | lo[i] for i in range(256)]
er = list(csv.DictReader(open(base + 'event-records.csv', encoding='utf-8')))

# first record-bytes mismatch
first_bad = None
for i in range(256):
    p = int(er[i]['ptr_cpu'])
    f = p - 0x8000 + 0x34 * 0x2000 + 0x10
    if f < 0 or f + 32 > len(rom):
        if first_bad is None:
            first_bad = i
        continue
    got = rom[f:f + 32].hex()
    want = er[i]['record_bytes_32'].replace(' ', '').lower()
    if got != want and first_bad is None:
        first_bad = i
print('first event index whose record bytes mismatch ROM:', first_bad)
bad = [i for i in range(256) if int(er[i]['ptr_cpu']) != ptrs[i]]
print('ptr mismatches (should be 0):', len(bad))
in_range = [i for i in range(256) if 0x8880 <= ptrs[i] <= 0x8B96]
print('indices with ptr inside 0x8880-0x8B96:', len(in_range), 'max idx:', max(in_range) if in_range else None)
print('hi table bytes 0..63:', hi[:64].hex(' '))
print('lo table bytes 56..72:', lo[56:72].hex(' '))
print('ptr[60..66]:', [hex(ptrs[i]) for i in range(60, 67)])

# hi-only interpretation: lo=64B at $8800, hi=64B at $8840
p64 = [(hi[i] << 8) | lo[i] for i in range(64)]
print('64-entry ptr range: %04X-%04X distinct=%d' % (min(p64), max(p64), len(set(p64))))

# attr stats
vals = []
bit7clear = 0
for r in csv.DictReader(open(base + 'attr-table.csv', encoding='utf-8')):
    for k in ['attr_TL', 'attr_BL', 'attr_TR', 'attr_BR']:
        v = int(r[k])
        vals.append(v)
        if v < 0x80:
            bit7clear += 1
n = len(vals)
print('attr entries:', n, 'bit7=0 count:', bit7clear, '(%.1f%%)' % (100.0 * bit7clear / n), 'min', min(vals), 'max', max(vals))

# marker table check vs event-records tag
mk = rom[0x66510:0x66610]
tagbad = [i for i in range(256) if int(er[i]['tag_from_6500']) != mk[i]]
print('tag mismatches vs ROM $6500:', len(tagbad))