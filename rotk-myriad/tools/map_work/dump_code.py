
# -*- coding: utf-8 -*-
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
prg = open(ROOT + r"\extracted\prg.bin", "rb").read()
print("=== prg[0x9DA50:0x9DA70] (expect DA50/DA60 arrays) ===")
seg = prg[0x9DA50:0x9DA70]
print(" ".join("%02X" % b for b in seg))
print("=== hexdump CPU $D8F0-$DA70 -> prg 0x9D8F0-0x9DA70 ===")
for base in range(0x9D8F0, 0x9DA70, 16):
    row = prg[base:base+16]
    print("%04X: %s" % (0xC000 + base - 0x9C000, " ".join("%02X" % b for b in row)))
