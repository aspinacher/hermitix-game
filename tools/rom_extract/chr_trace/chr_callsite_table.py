"""Mapper98 world-map CHR upload call-site table (read-only ROM analysis)."""
from pathlib import Path

ROM = Path(r"D:\WorkSpace\hermitix-game\.rom-research\roms\吞食天地2 诸葛孔明传.nes")
raw = ROM.read_bytes()
prg = raw[0x10:]
FIXED_PRG = 0x9C000

def fixed_off(cpu):
    return FIXED_PRG + (cpu - 0xC000)

def bank_prg(bank, cpu):
    """Mapper98: reg6=bank -> $8000-$9FFF, reg7=bank+1 -> $A000-$BFFF.
    Combined 16KB window: PRG = bank*0x2000 + (cpu-$8000)."""
    return bank * 0x2000 + (cpu - 0x8000)

def loc_of(off):
    if off >= FIXED_PRG:
        return "FIXED", 0xC000 + off - FIXED_PRG, None
    return "SWITCH", 0x8000 + (off % 0x2000), off // 0x2000

def mode_of(a):
    return (a & 0x0F) >> 2

def target_of(y, a):
    return (y << 8) | (a & 0xF0)

def find_c5bb_sites():
    pat = bytes([0x20, 0xBB, 0xC5])
    i = 0
    out = []
    while True:
        i = prg.find(pat, i)
        if i < 0:
            break
        out.append(i)
        i += 1
    return out

def window_bytes(off, n):
    return prg[off:off+n]

def scan_params(off):
    """Look back up to 16 bytes for LDA #imm (A), LDY #imm (Y), LDX #imm (X),
    and a bank request (LDA #imm + JSR $C6E3/$C6E5)."""
    lo = max(0, off - 20)
    pre = prg[lo:off]
    a = y = x = bank = None
    for j in range(len(pre) - 1, 0, -1):
        if pre[j] == 0xA9 and (a is None or j < 10):
            a = pre[j+1]
        if pre[j] == 0xA0 and (y is None or j < 10):
            y = pre[j+1]
        if pre[j] == 0xA2 and (x is None or j < 10):
            x = pre[j+1]
    for j in range(len(pre) - 2, -1, -1):
        if pre[j] == 0x20 and pre[j+1] in (0xE3, 0xE5) and pre[j+2] == 0xC6:
            # nearest preceding LDA #imm
            for k in range(j - 1, max(-1, j - 6), -1):
                if pre[k] == 0xA9:
                    bank = pre[k+1]
                    break
            break
    return a, y, x, bank

def main():
    print("# Mapper98 world-map CHR upload call sites (read-only ROM scan)")
    print("# ROM:", ROM.name, "size", len(raw), "PRG", len(prg))
    print()
    print("| # | site | kind | bank reg6 | A | Y | X | mode | PPU target | inline source CPU | source PRG | tiles | bytes |")
    print("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    n = 0
    for off in find_c5bb_sites():
        n += 1
        kind, cpu, unit = loc_of(off)
        a, y, x, bank = scan_params(off)
        inline = prg[off+3:off+5]
        src_cpu = inline[0] | (inline[1] << 8)
        src_prg = bank_prg(bank, src_cpu) if bank is not None else None
        mode = mode_of(a) if a is not None else None
        tgt = target_of(y, a) if (y is not None and a is not None) else None
        print(f"| {n} | CPU ${cpu:04X} PRG ${off:06X} | $C5BB | ${bank:02X} | ${a:02X} | ${y:02X} | ${x:02X} | {mode} | ${tgt:04X} | ${src_cpu:04X} | ${src_prg:06X} | {x} | {inline.hex(' ')} |")

if __name__ == "__main__":
    main()
