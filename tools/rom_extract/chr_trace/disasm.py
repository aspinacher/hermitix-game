#!/usr/bin/env python3
"""Read-only mapper98 NES ROM inspector for world-map CHR tracing."""
from pathlib import Path
import sys

ROM = Path(r"D:\WorkSpace\hermitix-game\.rom-research\roms\吞食天地2 诸葛孔明传.nes")
PRG_BASE = 0x10
PRG_SIZE = 0xA0000
FIXED_PRG = 0x9C000

OPS = {
0x00:("BRK","imp",1),0x01:("ORA","izx",2),0x05:("ORA","zp",2),0x06:("ASL","zp",2),0x08:("PHP","imp",1),
0x09:("ORA","imm",2),0x0A:("ASL","acc",1),0x0D:("ORA","abs",3),0x0E:("ASL","abs",3),0x10:("BPL","rel",2),
0x11:("ORA","izy",2),0x15:("ORA","zpx",2),0x16:("ASL","zpx",2),0x18:("CLC","imp",1),0x19:("ORA","aby",3),
0x1D:("ORA","abx",3),0x1E:("ASL","abx",3),0x20:("JSR","abs",3),0x21:("AND","izx",2),0x24:("BIT","zp",2),
0x25:("AND","zp",2),0x26:("ROL","zp",2),0x28:("PLP","imp",1),0x29:("AND","imm",2),0x2A:("ROL","acc",1),
0x2C:("BIT","abs",3),0x2D:("AND","abs",3),0x2E:("ROL","abs",3),0x30:("BMI","rel",2),0x31:("AND","izy",2),
0x35:("AND","zpx",2),0x36:("ROL","zpx",2),0x38:("SEC","imp",1),0x39:("AND","aby",3),0x3D:("AND","abx",3),
0x3E:("ROL","abx",3),0x40:("RTI","imp",1),0x41:("EOR","izx",2),0x45:("EOR","zp",2),0x46:("ROR","zp",2),
0x48:("PHA","imp",1),0x49:("EOR","imm",2),0x4A:("LSR","acc",1),0x4C:("JMP","abs",3),0x4D:("EOR","abs",3),
0x4E:("LSR","abs",3),0x50:("BVC","rel",2),0x51:("EOR","izy",2),0x55:("EOR","zpx",2),0x56:("ROR","zpx",2),
0x58:("CLI","imp",1),0x59:("EOR","aby",3),0x5D:("EOR","abx",3),0x5E:("ROR","abx",3),0x60:("RTS","imp",1),
0x61:("ADC","izx",2),0x65:("ADC","zp",2),0x66:("ROR","zp",2),0x68:("PLA","imp",1),0x69:("ADC","imm",2),
0x6A:("ROR","acc",1),0x6C:("JMP","ind",3),0x6D:("ADC","abs",3),0x6E:("ROR","abs",3),0x70:("BVS","rel",2),
0x71:("ADC","izy",2),0x75:("ADC","zpx",2),0x76:("ROR","zpx",2),0x78:("SEI","imp",1),0x79:("ADC","aby",3),
0x7D:("ADC","abx",3),0x7E:("ROR","abx",3),0x81:("STA","izx",2),0x84:("STY","zp",2),0x85:("STA","zp",2),
0x86:("STX","zp",2),0x88:("DEY","imp",1),0x8A:("TXA","imp",1),0x8C:("STY","abs",3),0x8D:("STA","abs",3),
0x8E:("STX","abs",3),0x90:("BCC","rel",2),0x91:("STA","izy",2),0x94:("STY","zpx",2),0x95:("STA","zpx",2),
0x96:("STX","zpy",2),0x98:("TYA","imp",1),0x99:("STA","aby",3),0x9A:("TXS","imp",1),0x9D:("STA","abx",3),
0xA0:("LDY","imm",2),0xA1:("LDA","izx",2),0xA2:("LDX","imm",2),0xA4:("LDY","zp",2),0xA5:("LDA","zp",2),
0xA6:("LDX","zp",2),0xA8:("TAY","imp",1),0xA9:("LDA","imm",2),0xAA:("TAX","imp",1),0xAC:("LDY","abs",3),
0xAD:("LDA","abs",3),0xAE:("LDX","abs",3),0xB0:("BCS","rel",2),0xB1:("LDA","izy",2),0xB4:("LDY","zpx",2),
0xB5:("LDA","zpx",2),0xB6:("LDX","zpy",2),0xB8:("CLV","imp",1),0xB9:("LDA","aby",3),0xBA:("TSX","imp",1),
0xBC:("LDY","abx",3),0xBD:("LDA","abx",3),0xBE:("LDX","aby",3),0xC0:("CPY","imm",2),0xC1:("CMP","izx",2),
0xC4:("CPY","zp",2),0xC5:("CMP","zp",2),0xC6:("DEC","zp",2),0xC8:("INY","imp",1),0xC9:("CMP","imm",2),
0xCA:("DEX","imp",1),0xCC:("CPY","abs",3),0xCD:("CMP","abs",3),0xCE:("DEC","abs",3),0xD0:("BNE","rel",2),
0xD1:("CMP","izy",2),0xD5:("CMP","zpx",2),0xD6:("DEC","zpx",2),0xD8:("CLD","imp",1),0xD9:("CMP","aby",3),
0xDD:("CMP","abx",3),0xDE:("DEC","abx",3),0xE0:("CPX","imm",2),0xE1:("SBC","izx",2),0xE4:("CPX","zp",2),
0xE5:("SBC","zp",2),0xE6:("INC","zp",2),0xE8:("INX","imp",1),0xE9:("SBC","imm",2),0xEA:("NOP","imp",1),
0xEC:("CPX","abs",3),0xED:("SBC","abs",3),0xEE:("INC","abs",3),0xF0:("BEQ","rel",2),0xF1:("SBC","izy",2),
0xF5:("SBC","zpx",2),0xF6:("INC","zpx",2),0xF8:("SED","imp",1),0xF9:("SBC","aby",3),0xFD:("SBC","abx",3),
0xFE:("INC","abx",3),
}

