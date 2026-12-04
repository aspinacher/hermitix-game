# 只读统计：(1) 已覆盖指令流中的 ADC #imm / SBC #imm 立即数 -> 记录步长线索
#            (2) CMP #imm / CPX #imm / CPY #imm -> 表长常量线索
import pickle, collections, glob, hashlib, sys
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

import romtool as R
ROM = glob.glob(romcfg.resolve_rom('original'))[0]
data = open(ROM, 'rb').read()
assert len(data) == 655376
prg = data[0x10:]

cover = pickle.load(open('cover.pkl', 'rb'))


def iv(op):
    if isinstance(op, int):
        return op
    s = op.strip().lstrip('#$').replace('$', '')
    return int(s, 16)
adc = collections.Counter(); sbc = collections.Counter()
cmpimm = collections.Counter()
asl_chain = collections.Counter()
sites = collections.defaultdict(list)
for b, d in cover.items():
    items = sorted(d.items())
    for i, (a, ins) in enumerate(items):
        m = ins.get('mnemonic'); md = ins.get('mode'); op = ins.get('operand')
        if m == 'ADC' and md == 'imm' and op != '':
            v = iv(op)
            adc[v] += 1; sites[('ADC', v)].append((b, a))
        if m == 'SBC' and md == 'imm' and op != '':
            v = iv(op)
            sbc[v] += 1
        if m in ('CMP', 'CPX', 'CPY') and md == 'imm' and op != '':
            v = iv(op)
            cmpimm[(m, v)] += 1; sites[(m, v)].append((b, a))
        # ASL A 链
        if m == 'ASL' and md == 'acc':
            n = 1; j = i + 1
            while j < len(items) and items[j][1].get('mnemonic') == 'ASL' and items[j][1].get('mode') == 'acc':
                n += 1; j += 1
            if n >= 2:
                asl_chain[n] += 1
                sites[('ASLx%d' % n, 0)].append((b, a))

print('--- ADC #imm top 25 (记录步长线索) ---')
for v, c in adc.most_common(25):
    print('  #$%02X (%3d)  x%d   sites=%s' % (v, v, c, sites[('ADC', v)][:4]))
print('--- SBC #imm top 10 ---')
for v, c in sbc.most_common(10):
    print('  #$%02X (%3d)  x%d' % (v, v, c))
print('--- ASL A 链 (2^n 步长) ---')
for n, c in sorted(asl_chain.items()):
    print('  ASL x%d (=stride %d)  count %d  sites=%s' % (n, 1 << n, c, sites[('ASLx%d' % n, 0)][:5]))
print('--- CMP/CPX/CPY #imm 值 6..200 top 30 (表长常量) ---')
sel = [(k, c) for k, c in cmpimm.items() if 6 <= k[1] <= 200]
sel.sort(key=lambda t: -t[1])
for (m, v), c in sel[:30]:
    print('  %s #$%02X (%3d)  x%d  sites=%s' % (m, v, v, c, sites[(m, v)][:4]))