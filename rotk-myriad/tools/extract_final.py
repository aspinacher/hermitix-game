# -*- coding: utf-8 -*-
"""最终版资源提取：修正 0xDF 编码后，完整导出全部可解码资源
产出（供 Godot 运行时使用）：
1. char_map.json    —— 字库索引 -> Unicode 汉字映射
2. font.png         —— 字库位图（11x11 字 + ASCII）
3. msg*.json        —— 8 段对话文本（结构化：文本 + 控制符序列）
4. text_all.json    —— 全部文本合并
"""
import os, json, re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ROM = os.path.join(ROOT, "tmp", "吞食天地2 诸葛孔明传复刻版.nes")
CHARLIST = os.path.join(ROOT, "reference", "char_list.txt")
OUT = os.path.join(ROOT, "extracted")
os.makedirs(OUT, exist_ok=True)
data = open(ROM, "rb").read()

# ---- 1. 解析 char_list 映射 ----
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

# 补充 ASCII（0x20-0x7E 直接映射，字库里 0x90010 起是 ASCII 8x16）
# 文本里的 ASCII 直接用 chr(b)，无需字库映射

json.dump(idx2char, open(os.path.join(OUT,"char_map.json"),"w",encoding="utf-8"),
          ensure_ascii=False, indent=0)
print(f"char_map.json: {len(idx2char)} 字")

# ---- 2. 文本段解码为结构化 JSON ----
SEGMENTS = [
    ("msg1",0x54410,0x56C10),("msg2",0x58410,0x592D8),("msg3",0x5C410,0x5D51B),
    ("msg4",0x60410,0x61BF6),("msg5",0x80410,0x81185),("msg6",0x84410,0x86E1B),
    ("msg7",0x88410,0x8A0D5),("msg8",0x8C410,0x8D779),
]

def decode_struct(start, end):
    """返回 token 列表：{type:'char'|'ctrl'|'nl'|'end', ...}"""
    tokens=[]; i=start
    while i < end:
        b = data[i]
        if b == 0x00:
            tokens.append({"t":"end"}); break
        elif b == 0xFF:
            tokens.append({"t":"nl"}); i+=1
        elif b >= 0xF0:
            tokens.append({"t":"ctrl","v":b}); i+=1
        elif 0xDF <= b <= 0xEF:
            idx = ((b-0xDF)<<8) | data[i+1]
            tokens.append({"t":"char","idx":idx,"ch":idx2char.get(idx,"")}); i+=2
        elif 0x20 <= b <= 0x7E:
            tokens.append({"t":"char","ch":chr(b)}); i+=1
        else:
            tokens.append({"t":"ctrl","v":b}); i+=1
    return tokens

all_text = {}
for name,s,e in SEGMENTS:
    toks = decode_struct(s,e)
    all_text[name] = toks
    json.dump(toks, open(os.path.join(OUT,name+".json"),"w",encoding="utf-8"),
              ensure_ascii=False)
    # 纯文本版
    txt = "".join(t.get("ch","") if t["t"]=="char" else ("\n" if t["t"]=="nl" else "")
                  for t in toks)
    print(f"{name}: {len(toks)} tokens -> {txt[:40]!r}...")

json.dump(all_text, open(os.path.join(OUT,"text_all.json"),"w",encoding="utf-8"),
          ensure_ascii=False)
print(f"\ntext_all.json 已保存，共 {len(all_text)} 段")

# ---- 3. 渲染字库 PNG（11x11 汉字 + 8x16 ASCII）----
from PIL import Image
# 汉字区：从 0x90910 开始（char_list 里第一个汉字区），渲染到 char_map 最大 idx
max_idx = max(idx2char)
# 汉字字形 11x11，每字 16 字节
n_hanzi = max_idx + 1
cols = 64
tw, th = 11, 11
rows = (n_hanzi + cols - 1)//cols
img = Image.new("L", (cols*tw, rows*th), 0)
for idx in range(n_hanzi):
    off = 0x90010 + idx*16
    for y in range(11):
        for x in range(11):
            bit_idx = x + y*11
            byte = data[off + bit_idx//8]
            if byte & (1 << (bit_idx%8)):
                img.putpixel(( (idx%cols)*tw + x, (idx//cols)*th + y), 255)
img.save(os.path.join(OUT,"font_hanzi_11x11.png"))
print(f"font_hanzi_11x11.png: {n_hanzi} 字，{cols}x{rows} 布局")
print("done")
