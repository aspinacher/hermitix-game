#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
romtool.py — FC《吞食天地2 诸葛孔明传》ROM 结构层取证工具（P1）

用法：
    python romtool.py [--rom PATH] [--datadir DIR] [--docdir DIR]

产出（全部落盘）：
    <docdir>/romtool-summary.json   机器可读汇总（iNES/向量/遍历/写协议/远引用/bank 指标/PPU 普查/指针表）
    <docdir>/fixed-bank-disasm.txt  固定 bank 全量线性反汇编（标记遍历命中）
    <docdir>/entry-traversal.txt    从 RESET/NMI/IRQ 递归遍历得到的代码清单
    <datadir>/banks.csv             40 bank 启发式定性表（含判据与证据地址）
    <datadir>/text-runs.csv         文本型字节游程清单（供 P3 文本系统用）
    <datadir>/ptr-tables.csv        候选指针表（小端 u16、值域 $8000-$FFFF、递增游程）

证据纪律：
  - 固定 bank 假设：PRG 最后一个 16KB bank 常驻 CPU $C000-$FFFF（MMC3 族常规）。假设显式记录，
    与代码证据矛盾时后续修订，不静默改假设。
  - 切换窗口 CPU $8000-$BFFF 的 bank 归属运行时才确定，静态不断言具体 bank，只记录"被引用"事实。
  - 每条结论给 ROM 文件偏移（公式见 summary.json 的 addr_map 节）。
