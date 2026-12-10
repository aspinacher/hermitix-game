# -*- coding: utf-8 -*-
"""吞食天地2 诸葛孔明传复刻版 ROM 结构探测脚本
只读分析，不改动 ROM。
"""
import sys, struct, os

ROM = os.path.join(os.path.dirname(__file__), "..", "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
ROM = os.path.abspath(ROM)

def main():
    with open(ROM, "rb") as f:
        data = f.read()
    print(f"ROM: {ROM}")
    print(f"Total bytes: {len(data)}")
    assert data[0:4] == b"NES\x1a", "不是 iNES 文件头"

    prg_banks = data[4]
    chr_banks = data[5]
    flags6 = data[6]
    flags7 = data[7]
    flags8 = data[8]
    flags9 = data[9]
    mapper = ((flags6 >> 4) & 0xF) | ((flags7 >> 4) << 4)
    four_screen = bool(flags6 & 0x08)
    battery = bool(flags6 & 0x02)
    trainer = bool(flags6 & 0x04)
    mirroring = "four-screen" if four_screen else ("vertical" if flags6 & 1 else "horizontal")

    print(f"PRG banks (16KB): {prg_banks} -> {prg_banks*16384} bytes")
    print(f"CHR banks (8KB): {chr_banks} -> {chr_banks*8192} bytes")
    print(f"Mapper: {mapper}")
    print(f"Flags6=0x{flags6:02X} Flags7=0x{flags7:02X} Flags8=0x{flags8:02X} Flags9=0x{flags9:02X}")
    print(f"Mirroring: {mirroring}  Battery(存档): {battery}  Trainer: {trainer}")
    print(f"PRG-RAM flags (flags8): {flags8}")

    # 布局偏移
    header = 16
    trainer_sz = 512 if trainer else 0
    prg_off = header + trainer_sz
    prg_size = prg_banks * 16384
    chr_off = prg_off + prg_size
    chr_size = chr_banks * 8192
    print(f"\nLayout: header=16 trainer={trainer_sz} PRG@{prg_off} size={prg_size} CHR@{chr_off} size={chr_size}")

    prg = data[prg_off:prg_off+prg_size]

    # CPU 中断向量位于固定 bank 末尾（$FFFA-$FFFF，mapper 固定最后 16KB 映射到 $C000-$FFFF）
    last_bank = prg[-16384:]
    nmi   = struct.unpack("<H", last_bank[0x3FFA:0x3FFC])[0]
    reset = struct.unpack("<H", last_bank[0x3FFC:0x3FFE])[0]
    irq   = struct.unpack("<H", last_bank[0x3FFE:0x4000])[0]
    print(f"\nCPU vectors (in fixed last bank $C000-$FFFF):")
    print(f"  NMI   = ${nmi:04X}")
    print(f"  RESET = ${reset:04X}")
    print(f"  IRQ   = ${irq:04X}")

    # 各 PRG bank 的熵值粗扫（区分代码/图块/文本区）
    print(f"\nPRG bank entropy (per 16KB bank):")
    for i in range(prg_banks):
        bank = prg[i*16384:(i+1)*16384]
        # 简易字节频次熵
        freq = [0]*256
        for b in bank:
            freq[b] += 1
        import math
        ent = 0.0
        for c in freq:
            if c:
                p = c/16384.0
                ent -= p*math.log2(p)
        print(f"  bank {i:2d}: entropy={ent:5.2f}")

if __name__ == "__main__":
    main()
