"""Find all writes to $49 (STA $49 = 85 49) and to $43/$44 in mapper98 ROM."""
from pathlib import Path
raw = Path(r"D:\WorkSpace\hermitix-game\.rom-research\roms\吞食天地2 诸葛孔明传.nes").read_bytes()
prg = raw[0x10:]
FIXED = 0x9C000

def loc(off):
    if off >= FIXED:
        return f"FIXED CPU ${0xC000+off-FIXED:04X}", 0xC000+off-FIXED
    unit = off // 0x2000
    return f"bankunit {unit:02X} CPU ${0x8000+(off%0x2000):04X}", 0x8000+(off%0x2000)

for pat, nm in [(bytes([0x85,0x49]), "STA $49"), (bytes([0x85,0x43]), "STA $43"), (bytes([0x8D,0x19,0x66]),"STA $6619")]:
    print("===", nm)
    i = 0
    while True:
        i = prg.find(pat, i)
        if i < 0:
            break
        l, cpu = loc(i)
        ctx = prg[max(0,i-8):i+10]
        print(f"  PRG ${i:06X} {l:<28} ctx={ctx.hex(' ')}")
        i += 1
