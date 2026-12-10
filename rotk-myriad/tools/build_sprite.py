# -*- coding: utf-8 -*-
"""从肤色 tile 候选中合成玩家精灵：
角色通常是 2 个 tile 宽(16px) x 2 个 tile 高(32px)。
找连续含肤色的 2x2 tile 块，裁出作为角色精灵。
"""
import os
from PIL import Image
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = os.path.join(ROOT, "reference", "tstd2", "map.png")
SPR = os.path.join(ROOT, "extracted", "sprites")
OUT = os.path.join(ROOT, "game", "assets")
img = Image.open(SRC).convert("RGB")
SKIN = (255, 216, 160)

cands = []
for fn in os.listdir(SPR):
    if "_skin" in fn and fn.endswith(".png"):
        parts = fn.replace(".png","").split("_")
        # name_tx_ty_skinN
        tx, ty = int(parts[-3]), int(parts[-2])
        cands.append((tx, ty, fn))
cands.sort()
print(f"候选 tile: {len(cands)}")

# 找 2x2 连续块（tx,ty 相差 16）
blocks = []
coordset = {(x,y) for x,y,_ in cands}
for x,y,_ in cands:
    if (x+16,y) in coordset and (x,y+16) in coordset and (x+16,y+16) in coordset:
        blocks.append((x,y))
print(f"2x2 连续肤色块: {blocks}")

# 如果没有完整2x2，退而求其次：用单个肤色 tile 扩大到 16x32
if not blocks and cands:
    x,y,_ = cands[0]
    # 裁 16x32（上下各扩展）
    crop = img.crop((x, y-16, x+16, y+16))
    crop.save(os.path.join(OUT, "player_sprite.png"))
    print(f"用单 tile 扩展裁出 player_sprite.png @({x},{y})")
elif blocks:
    x,y = blocks[0]
    crop = img.crop((x, y, x+32, y+32))
    crop.save(os.path.join(OUT, "player_sprite.png"))
    print(f"2x2 块裁出 player_sprite.png @({x},{y}) 32x32")

# 同时导出所有候选的拼图（供人工挑）
if cands:
    sheet = Image.new("RGB", (len(cands)*16, 32), (0,0,0))
    for i,(x,y,_) in enumerate(cands):
        t = img.crop((x,y,x+16,y+16))
        sheet.paste(t, (i*16, 0))
        # 下方放大 2x
        t2 = t.resize((32,32), Image.NEAREST)
        sheet.paste(t2, (i*16, 16))  # 会重叠，但能看
    sheet.save(os.path.join(SPR, "candidates_sheet.png"))
    print("candidates_sheet.png 已导出")
