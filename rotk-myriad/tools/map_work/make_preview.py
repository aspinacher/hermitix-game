
# -*- coding: utf-8 -*-
import os
from PIL import Image
ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
W = os.path.join(ROOT, "tools", "map_work")
im = Image.open(os.path.join(W, "world_map_render.png"))
pv = im.convert("RGB").resize((2048, 512), Image.BOX)
pv.save(os.path.join(W, "world_map_preview.png"))
print("preview saved 2048x512")
