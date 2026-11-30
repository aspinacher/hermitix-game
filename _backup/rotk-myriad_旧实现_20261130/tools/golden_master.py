#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Golden Master 台账（体检 G5·判据 visual-verifier/检查方法 §6）。

基准帧注册 + 8x8 cell 网格哈希 diff——复刻还原度与视觉回归的例行比对工具。
与 ROM解析.md §6.3 同款 cell 哈希思路；与 libretro_runner 采帧 / ShotFlow 截图衔接。

用法（cwd=rotk-myriad/，python=DSH 捆绑版）:
  python tools/golden_master.py save   <png> <场景名>            # 注册基准帧
  python tools/golden_master.py check  <png> <场景名> [--tol 0.02] # 对基准 diff
  python tools/golden_master.py list                              # 台账清单

判级: 差异率<=tol → PASS(exit 0)；>tol → FAIL(exit 1)；尺寸不一致/无基准 → ERROR(exit 2)。
基准存放 screenshots/golden/（入库）；manifest.json 记录 sha256 与注册时间。
"""
import sys, os, json, hashlib, argparse
from datetime import datetime

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GOLDEN_DIR = os.path.join(ROOT, "screenshots", "golden")
MANIFEST = os.path.join(GOLDEN_DIR, "manifest.json")
CELL = 8
# 量化档位：每通道 16 级（防编码器/截图器 ±1 抖动误报）
QUANT = 16


def _load_manifest():
    if os.path.exists(MANIFEST):
        with open(MANIFEST, "r", encoding="utf-8") as f:
            return json.load(f)
    return {}


def _save_manifest(m):
    os.makedirs(GOLDEN_DIR, exist_ok=True)
    with open(MANIFEST, "w", encoding="utf-8") as f:
        json.dump(m, f, ensure_ascii=False, indent=2)


def _sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 16), b""):
            h.update(chunk)
    return h.hexdigest()


def _cell_sig(img):
    """8x8 cell 量化签名网格：返回 (cols, rows, [sig...])。"""
    rgb = img.convert("RGB")
    w, h = rgb.size
    cols, rows = w // CELL, h // CELL
    px = rgb.load()
    sigs = []
    for cy in range(rows):
        for cx in range(cols):
            rs = gs = bs = 0
            for y in range(cy * CELL, (cy + 1) * CELL):
                for x in range(cx * CELL, (cx + 1) * CELL):
                    r, g, b = px[x, y]
                    rs += r; gs += g; bs += b
            n = CELL * CELL
            sigs.append((rs // n // QUANT, gs // n // QUANT, bs // n // QUANT))
    return cols, rows, sigs


def cmd_save(args):
    src, scene = args.png, args.scene
    if not os.path.exists(src):
        print("ERROR: 源图不存在: %s" % src); return 2
    os.makedirs(GOLDEN_DIR, exist_ok=True)
    dst = os.path.join(GOLDEN_DIR, scene + ".png")
    img = Image.open(src)
    img.save(dst)
    m = _load_manifest()
    m[scene] = {
        "file": "screenshots/golden/%s.png" % scene,
        "sha256": _sha256(dst),
        "size": [img.size[0], img.size[1]],
        "registeredAt": datetime.now().isoformat(timespec="seconds"),
        "source": os.path.basename(src),
    }
    _save_manifest(m)
    print("SAVED 基准[%s] %dx%d <- %s" % (scene, img.size[0], img.size[1], os.path.basename(src)))
    return 0


def cmd_check(args):
    src, scene = args.png, args.scene
    m = _load_manifest()
    if scene not in m:
        print("ERROR: 无基准[%s]——先 save 注册（list 查看台账）" % scene); return 2
    if not os.path.exists(src):
        print("ERROR: 当前帧不存在: %s" % src); return 2
    master = Image.open(os.path.join(ROOT, m[scene]["file"]))
    cur = Image.open(src)
    if master.size != cur.size:
        print("ERROR: 尺寸不一致 master=%s cur=%s（截图口径须一致）" % (master.size, cur.size)); return 2
    mc, mr, msig = _cell_sig(master)
    cc, cr, csig = _cell_sig(cur)
    total = mc * mr
    bad = [(i % mc, i // mc) for i in range(total) if msig[i] != csig[i]]
    rate = len(bad) / total
    print("CHECK [%s] cells=%d mismatch=%d rate=%.4f tol=%.3f" % (scene, total, len(bad), rate, args.tol))
    if bad:
        heads = ", ".join("(%d,%d)" % c for c in bad[:12])
        print("  不匹配 cell(x,y) 前 12: %s%s" % (heads, " ..." if len(bad) > 12 else ""))
        print("  提示: 差异常为文案/数值/立绘变化；确认属预期后 save 更新基准。")
    if rate <= args.tol:
        print("PASS"); return 0
    print("FAIL"); return 1


def cmd_list(_):
    m = _load_manifest()
    if not m:
        print("台账为空（screenshots/golden/ 无基准）"); return 0
    for k in sorted(m):
        e = m[k]
        print("%-24s %sx%s  %s  <- %s" % (k, e["size"][0], e["size"][1], e["registeredAt"], e["source"]))
    return 0


def main():
    ap = argparse.ArgumentParser(description="Golden Master 台账：基准帧注册+8x8 cell diff")
    sub = ap.add_subparsers(dest="cmd", required=True)
    p1 = sub.add_parser("save"); p1.add_argument("png"); p1.add_argument("scene")
    p2 = sub.add_parser("check"); p2.add_argument("png"); p2.add_argument("scene")
    p2.add_argument("--tol", type=float, default=0.02, help="差异率容限（默认 0.02）")
    sub.add_parser("list")
    a = ap.parse_args()
    sys.exit({"save": cmd_save, "check": cmd_check, "list": cmd_list}[a.cmd](a))


if __name__ == "__main__":
    main()
