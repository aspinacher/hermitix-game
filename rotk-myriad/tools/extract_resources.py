# -*- coding: utf-8 -*-
"""吞食天地2 复刻版 ROM 资源提取（修正版）
关键修正：champyen 项目所有地址(0x90010/0x54410...)均为 .nes 文件内绝对偏移，
必须用含 16 字节 header 的完整 data 数组，而非 prg 切片。
"""
import os
from collections import Counter
from PIL import Image

ROM = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "tmp", "吞食天地2 诸葛孔明传复刻版.nes"))
OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "extracted"))
os.makedirs(OUT, exist_ok=True)
data = open(ROM, "rb").read()          # 完整文件，含 header
prg = data[16:16+655360]               # 仅 PRG（用于切 bank）

# ---- 1. 切 bank（PRG 正确切片）----
for i in range(40):
    open(os.path.join(OUT, f"bank_{i:02d}.bin"), "wb").write(prg[i*16384:(i+1)*16384])

# ---- 2. 字库 @0x90010（文件偏移），8x16，每字 16 字节 ----
FONT = 0x90010
def render_font_16(path, n_tiles, cols=40):
    tw, th = 8, 16
    rows = (n_tiles + cols - 1) // cols
    img = Image.new("RGB", (cols*tw, rows*th), (0,0,0))
    for t in range(n_tiles):
        off = FONT + t*16
        for r in range(16):
            b = data[off+r]
            for c in range(8):
                if b & (0x80>>c):
                    img.putpixel(((t%cols)*tw+c, (t//cols)*th+r), (255,255,255))
    img.save(path); print("rendered", os.path.basename(path))

render_font_16(os.path.join(OUT, "font_8x16.png"), 4096, cols=64)

# ---- 3. 文本段解码（文件偏移）----
SEGMENTS = [
    ("msg1",0x54410,0x56C10),("msg2",0x58410,0x592D8),("msg3",0x5C410,0x5D51B),
    ("msg4",0x60410,0x61BF6),("msg5",0x80410,0x81185),("msg6",0x84410,0x86E1B),
    ("msg7",0x88410,0x8A0D5),("msg8",0x8C410,0x8D779),
]

def decode_rom(start, end):
    out=[]; i=start
    while i < end:
        b = data[i]
        if b == 0x00: out.append("\n[END]"); break
        elif b == 0xFF: out.append("<NL>"); i+=1
        elif b >= 0xF0: out.append(f"<{b:02X}>"); i+=1
        elif 0xE0 <= b <= 0xEF:
            idx = ((b-0xE0)<<8) | data[i+1]
            out.append(f"#{idx:03X}#"); i+=2
        elif 0x20 <= b <= 0x7E: out.append(chr(b)); i+=1
        else: out.append(f"<{b:02X}>"); i+=1
    return "".join(out)

for name,s,e in SEGMENTS:
    txt = decode_rom(s,e)
    open(os.path.join(OUT,name+".txt"),"w",encoding="utf-8").write(txt)
    print(f"{name}: {txt[:100]}")

# ---- 4. 汉字索引与字符映射（需字库→汉字的对照表，本阶段先导出索引序列）----
pref = Counter(); max_idx=0
all_idx = set()
for _,s,e in SEGMENTS:
    i=s
    while i<e:
        b=data[i]
        if 0xE0<=b<=0xEF:
            pref[b]+=1; idx=((b-0xE0)<<8)|data[i+1]
            max_idx=max(max_idx,idx); all_idx.add(idx); i+=2
        elif b==0: break
        else: i+=1
print(f"\n前缀分布: {dict(sorted(pref.items()))}")
print(f"不同汉字数: {len(all_idx)}, 索引范围 0~{max_idx:#x}")

# ---- 5. 图块(CHR)定位：bank 低熵区详细扫描 ----
print("\n=== bank tile 特征（16B 块去重，1024 块）===")
for b in range(40):
    base=b*16384
    seen=set(bytes(prg[base+o:base+o+16]) for o in range(0,16384,16))
    if len(seen) < 600:
        print(f"  bank {b:2d}: 去重块={len(seen)}  (疑似图块/字库数据)")
print("done")
