import os
from PIL import Image

fb_dir = ".rom-research/fb"
out_dir = ".rom-research/fb_png"
os.makedirs(out_dir, exist_ok=True)

count = 0
for f in sorted(os.listdir(fb_dir)):
    if not f.startswith("fb_") or not f.endswith(".raw"):
        continue
    path = os.path.join(fb_dir, f)
    raw = open(path, "rb").read()
    # RGB565: 2 bytes per pixel, 256x240 = 122880 bytes
    expected = 256 * 240 * 2
    if len(raw) < expected:
        continue
    img = Image.new("RGB", (256, 240))
    px = img.load()
    for y in range(240):
        for x in range(256):
            off = (y * 256 + x) * 2
            pixel = int.from_bytes(raw[off:off+2], "little")
            r = ((pixel >> 11) & 0x1F) << 3
            g = ((pixel >> 5) & 0x3F) << 2
            b = (pixel & 0x1F) << 3
            px[x, y] = (r, g, b)
    out = os.path.join(out_dir, f.replace(".raw", ".png"))
    img.save(out)
    count += 1
    print(f"  {f} -> {out}")

print("Converted", count, "frames")