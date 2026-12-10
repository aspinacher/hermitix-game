# -*- coding: utf-8 -*-
"""分析 tstd2 地图 PNG 并切片出第一章区域
地图 6656x5280 (416x330 tile, 16px/tile)
data.js 里的坐标(x,y)应对应此图的像素坐标
第一章场景（楼桑村/桃园等）位于地图何处？根据 data.js 里"新野城"(3224,2010)、
"博望坡"(2967,2339)等，第一章应围绕这些坐标。
"""
import os
from PIL import Image
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
src = os.path.join(ROOT, "reference", "tstd2", "map.png")
OUT = os.path.join(ROOT, "game", "assets")
os.makedirs(OUT, exist_ok=True)
img = Image.open(src).convert("RGB")
W, H = img.size
print(f"地图: {W}x{H}")

# 地图坐标验证：data.js 里"成都"(374,2347) 应在图左侧
# 采样几个已知点周围的颜色分布
for name, x, y in [("成都",374,2347), ("新野城",3224,2010), ("博望坡",2967,2339), ("徐州",4629,1659)]:
    if x < W and y < H:
        px = img.getpixel((x,y))
        print(f"  {name} @({x},{y}) = RGB{px}")

# 第一章范围：桃园结义→楼桑村→讨伐黄巾→...→新野/博望坡
# 按攻略第一章主要是河北/中原，即地图中上部偏右区域
# 先切片示例：新野城周边 (2967-300, 2339-200) 起 600x480（约一屏多一点）
regions = {
    "chapter1_xinye": (2800, 1800, 3600, 2600),   # 新野/博望坡区域 800x800
    "chapter1_start": (3000, 1900, 3560, 2500),   # 起始区域 560x600
}
for name, box in regions.items():
    crop = img.crop(box)
    p = os.path.join(OUT, name + ".png")
    crop.save(p)
    print(f"  {name}: crop{box} -> {crop.size} -> {p}")

# 整体缩略图（供查看）
thumb = img.copy()
thumb.thumbnail((1024, 800))
thumb.save(os.path.join(ROOT, "reference", "tstd2", "map_thumb.png"))
print("  map_thumb.png saved")
