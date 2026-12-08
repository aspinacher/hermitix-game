from pathlib import Path
raw = Path(r"D:\WorkSpace\hermitix-game\.rom-research\roms\吞食天地2 诸葛孔明传.nes").read_bytes()
prg = raw[0x10:]
FIX = 0x9C000

def hexdump(tag, prg_off, n):
    b = prg[prg_off:prg_off+n]
    print(f"{tag} prg={prg_off:06X} file={prg_off+0x10:06X}: " + " ".join(f"{x:02X}" for x in b))

hexdump("C4B5 ", FIX + (0xC4B5-0xC000), 0x4C)
hexdump("C5B2 ", FIX + (0xC5B2-0xC000), 0xC0)
hexdump("DF93 ", FIX + (0xDF93-0xC000), 0x38)
hexdump("DFA6 ", FIX + (0xDFA6-0xC000), 0x24)
hexdump("D050 ", FIX + (0xD050-0xC000), 0x48)
