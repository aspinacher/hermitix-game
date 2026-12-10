# -*- coding: utf-8 -*-
"""完整解码：char_list.txt 映射 + 文本段 -> 中文原文
验证索引映射是否正确（输出应通顺可读）
"""
import os, json, re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ROM = os.path.join(ROOT, "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
CHARLIST = os.path.join(ROOT, "reference", "char_list.txt")
OUT = os.path.join(ROOT, "extracted")
data = open(ROM, "rb").read()

# ---- 1. 解析 char_list.txt -> {idx: 汉字} ----
# 格式：每段两行：`文件偏移,十六进制字数` + `汉字串`
idx2char = {}
lines = open(CHARLIST, encoding="utf-8").read().splitlines()
i = 0
while i < len(lines):
    line = lines[i].strip()
    if not line:
        i += 1; continue
    m = re.match(r"([0-9A-Fa-f]+),([0-9A-Fa-f]+)", line)
    if not m:
        i += 1; continue
    off = int(m.group(1), 16)
    cnt = int(m.group(2), 16)
    hanzi = lines[i+1] if i+1 < len(lines) else ""
    idx0 = (off - 0x90010) // 16
    # hanzi 字符串按顺序对应 idx0, idx0+1, ...
    for k, ch in enumerate(hanzi):
        if k >= cnt: break
        idx2char[idx0 + k] = ch
    i += 2

print(f"映射条目数: {len(idx2char)}, idx 范围 {min(idx2char)}~{max(idx2char)}")

# ---- 2. 解码文本段 ----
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
        elif 0xE0 <= b <= 0xEF:
            idx = ((b-0xE0)<<8) | data[i+1]
            out.append(idx2char.get(idx, f"<{idx:03X}>")); i+=2
        elif 0x20 <= b <= 0x7E:
            out.append(chr(b)); i+=1
        else:
            out.append(f"[{b:02X}]"); i+=1
    return "".join(out)

full = {}
for name,s,e in SEGMENTS:
    txt = decode(s,e)
    full[name] = txt
    open(os.path.join(OUT,name+"_decoded.txt"),"w",encoding="utf-8").write(txt)
    print(f"\n===== {name} =====")
    print(txt[:600])

# 保存映射为 JSON（供 Godot 使用）
json.dump(idx2char, open(os.path.join(OUT,"char_map.json"),"w",encoding="utf-8"), ensure_ascii=False)
print(f"\n\nchar_map.json 已保存，{len(idx2char)} 字")
