from pathlib import Path
raw = Path(r"D:\WorkSpace\hermitix-game\.rom-research\roms\吞食天地2 诸葛孔明传.nes").read_bytes()
prg = raw[0x10:]
FIX = 0x9C000

def hx(b):
    return " ".join(f"{x:02X}" for x in b)

def fixed(cpu, n):
    return prg[FIX + (cpu - 0xC000): FIX + (cpu - 0xC000) + n]

print("== fixed $DF30-$DF95 ==")
for base in range(0xDF30, 0xDF96, 16):
    print(f"${base:04X}: {hx(fixed(base, min(16, 0xDF96-base)))}")

print()
print("== bytes around every JSR $C5BB ==")
pat = bytes([0x20, 0xBB, 0xC5])
i = 0
while True:
    i = prg.find(pat, i)
    if i < 0:
        break
    ctx = prg[max(0, i-10):i+9]
    if i >= FIX:
        loc = f"FIXED CPU ${0xC000+i-FIX:04X}"
    else:
        unit = i // 0x2000
        loc = f"bankunit {unit:02X} CPU ${0x8000+(i%0x2000):04X}"
    print(f"PRG ${i:06X} {loc}: ...{hx(ctx)}...")
    print(f"    after-call bytes = {hx(prg[i+3:i+9])}")
    i += 1