def signed(v):
    return v - 256 if v >= 128 else v

def decode(prg, off, cpu):
    if off < 0 or off >= len(prg):
        return None
    ent = OPS.get(prg[off])
    if ent is None:
        return None
    mn, mode, n = ent
    if off + n > len(prg):
        return None
    bs = prg[off:off+n]
    operand = ""
    target = None
    if mode == "imp":
        operand = ""
    elif mode == "acc":
        operand = "A"
    elif mode == "imm":
        operand = f"#${bs[1]:02X}"
    elif mode == "zp":
        operand = f"${bs[1]:02X}"
    elif mode == "zpx":
        operand = f"${bs[1]:02X},X"
    elif mode == "zpy":
        operand = f"${bs[1]:02X},Y"
    elif mode == "izx":
        operand = f"(${bs[1]:02X},X)"
    elif mode == "izy":
        operand = f"(${bs[1]:02X}),Y"
    elif mode == "rel":
        target = cpu + 2 + signed(bs[1])
        operand = f"${target:04X}"
    else:
        target = bs[1] | (bs[2] << 8)
        if mode == "abs":
            operand = f"${target:04X}"
        elif mode == "abx":
            operand = f"${target:04X},X"
        elif mode == "aby":
            operand = f"${target:04X},Y"
        else:
            operand = f"(${target:04X})"
    return mn, mode, n, operand, target, bs

def load():
    raw = ROM.read_bytes()
    if raw[:4] != b"NES\x1a" or len(raw) != 0xA0010:
        raise SystemExit(f"unexpected ROM: size={len(raw)} header={raw[:8].hex()}")
    return raw[PRG_BASE:]

def fixed_off(cpu):
    return FIXED_PRG + (cpu - 0xC000)

def disasm_range(prg, start, end, base="fixed", bank=None):
    if base == "fixed":
        off = fixed_off(start)
    elif base == "bank":
        off = bank * 0x2000 + (start - 0x8000)
    else:
        off = start
    cpu = start
    while cpu < end:
        d = decode(prg, off, cpu)
        if d is None:
            print(f"C:${cpu:04X}  PRG ${off:06X}  {prg[off]:02X}          .byte ${prg[off]:02X}")
            off += 1
            cpu += 1
            continue
        mn, mode, n, operand, target, bs = d
        hexbs = " ".join(f"{x:02X}" for x in bs)
        print(f"C:${cpu:04X}  PRG ${off:06X}  {hexbs:<9} {mn} {operand}")
        off += n
        cpu += n

def main():
    prg = load()
    args = sys.argv[1:]
    if args and args[0] == "range":
        start = int(args[1], 16)
        end = int(args[2], 16)
        disasm_range(prg, start, end)
    elif args and args[0] == "bankrange":
        bank = int(args[1], 16)
        start = int(args[2], 16)
        end = int(args[3], 16)
        disasm_range(prg, start, end, base="bank", bank=bank)
    elif args and args[0] == "refs":
        targets = {int(x,16) for x in args[1:]}
        for off in range(len(prg)-2):
            if prg[off] in (0x20, 0x4C):
                t = prg[off+1] | (prg[off+2] << 8)
                if t in targets:
                    loc = f"C:${0xC000+(off-FIXED_PRG):04X}" if FIXED_PRG <= off < FIXED_PRG+0x4000 else f"switch bank? prg=${off:06X}"
                    print(f"PRG ${off:06X} file ${off+PRG_BASE:06X} {'JSR' if prg[off]==0x20 else 'JMP'} ${t:04X} {loc}")
    else:
        print("usage: disasm.py range START END | refs TARGET...")

if __name__ == "__main__":
    main()
