#!/usr/bin/env python
"""CL-35 转录：full_map.csv（FC NT hex）→ xuzhou_palace.json（引擎字符网格）。

数据驱动：映射表/裁切窗/事件点位全部读 cl35_tilemap.json（与档案 §6/§7/§8 一致），
脚本本身不含任何业务常量。全瓦片覆盖强制校验（有未登记瓦片=硬失败），
通行性守恒校验（FC 阻断族 → 引擎 blocked 字符），并用引擎自带瓦片贴图渲染
转录结果供结构目检。
"""
import csv, json, os, sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "out", "cl35_map", "full_map.csv")
CFG = os.path.join(HERE, "cl35_tilemap.json")
OUT_JSON = os.path.join(HERE, "..", "..", "rotk-myriad", "data", "maps", "xuzhou_palace.json")
TILES_JSON = os.path.join(HERE, "..", "..", "rotk-myriad", "data", "assets", "tiles.json")
RENDER = os.path.join(HERE, "out", "cl35_map", "engine_grid_render.png")

def main():
    cfg = json.load(open(CFG, encoding="utf-8"))
    fc_blocked = set(cfg["fcBlocked"])
    rows = list(csv.reader(open(SRC, encoding="utf-8")))
    assert all(len(r) == 32 for r in rows) and len(rows) == 60, "源图须为 60x32"
    mapping = cfg["mapping"]
    cr = cfg["crop"]
    r0, r1, c0, c1 = cr["rowStart"], cr["rowEnd"], cr["colStart"], cr["colEnd"]

    # 1) 全瓦片覆盖强制校验
    used = Counter(rows[r][c] for r in range(r0, r1 + 1) for c in range(c0, c1 + 1))
    unknown = sorted(t for t in used if t not in mapping)
    if unknown:
        print("FATAL 未登记瓦片:", unknown); sys.exit(1)

    # 2) 转录
    grid = ["".join(mapping[rows[r][c]] for c in range(c0, c1 + 1)) for r in range(r0, r1 + 1)]
    h, w = len(grid), len(grid[0])
    assert all(len(g) == w for g in grid), "行宽不一致"
    print("网格: %d 行 x %d 列（裁窗 M%d-M%d cols%d-%d）" % (h, w, r0, r1, c0, c1))

    # 3) 引擎字符普查 + tiles.json 登记校验（死链门禁预演）
    tiles_def = {t["tile"]: t for t in json.load(open(TILES_JSON, encoding="utf-8"))}
    eng = Counter("".join(grid))
    for ch in sorted(eng):
        d = tiles_def.get(ch)
        if d is None:
            print("FATAL 字符未登记 tiles.json:", repr(ch)); sys.exit(1)
        print("  %r x%4d  %-8s blocked=%s" % (ch, eng[ch], d["name"], d["blocked"]))

    # 4) 通行性守恒：逐格比对 FC 阻断族 vs 引擎 blocked
    bad = []
    for r in range(r0, r1 + 1):
        for c in range(c0, c1 + 1):
            fc_tile = rows[r][c]
            eng_ch = grid[r - r0][c - c0]
            fc_b = fc_tile in fc_blocked
            en_b = tiles_def[eng_ch]["blocked"]
            if fc_b != en_b:
                bad.append((r, c, fc_tile, eng_ch, fc_b, en_b))
    if bad:
        print("FATAL 通行性不符 %d 格，例:" % len(bad), bad[:10]); sys.exit(1)
    print("通行性守恒: %d 格全部一致（FC 阻断族 ↔ 引擎 blocked）" % (h * w))

    # 5) 写出 xuzhou_palace.json
    p = cfg["points"]
    doc = {
        "id": "xuzhou_palace",
        "name": "徐州宫殿下",
        "isWorld": False,
        "view": {"zoom": 1.5},
        "w": w, "h": h,
        "tiles": grid,
        "spawn": p["spawn"],
        "npcs": p["npcs"],
        "exits": p["exits"],
        "triggers": [p["trigger"]],
        "encounters": [],
    }
    old = json.load(open(OUT_JSON, encoding="utf-8"))
    assert old["w"] != w or old["h"] != h, "目标图与现况相同？——拒绝空转写入"
    json.dump(doc, open(OUT_JSON, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("已写出:", os.path.normpath(OUT_JSON), "（%dx%d，旧 %dx%d）" % (w, h, old["w"], old["h"]))

    # 6) 引擎贴图渲染（结构目检）：全图 24px/格 + 御座区/南通道 90px/格（zoom1.5 有效格）
    try:
        render(grid, tiles_def, os.path.join(HERE, "..", "..", "rotk-myriad", "assets", "tiles"), RENDER)
        print("渲染:", os.path.normpath(RENDER))
    except Exception as e:
        print("渲染跳过:", e)

def render(grid, tiles_def, tile_dir, out):
    from PIL import Image
    cache = {}
    def tile(ch):
        if ch not in cache:
            im = Image.open(os.path.join(tile_dir, tiles_def[ch]["path"].split("/")[-1])).convert("RGB")
            cache[ch] = im.resize((60, 60), Image.NEAREST) if im.size != (60, 60) else im
        return cache[ch]
    s = 24
    im = Image.new("RGB", (len(grid[0]) * s, len(grid) * s))
    for y, row in enumerate(grid):
        for x, ch in enumerate(row):
            im.paste(tile(ch).resize((s, s), Image.NEAREST), (x * s, y * s))
    im.save(out)
    # 御座区 rows10-20 cols4-24 与南通道 rows53-57 cols8-21 各 90px/格放大
    for name, (y0, y1, x0, x1) in {"dais": (8, 20, 4, 24), "gate": (53, 58, 8, 21)}.items():
        z = 90
        sub = im.crop((x0 * s, y0 * s, x1 * s, y1 * s)).resize(((x1 - x0) * z, (y1 - y0) * z), Image.NEAREST)
        sub.save(out.replace(".png", "_%s.png" % name))

if __name__ == "__main__":
    main()