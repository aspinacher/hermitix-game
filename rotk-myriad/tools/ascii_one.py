from PIL import Image
import os, sys
DUMP = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump"
name = sys.argv[1] if len(sys.argv) > 1 else "bright_k180_nb302"
img = Image.open(os.path.join(DUMP, f"png_{name}.png")).convert("RGB")
im = img.resize((128, 60), Image.Resampling.BOX)
lines = []
for y in range(60):
    line = ""
    for x in range(128):
        r, g, b = im.getpixel((x, y))
        if r < 60 and g < 60 and b < 60: c = " "
        elif r > 180 and g > 180 and b > 180: c = "W"
        elif r > 150 and g < 100 and b < 100: c = "R"
        elif g > 120 and r < 100: c = "G"
        elif b > 120 and r < 120 and g < 120: c = "B"
        elif r > 150 and g > 100 and b < 100: c = "O"
        elif r > 120 and b > 150: c = "P"
        elif r > 150 and g > 150 and b < 120: c = "Y"
        else: c = "."
        line += c
    lines.append(line.rstrip())
out = os.path.join(DUMP, f"ascii_{name}.txt")
open(out, "w", encoding="utf-8").write("\n".join(lines))
print(out)
