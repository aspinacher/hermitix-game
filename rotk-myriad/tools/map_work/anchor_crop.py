
# -*- coding: utf-8 -*-
import os
from PIL import Image, ImageDraw, ImageFont
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
W = os.path.join(ROOT, "tools", "map_work")

ref = Image.open(os.path.join(ROOT, "reference", "tstd2", "map.png")).convert("RGB")
romA = Image.open(os.path.join(W, "world_map_render.png")).convert("RGB")     # extractor model (g=0/7)
romB = Image.open(os.path.join(W, "world_map_render_g2.png")).convert("RGB")  # inferred-group model

# anchors: name -> (tstd2 x, y)
AN = {"xuzhou": (4629, 1659), "luoyang": (4086, 1706), "chengdu": (374, 2347),
      "japan": (6234, 2000), "changsha": (2966, 4381)}
HALF_T = 300   # tstd2 half-window px
try:
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
except Exception:
    font = ImageFont.load_default()

def rom_xy(x, y):
    return int(x / 6656 * 16384), int(y / 5280 * 4096)

rows = []
for name, (tx, ty) in AN.items():
    t = ref.crop((max(0, tx-HALF_T), max(0, ty-HALF_T), min(6656, tx+HALF_T), min(5280, ty+HALF_T)))
    rx, ry = rom_xy(tx, ty)
    # geographic-extent-matched rom window
    rw = int(HALF_T*2/6656*16384); rh = int(HALF_T*2/5280*4096)
    ra = romA.crop((max(0, rx-rw//2), max(0, ry-rh//2), min(16384, rx+rw//2), min(4096, ry+rh//2)))
    rb = romB.crop((max(0, rx-rw//2), max(0, ry-rh//2), min(16384, rx+rw//2), min(4096, ry+rh//2)))
    # scale rom crops to height 300 for display
    ra_d = ra.resize((max(1, int(ra.width * 300 / ra.height)), 300), Image.NEAREST)
    rb_d = rb.resize((max(1, int(rb.width * 300 / rb.height)), 300), Image.NEAREST)
    t_d = t.resize((300, int(t.height*300/t.width)), Image.NEAREST)
    wid = t_d.width + ra_d.width + rb_d.width + 20
    row = Image.new("RGB", (wid, 330), (30, 30, 30))
    row.paste(t_d, (0, 25)); row.paste(ra_d, (t_d.width+10, 25)); row.paste(rb_d, (t_d.width+ra_d.width+20, 25))
    d = ImageDraw.Draw(row)
    d.text((4, 2), "%s | tstd2 | ROM-A(ext) | ROM-B(inferred)" % name, fill=(255, 255, 0), font=font)
    rows.append(row)
tot_w = max(r.width for r in rows)
tot_h = sum(r.height for r in rows)
cv = Image.new("RGB", (tot_w, tot_h), (30, 30, 30))
y = 0
for r in rows:
    cv.paste(r, (0, y)); y += r.height
cv.save(os.path.join(W, "anchor_compare.png"))
print("saved anchor_compare.png", cv.size)
# also raw 1:1 crop of ROM-A at xuzhou for close look
rx, ry = rom_xy(4629, 1659)
romA.crop((rx-512, ry-384, rx+512, ry+384)).save(os.path.join(W, "romA_xuzhou_1to1.png"))
ref.crop((4629-210, 1659-384, 4629+210, 1659+384)).save(os.path.join(W, "ref_xuzhou_crop.png"))
print("saved xuzhou 1:1 crops; rom center cell = (%.1f, %.1f)" % (rx/128, ry/128))
