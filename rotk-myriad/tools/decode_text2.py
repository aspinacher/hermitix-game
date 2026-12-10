# -*- coding: utf-8 -*-
"""修正版解码：正确编码前缀是 0xDF（非 0xE0）
编码格式：[(idx>>8)+0xDF] [idx&0xFF]，即 idx = ((b-0xDF)<<8)|next
参考 champyen msg_dump.c: tab_ofs = ((msg - 0xDF) << 8) | rom_data[++i]
"""
import os, json, re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ROM = os.path.join(ROOT, "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
CHARLIST = os.path.join(ROOT, "reference", "char_list.txt")
OUT = os.path.join(ROOT, "extracted")
data = open(ROM, "rb").read()

# 1. char_list -> idx2char
idx2char = {}
lines = open(CHARLIST, encoding="utf-8").read().splitlines()
i = 0
while i < len(lines):
    m = re.match(r"([0-9A-Fa-f]+),([0-9A-Fa-f]+)", lines[i].strip())
    if m:
        off = int(m.group(1),16); cnt = int(m.group(2),16)
        hanzi = lines[i+1] if i+1 < len(lines) else ""
        idx0 = (off-0x90010)//16
        for k,ch in enumerate(hanzi):
            if k<cnt: idx2char[idx0+k]=ch
        i += 2
    else:
        i += 1
print(f"映射条目: {len(idx2char)}, idx {min(idx2char)}~{max(idx2char)}")

SEGMENTS = [
    ("msg1",0x54410,0x56C10),("msg2",0x58410,0x592D8),("msg3",0x5C410,0x5D51B),
    ("msg4",0x60410,0x61BF6),("msg5",0x80410,0x81185),("msg6",0x84410,0x86E1B),
    ("msg7",0x88410,0x8A0D5),("msg8",0x8C410,0x8D779),
]

def decode(start, end):
    out=[]; i=start
    while i < end:
        b = data[i]
        if b == 0x00:
            out.append("\n"); break
        elif b == 0xFF:
            out.append("\n"); i+=1
        elif b >= 0xF0:
            out.append(f"[{b:02X}]"); i+=1
        elif 0xDF <= b <= 0xEF:      # 双字节，前缀 0xDF
            idx = ((b-0xDF)<<8) | data[i+1]
            out.append(idx2char.get(idx, f"<{idx:03X}>")); i+=2
        elif 0x20 <= b <= 0x7E:
            out.append(chr(b)); i+=1
        else:
            out.append(f"[{b:02X}]"); i+=1
    return "".join(out)

for name,s,e in SEGMENTS:
    txt = decode(s,e)
    open(os.path.join(OUT,name+"_decoded.txt"),"w",encoding="utf-8").write(txt)
    print(f"\n===== {name} =====")
    print(txt[:500])
