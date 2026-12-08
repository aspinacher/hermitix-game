from pathlib import Path
raw = Path(r"D:\WorkSpace\hermitix-game\.rom-research\roms\吞食天地2 诸葛孔明传.nes").read_bytes()
prg = raw[0x10:]
FIX = 0x9C000

def hx(b):
    return " ".join(f"{x:02X}" for x in b)

def bank_prg(page, cpu):
    return page * 0x2000 + (cpu - 0x8000)

def dump(tag, off, n):
    print(f"{tag} prg=${off:06X}: {hx(prg[off:off+n])}")

# H1: inline pair after JSR $C5BB at fixed $DF9E = source pointer
dump("H1 src $9400 page0E", bank_prg(0x0E, 0x9400), 64)
dump("H1 src $B800 page1E", bank_prg(0x1E, 0xB800), 64)
# H2: pointer $94DF -> record at $94E0 (page0E)
dump("H2 rec $94E0 page0E", bank_prg(0x0E, 0x94E0), 32)
dump("H2 rec $94D0 page0E", bank_prg(0x0E, 0x94D0), 48)

# fixed bank around $DFEF / $E006 pointer tables used by $DFCF
dump("fixed $DFE0", FIX + (0xDFE0 - 0xC000), 0x40)

# what lies at $D07A / $D08A inline pairs
dump("fixed $D070", FIX + (0xD070 - 0xC000), 0x24)
