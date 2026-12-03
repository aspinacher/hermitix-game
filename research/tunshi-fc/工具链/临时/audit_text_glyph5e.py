# B4 收口：0x5E 字形位图重渲（TL/BL/TR/BR 四象限 2bpp ASCII 化）供目视终裁
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

raw = open(romcfg.resolve_rom('original'),"rb").read()
base = 0x1D810 + 0x5E*32   # 主字库 PRG 偏移；文件偏移 = PRG+0x10
def render(b):
    out=[]
    for row in range(8):
        p0=b[row]; p1=b[8+row]
        line="".join(".#*o"[((p1>>(7-x))&1)*2+((p0>>(7-x))&1)] for x in range(8))
        out.append(line)
    return out
tiles = [raw[base+i*16: base+i*16+16] for i in range(4)]
names=["TL(艹区)","BL","TR","BR"]
for n,t in zip(names,tiles):
    print("--",n,"--")
    for line in render(t): print("  "+line)
