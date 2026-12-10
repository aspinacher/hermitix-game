from PIL import Image
import os
DUMP = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump"
# 全分辨率 256 宽, 逐行
img = Image.open(os.path.join(DUMP, "i_step5.png")).convert("RGB")
lines = []
for y in range(0, 240, 4):
    line = ""
    for x in range(0, 256, 2):
        r, g, b = img.getpixel((x, y))
        if r < 60 and g < 60 and b < 60: c = " "
        elif r > 180 and g > 180 and b > 180: c = "#"
        elif r > 100 and g > 100 and b > 100: c = "+"
        elif r > 60 or g > 60 or b > 60: c = "."
        else: c = " "
        line += c
    if line.strip():
        lines.append(f"{y:3d} {line}")
open(os.path.join(DUMP, "i_step5_hires.txt"), "w", encoding="utf-8").write("\n".join(lines))
print("ok")
