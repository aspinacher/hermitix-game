import os, glob
from PIL import Image
DUMP = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump"
def decode_gd(path, out_png):
    data = open(path, "rb").read()
    if data[:2] != b"\xff\xfe": return None
    w = int.from_bytes(data[2:4], "big"); h = int.from_bytes(data[4:6], "big")
    raw = data[11:11 + w*h*4]
    img = Image.new("RGB", (w, h)); px = img.load()
    for i in range(w*h):
        a, r, g, b = raw[i*4:i*4+4]
        px[i % w, i // w] = (r, g, b)
    img.save(out_png)
    return img
# 采样: 前6个chg + 均匀取8个bright
files = sorted(glob.glob(os.path.join(DUMP, "a_chg*.gd")))
brights = sorted(glob.glob(os.path.join(DUMP, "a_bright*.gd")))
sample = files[:6] + brights[::len(brights)//8][:8]
for fp in sample:
    base = os.path.splitext(os.path.basename(fp))[0][2:]
    img = decode_gd(fp, os.path.join(DUMP, f"png_{base}.png"))
    if img is None: print(base, "FAIL"); continue
    colors = img.getcolors(200000)
    nonblack = sum(n for n,c in colors if c != (0,0,0))
    top = sorted(colors, key=lambda x:-x[0])[:5]
    tops = ", ".join(f"({r},{g},{b})x{n}" for n,(r,g,b) in top)
    print(f"{base}: 非黑{100*nonblack//(img.width*img.height):3d}% | {tops}")