"""
import argparse, csv, json, collections, os

import romcfg
DATA_DIR_DEFAULT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '数据表')  # 自定位：工具链/../数据表（旧 吞食复刻/数据表 死路径）
DOC_DIR_DEFAULT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '调查档案')  # 自定位：工具链/../调查档案（旧 吞食复刻/调查档案 死路径）

PRG_BANK = 0x4000
FIX_LO = 0xC000
SW_LO, SW_HI = 0x8000, 0xBFFF

# ---------------- 6502 official opcode table (151) ----------------
OPS = {
 0x00:('BRK','imp'),0x01:('ORA','izx'),0x05:('ORA','zp'),0x06:('ASL','zp'),0x08:('PHP','imp'),
 0x09:('ORA','imm'),0x0A:('ASL','acc'),0x0D:('ORA','abs'),0x0E:('ASL','abs'),0x10:('BPL','rel'),
 0x11:('ORA','izy'),0x15:('ORA','zpx'),0x16:('ASL','zpx'),0x18:('CLC','imp'),0x19:('ORA','aby'),
 0x1D:('ORA','abx'),0x1E:('ASL','abx'),0x20:('JSR','abs'),0x21:('AND','izx'),0x24:('BIT','zp'),
 0x25:('AND','zp'),0x26:('ROL','zp'),0x28:('PLP','imp'),0x29:('AND','imm'),0x2A:('ROL','acc'),
 0x2C:('BIT','abs'),0x2D:('AND','abs'),0x2E:('ROL','abs'),0x30:('BMI','rel'),0x31:('AND','izy'),
 0x35:('AND','zpx'),0x36:('ROL','zpx'),0x38:('SEC','imp'),0x39:('AND','aby'),0x3D:('AND','abx'),
 0x3E:('ROL','abx'),0x40:('RTI','imp'),0x41:('EOR','izx'),0x45:('EOR','zp'),0x46:('LSR','zp'),
 0x48:('PHA','imp'),0x49:('EOR','imm'),0x4A:('LSR','acc'),0x4C:('JMP','abs'),0x4D:('EOR','abs'),
 0x4E:('LSR','abs'),0x50:('BVC','rel'),0x51:('EOR','izy'),0x55:('EOR','zpx'),0x56:('LSR','zpx'),
 0x58:('CLI','imp'),0x59:('EOR','aby'),0x5D:('EOR','abx'),0x5E:('LSR','abx'),0x60:('RTS','imp'),
 0x61:('ADC','izx'),0x65:('ADC','zp'),0x66:('ROR','zp'),0x68:('PLA','imp'),0x69:('ADC','imm'),
 0x6A:('ROR','acc'),0x6C:('JMP','ind'),0x6D:('ADC','abs'),0x6E:('ROR','abs'),0x70:('BVS','rel'),
 0x71:('ADC','izy'),0x75:('ADC','zpx'),0x76:('ROR','zpx'),0x78:('SEI','imp'),0x79:('ADC','aby'),
 0x7D:('ADC','abx'),0x7E:('ROR','abx'),0x81:('STA','izx'),0x84:('STY','zp'),0x85:('STA','zp'),
 0x86:('STX','zp'),0x88:('DEY','imp'),0x8A:('TXA','imp'),0x8C:('STY','abs'),0x8D:('STA','abs'),
 0x8E:('STX','abs'),0x90:('BCC','rel'),0x91:('STA','izy'),0x94:('STY','zpx'),0x95:('STA','zpx'),
 0x96:('STX','zpy'),0x98:('TYA','imp'),0x99:('STA','aby'),0x9A:('TXS','imp'),0x9D:('STA','abx'),
 0xA0:('LDY','imm'),0xA1:('LDA','izx'),0xA2:('LDX','imm'),0xA4:('LDY','zp'),0xA5:('LDA','zp'),
 0xA6:('LDX','zp'),0xA8:('TAY','imp'),0xA9:('LDA','imm'),0xAA:('TAX','imp'),0xAC:('LDY','abs'),
 0xAD:('LDA','abs'),0xAE:('LDX','abs'),0xB0:('BCS','rel'),0xB1:('LDA','izy'),0xB4:('LDY','zpx'),
 0xB5:('LDA','zpx'),0xB6:('LDX','zpy'),0xB8:('CLV','imp'),0xB9:('LDA','aby'),0xBA:('TSX','imp'),
 0xBC:('LDY','abx'),0xBD:('LDA','abx'),0xBE:('LDX','aby'),0xC0:('CPY','imm'),0xC1:('CMP','izx'),
 0xC4:('CPY','zp'),0xC5:('CMP','zp'),0xC6:('DEC','zp'),0xC8:('INY','imp'),0xC9:('CMP','imm'),
 0xCA:('DEX','imp'),0xCC:('CPY','abs'),0xCD:('CMP','abs'),0xCE:('DEC','abs'),0xD0:('BNE','rel'),
 0xD1:('CMP','izy'),0xD5:('CMP','zpx'),0xD6:('DEC','zpx'),0xD8:('CLD','imp'),0xD9:('CMP','aby'),
 0xDD:('CMP','abx'),0xDE:('DEC','abx'),0xE0:('CPX','imm'),0xE1:('SBC','izx'),0xE4:('CPX','zp'),
 0xE5:('SBC','zp'),0xE6:('INC','zp'),0xE8:('INX','imp'),0xE9:('SBC','imm'),0xEA:('NOP','imp'),
 0xEC:('CPX','abs'),0xED:('SBC','abs'),0xEE:('INC','abs'),0xF0:('BEQ','rel'),0xF1:('SBC','izy'),
 0xF5:('SBC','zpx'),0xF6:('INC','zpx'),0xF8:('SED','imp'),0xF9:('SBC','aby'),0xFD:('SBC','abx'),
 0xFE:('INC','abx'),
}
MODE_LEN = {'imp':1,'acc':1,'imm':2,'zp':2,'zpx':2,'zpy':2,'izx':2,'izy':2,
            'rel':2,'abs':3,'abx':3,'aby':3,'ind':3}

def s8(v):
    return v - 256 if v >= 128 else v

def decode(prg, off, cpu):
    """返回 None 或 dict(op/mnemonic/mode/length/operand/target/bytes)"""
    if off < 0 or off >= len(prg):
        return None
    op = prg[off]
    ent = OPS.get(op)
    if ent is None:
        return None
    mn, mode = ent
    n = MODE_LEN[mode]
    if off + n > len(prg):
        return None
    bs = prg[off:off+n]
    operand = ''
    target = None
    if mode == 'imp':
        operand = ''
    elif mode == 'acc':
        operand = 'A'
    elif mode == 'imm':
        operand = '#$%02X' % bs[1]
    elif mode == 'zp':
        operand = '$%02X' % bs[1]
    elif mode == 'zpx':
        operand = '$%02X,X' % bs[1]
    elif mode == 'zpy':
        operand = '$%02X,Y' % bs[1]
    elif mode == 'izx':
        operand = '($%02X,X)' % bs[1]
    elif mode == 'izy':
        operand = '($%02X),Y' % bs[1]
    elif mode == 'rel':
        t = (cpu + 2 + s8(bs[1])) & 0xFFFF
        operand = '$%04X' % t
        target = t
    else:  # abs / abx / aby / ind
        a = (bs[2] << 8) | bs[1]
        if mode == 'abs':
            operand = '$%04X' % a
        elif mode == 'abx':
            operand = '$%04X,X' % a
        elif mode == 'aby':
            operand = '$%04X,Y' % a
        else:
            operand = '($%04X)' % a
        target = a
    return {'op': op, 'mnemonic': mn, 'mode': mode, 'length': n,
            'operand': operand, 'target': target, 'bytes': bytes(bs)}

def fmt_insn(d):
    return '%-3s %s' % (d['mnemonic'], d['operand'])

# ---------------- 遍历 ----------------
def in_fixed(cpu):
    return FIX_LO <= cpu <= 0xFFFF

def fixed_off(fixed_base, cpu):
    return fixed_base + (cpu - FIX_LO)

TERMINATORS = ('RTS', 'RTI')

def traverse(prg, fixed_base, starts):
    """从固定 bank 内的入口递归遍历。返回 visited{off:d}, far_refs[(site_cpu,mn,target)]"""
    visited = {}
    far_refs = []
    stack = list(starts)
    while stack:
        cpu = stack.pop()
        if not in_fixed(cpu):
            continue
        off = fixed_off(fixed_base, cpu)
        if off in visited:
            continue
        d = decode(prg, off, cpu)
        if d is None:
            continue
        visited[off] = d
        nxt = cpu + d['length']
        mn = d['mnemonic']
        if mn in TERMINATORS or mn == 'BRK':
            continue
        if mn == 'JMP':
            t = d['target'] if d['mode'] in ('abs', 'ind') else None
            if t is None:
                continue
            if SW_LO <= t <= SW_HI:
                far_refs.append((cpu, mn, t))
            elif in_fixed(t):
                stack.append(t)
            continue
        if mn == 'JSR':
            t = d['target'] if d['mode'] == 'abs' else None
            if t is not None:
                if SW_LO <= t <= SW_HI:
                    far_refs.append((cpu, mn, t))
                elif in_fixed(t):
                    stack.append(t)
            stack.append(nxt)
            continue
        if d['mode'] == 'rel':
            t = d['target']
            if in_fixed(t):
                stack.append(t)
            stack.append(nxt)
            continue
        stack.append(nxt)
    return visited, far_refs

# ---------------- 普查 ----------------
def linear_census(prg, lo, hi):
    """对 prg[lo:hi] 做全偏移线性解码普查：远引用/写寄存器/PPU/OAM/APU/控制器访问计数"""
    far_c = collections.Counter()
    write_c = collections.Counter()
    ppu_c = collections.Counter()
    io_c = collections.Counter()
    write_ex = collections.defaultdict(list)
    for off in range(lo, hi):
        d = decode(prg, off, FIX_LO + (off - lo))
        if d is None:
            continue
        mn = d['mnemonic']
        md = d['mode']
        t = d['target']
        if mn in ('JSR', 'JMP') and md in ('abs', 'ind') and t is not None:
            if SW_LO <= t <= SW_HI:
                far_c[t] += 1
        if md in ('abs', 'abx', 'aby') and t is not None:
            if mn in ('STA', 'STX', 'STY') and SW_LO <= t <= SW_HI:
                write_c[t] += 1
                if len(write_ex[t]) < 2:
                    write_ex[t].append((off, fmt_insn(d)))
            if 0x2000 <= t <= 0x2007 or t == 0x4014:
                ppu_c[t] += 1
            if t in (0x4016, 0x4017):
                io_c[t] += 1
    return far_c, write_c, ppu_c, io_c, write_ex

def text_runs(bs, min_len=4):
    runs = []
    longest = 0
    i = 0
    n = len(bs)
    while i + 1 < n:
        if bs[i] >= 0x80 and bs[i] != 0xFF and bs[i+1] >= 0x80 and bs[i+1] != 0xFF:
            j = i
            while j + 1 < n and bs[j] >= 0x80 and bs[j] != 0xFF and bs[j+1] >= 0x80 and bs[j+1] != 0xFF:
                j += 2
            if j - i >= min_len:
                runs.append((i, j - i))
                longest = max(longest, j - i)
            i = j
        else:
            i += 1
    return runs, longest

def tile_dup_ratio(bs):
    blocks = [bytes(bs[i:i+16]) for i in range(0, len(bs) - 15, 16)]
    c = collections.Counter(blocks)
    dup = sum(v - 1 for v in c.values() if v > 1)
    return dup / max(1, len(blocks))

def bank_metrics(bs):
    kb = max(1, len(bs) // 1024)
    ctrl = sum(1 for x in bs if x in (0x20, 0x60, 0x4C, 0x40))
    runs, longest = text_runs(bs)
    return {
        'ctrl_per_kb': ctrl / kb,
        'text_runs': len(runs),
        'text_run_max': longest,
        'tile_dup_ratio': round(tile_dup_ratio(bs), 3),
        'ff_ratio': round(bs.count(0xFF) / len(bs), 3),
        'distinct': len(set(bs)),
        'text_run_examples': [hex(r[0]) for r in runs[:3]],
    }

def ptr_tables_scan(prg, lo, hi, min_len=6, max_val=0xFFFF, min_val=SW_LO):
    """候选指针表：连续小端 u16、值落在 [min_val,max_val]、非严格递增"""
    out = []
    off = lo
    while off + 2 < hi:
        if not (min_val <= (prg[off+1] << 8) | prg[off] <= max_val):
            off += 1
            continue
        vals = []
        p = off
        prev = -1
        while p + 1 < hi:
            v = (prg[p+1] << 8) | prg[p]
            if not (min_val <= v <= max_val):
                break
            if v < prev:
                break
            vals.append(v)
            prev = v
            p += 2
        if len(vals) >= min_len:
            out.append({'file_off': off, 'bank': (off - 0x10) // PRG_BANK,
                        'bank_off': (off - 0x10) % PRG_BANK, 'count': len(vals),
                        'first': vals[0], 'last': vals[-1]})
            off = p
        else:
            off += 1
    return out

def classify(m):
    signals = []
    role = '未定'
    if m['ff_ratio'] >= 0.5:
        role = '空/填充为主'
        signals.append('ff_ratio>=0.5')
    else:
        if m['ctrl_per_kb'] >= 6:
            signals.append('控制流密度 %.1f/KB' % m['ctrl_per_kb'])
        if m['text_runs'] >= 2 and m['text_run_max'] >= 16:
            signals.append('文本游程 %d 条(最长 %dB)' % (m['text_runs'], m['text_run_max']))
        if m['tile_dup_ratio'] >= 0.15 and m['distinct'] <= 96:
            signals.append('tile 重复率 %.2f/唯一值 %d' % (m['tile_dup_ratio'], m['distinct']))
        strong = len(signals)
        if strong >= 2:
            role = '混合（多信号）'
        elif strong == 1:
            if '控制流' in signals[0]:
                role = '代码候选'
            elif '文本' in signals[0]:
                role = '文本候选'
            else:
                role = '图形候选'
    return role, signals

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--rom', default=None, help='ROM 键名(replica/original)或完整路径；缺省用 rom_config.json 默认')
    ap.add_argument('--datadir', default=DATA_DIR_DEFAULT)
    ap.add_argument('--docdir', default=DOC_DIR_DEFAULT)
    args = ap.parse_args()
    os.makedirs(args.datadir, exist_ok=True)
    os.makedirs(args.docdir, exist_ok=True)

    args.rom = romcfg.resolve_rom(args.rom)
    raw = open(args.rom, 'rb').read()
    size = len(raw)
    sha = __import__('hashlib').sha256(raw).hexdigest()
    crc = format(__import__('zlib').crc32(raw) & 0xffffffff, '08X')

    assert raw[0:4] == b'NES\x1a', 'not iNES'
    prg_n = raw[4]
    chr_n = raw[5]
    f6, f7 = raw[6], raw[7]
    prg = raw[16:]
    n_banks = len(prg) // PRG_BANK
    mapper_std = ((f7 & 0x0F) << 4) | (f6 >> 4)
    mapper_alt = ((f7 >> 4) << 4) | (f6 >> 4)  # 高位半字节错位解码（汉化 ROM 常见头畸变）

    fixed_base = len(prg) - PRG_BANK
    def cpu_of(off):
        return FIX_LO + (off - fixed_base)

    summary = {
        'target': {'file': args.rom, 'size': size, 'sha256': sha, 'crc32': crc},
        'ines': {'prg_banks_declared': prg_n, 'chr_kb_declared': chr_n * 8,
                 'prg_bytes_actual': len(prg), 'banks_actual': n_banks,
                 'byte6': '0x%02X' % f6, 'byte7': '0x%02X' % f7,
                 'battery': bool(f6 & 0x02), 'trainer': bool(f6 & 0x04),
                 'mirroring_bit0': bool(f6 & 0x01),
                 'mapper_std_decode': mapper_std, 'mapper_alt_decode': mapper_alt},
        'assumptions': [
            '固定 bank = PRG 最后一个 16KB bank → CPU $C000-$FFFF',
            '切换窗口 = CPU $8000-$BFFF，静态不可知 bank 归属',
            '文件偏移公式：固定区 0x%X + (cpu-0xC000)；PRG 内 bank(b) 文件偏移 = 0x%X + b*0x4000' % (fixed_base + 0x10, 0x10),
        ],
        'addr_map': {'prg_file_off': 0x10, 'fixed_bank_file_off': fixed_base + 0x10},
    }

    # 向量表
    vectors = {}
    for name, va in (('NMI', 0xFFFA), ('RESET', 0xFFFC), ('IRQ', 0xFFFE)):
        off = fixed_off(fixed_base, va)
        v = (prg[off+1] << 8) | prg[off]
        vectors[name] = {'vector_cpu': '0x%04X' % va, 'value': '0x%04X' % v,
                         'file_off': '0x%X' % (off + 0x10),
                         'in_fixed_bank': in_fixed(v)}
    summary['vectors'] = vectors

    starts = []
    for name in ('RESET', 'NMI', 'IRQ'):
        v = int(vectors[name]['value'], 16)
        if in_fixed(v):
            starts.append(v)
    visited, far_refs = traverse(prg, fixed_base, starts)
    summary['traversal'] = {
        'starts': [hex(s) for s in starts],
        'visited_insns': len(visited),
        'far_refs': len(far_refs),
        'far_targets_top': collections.Counter(t for _, _, t in far_refs).most_common(30),
    }

    far_c, write_c, ppu_c, io_c, write_ex = linear_census(prg, fixed_base, fixed_base + PRG_BANK)
    summary['write_protocol_scan'] = {
        'note': '固定 bank 全偏移线性普查；密度证据>单点证据',
        'write_targets_top': [{'target': '0x%04X' % t, 'count': c,
                               'example_off': hex(write_ex[t][0][0] + 0x10),
                               'example_insn': write_ex[t][0][1]} for t, c in write_c.most_common(20)],
        'far_targets_top': [{'target': '0x%04X' % t, 'count': c} for t, c in far_c.most_common(20)],
        'ppu_reg_hits': [{'reg': '0x%04X' % t, 'count': c} for t, c in ppu_c.most_common(20)],
        'io_hits': [{'reg': '0x%04X' % t, 'count': c} for t, c in io_c.most_common(20)],
    }

    # bank 指标与定性
    bank_rows = []
    text_run_rows = []
    for b in range(n_banks):
        bs = prg[b*PRG_BANK:(b+1)*PRG_BANK]
        m = bank_metrics(bs)
        role, signals = classify(m)
        ev = []
        if m['text_run_examples']:
            ev.append('文本游程@bank%+d:' % m['text_run_examples'][0] if False else 'bank_off ' + m['text_run_examples'][0])
        bank_rows.append({'bank_id': b,
                          'file_offset_start': '0x%X' % (0x10 + b*PRG_BANK),
                          'file_offset_end': '0x%X' % (0x10 + (b+1)*PRG_BANK - 1),
                          'role': role, 'signals': '; '.join(signals),
                          'ctrl_per_kb': round(m['ctrl_per_kb'], 1),
                          'text_runs': m['text_runs'], 'text_run_max': m['text_run_max'],
                          'tile_dup_ratio': m['tile_dup_ratio'],
                          'ff_ratio': m['ff_ratio'], 'distinct': m['distinct']})
        for (o, ln) in text_runs(bs, min_len=8)[0]:
            text_run_rows.append({'bank': b, 'bank_off': '0x%X' % o,
                                  'file_off': '0x%X' % (0x10 + b*PRG_BANK + o), 'length': ln})

    # 指针表扫描（全 PRG）
    ptrs = ptr_tables_scan(prg, 0, len(prg))
    summary['ptr_tables'] = {'count': len(ptrs), 'top_by_len': sorted(ptrs, key=lambda x: -x['count'])[:25]}

    # ---- 写文件 ----
    with open(os.path.join(args.datadir, 'banks.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, fieldnames=list(bank_rows[0].keys()))
        w.writeheader()
        w.writerows(bank_rows)
    with open(os.path.join(args.datadir, 'text-runs.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, fieldnames=['bank', 'bank_off', 'file_off', 'length'])
        w.writeheader()
        w.writerows(text_run_rows)
    with open(os.path.join(args.datadir, 'ptr-tables.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, fieldnames=['file_off', 'bank', 'bank_off', 'count', 'first', 'last'])
        w.writeheader()
        w.writerows(ptrs)

    with open(os.path.join(args.docdir, 'fixed-bank-disasm.txt'), 'w', encoding='utf-8') as f:
        for off in range(fixed_base, fixed_base + PRG_BANK):
            d = decode(prg, off, FIX_LO + (off - fixed_base))
            mark = '*' if off in visited else ' '
            if d is None:
                f.write('%s C:%04X  %02X          .byte $%02X\n' % (mark, cpu_of(off), prg[off], prg[off]))
            else:
                bs = ' '.join('%02X' % x for x in d['bytes'])
                f.write('%s C:%04X  %-8s %s\n' % (mark, cpu_of(off), bs, fmt_insn(d)))

    with open(os.path.join(args.docdir, 'entry-traversal.txt'), 'w', encoding='utf-8') as f:
        for off in sorted(visited):
            d = visited[off]
            bs = ' '.join('%02X' % x for x in d['bytes'])
            f.write('C:%04X  file:0x%05X  %-8s %s\n' % (cpu_of(off), off + 0x10, bs, fmt_insn(d)))

    with open(os.path.join(args.docdir, 'romtool-summary.json'), 'w', encoding='utf-8') as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)

    # ---- 控制台摘要 ----
    print('=== iNES ===')
    print('size=%d sha256=%s crc32=%s' % (size, sha, crc))
    print('PRG declared=%dKB actual=%dKB banks=%d CHR-RAM=%s' % (
        prg_n*16, len(prg)//1024, n_banks, chr_n == 0))
    print('byte6=%s byte7=%s battery=%s mirror0=%s' % (
        summary['ines']['byte6'], summary['ines']['byte7'],
        summary['ines']['battery'], summary['ines']['mirroring_bit0']))
    print('mapper_std_decode=%s mapper_alt_decode(高位错位)=%s' % (mapper_std, mapper_alt))
    print('=== 假设 ===')
    for a in summary['assumptions']:
        print(' -', a)
    print('=== 向量表 ===')
    for k, v in vectors.items():
        print(' %s @%s = %s (file_off %s, fixed=%s)' % (
            k, v['vector_cpu'], v['value'], v['file_off'], v['in_fixed_bank']))
    print('=== 入口遍历 ===')
    print(' starts=%s visited=%d far_refs=%d' % (
        [hex(s) for s in starts], len(visited), len(far_refs)))
    print('=== RESET 前 60 条 ===')
    rcpu = int(vectors['RESET']['value'], 16)
    off = fixed_off(fixed_base, rcpu)
    cnt = 0
    while cnt < 60 and off in visited:
        d = visited[off]
        bs = ' '.join('%02X' % x for x in d['bytes'])
        print(' C:%04X 0x%05X %-8s %s' % (cpu_of(off), off + 0x10, bs, fmt_insn(d)))
        off += d['length']
        cnt += 1
    print('=== $8000-$FFFF 写寄存器 top ===')
    for item in summary['write_protocol_scan']['write_targets_top'][:12]:
        print(' %s x%d (%s @%s)' % (item['target'], item['count'], item['example_insn'], item['example_off']))
    print('=== 远引用($8000-$BFFF) top ===')
    for item in summary['write_protocol_scan']['far_targets_top'][:12]:
        print(' %s x%d' % (item['target'], item['count']))
    print('=== PPU/OAM 普查 ===')
    for item in summary['write_protocol_scan']['ppu_reg_hits']:
        print(' %s x%d' % (item['reg'], item['count']))
    print('=== 控制器口 ===')
    for item in summary['write_protocol_scan']['io_hits']:
        print(' %s x%d' % (item['reg'], item['count']))
    print('=== bank 定性 ===')
    for r in bank_rows:
        print(' bank%02d %s | %s | ctrl/kb=%.1f txt=%d/%d dup=%.2f ff=%.2f' % (
            r['bank_id'], r['role'], r['signals'], r['ctrl_per_kb'],
            r['text_runs'], r['text_run_max'], r['tile_dup_ratio'], r['ff_ratio']))
    print('=== 指针表 === count=%d' % len(ptrs))
    for p in summary['ptr_tables']['top_by_len'][:10]:
        print(' file_off=0x%X bank=%d count=%d range=%04X..%04X' % (
            p['file_off'], p['bank'], p['count'], p['first'], p['last']))
    print('=== 文本游程(min8) === count=%d' % len(text_run_rows))
    print('OK -> summary json + banks.csv + text-runs.csv + ptr-tables.csv + disasm dumps')

if __name__ == '__main__':
    main()