# -*- coding: utf-8 -*-
"""批量解码 playthrough 采集的 GD 帧 → PNG + ASCII 摘要 + CHR 差异统计。"""
import os, glob, hashlib
from PIL import Image

DUMP = os.path.join(os.path.dirname(__file__), "dump")

def decode_gd(path, out_png):
    data = open(path, "rb").read()
    if data[:2] != b"\xff\xfe":
        return None
    w = int.from_bytes(data[2:4], "big"); h = int.from_bytes(data[4:6], "big")
    raw = data[11:11 + w*h*4]
    img = Image.new("RGB", (w, h))
    px = img.load()
    for i in range(w*h):
        a, r, g, b = raw[i*4:i*4+4]
        px[i % w, i // w] = (r, g, b)
    img.save(out_png)
    return img

def ascii_lines(img, cols=96, rows=32):
    im = img.resize((cols, rows), Image.Resampling.BOX)
    palette = {}
    def key(c):
        # 量化到 3bit/通道
        return (c[0]//64, c[1]//64, c[2]//64)
    chars = ".letcwmorkgb"  # 按亮度粗排
    lines = []
    for y in range(rows):
        line = ""
        for x in range(cols):
            c = im.getpixel((x, y))
            k = key(c)
            if k not in palette:
                palette[k] = chars[len(palette) % len(chars)]
            line += palette[k]
        lines.append(line.rstrip())
    return "\n".join(lines), palette

# 找所有帧
frames = sorted(glob.glob(os.path.join(DUMP, "f_*.gd")))
summary = []
for fp in frames:
    base = os.path.splitext(os.path.basename(fp))[0][2:]
    png = os.path.join(DUMP, f"png_{base}.png")
    img = decode_gd(fp, png)
    if img is None:
        summary.append(f"{base}: DECODE FAIL")
        continue
    txt, pal = ascii_lines(img)
    open(os.path.join(DUMP, f"txt_{base}.txt"), "w", encoding="utf-8").write(txt)
    # 非黑像素率
    colors = img.getcolors(200000)
    nonblack = sum(n for n, c in colors if c != (0,0,0))
    total = img.width * img.height
    # CHR 哈希
    chr_path = os.path.join(DUMP, f"c_{base}.bin")
    chr_hash = ""
    if os.path.exists(chr_path):
        chr_hash = hashlib.md5(open(chr_path, "rb").read()).hexdigest()[:8]
    summary.append(f"{base}: 非黑{100*nonblack//total:3d}% chr={chr_hash}")

print("\n".join(summary))
