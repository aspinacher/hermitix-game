# -*- coding: utf-8 -*-
"""FcFace 头像复刻像素比对：游戏截图头像区 vs 原版参考 48x48（screenshots/orig_face_liubei_48.png 同源网格）。
用法: python tools/fcface_compare.py <shot.png> <ref48.png> <shot_x> <shot_y> <u>
逻辑: 截图区每逻辑像素取中心点量化到 4 色索引，与参考图逐像素比对，输出不一致数（0=完全复刻）。
"""
import sys
from PIL import Image

PAL = [(16, 16, 16), (248, 252, 248), (248, 212, 168), (248, 120, 120)]

def q(px):
    r, g, b = px[:3]
    best, bd = 0, 10 ** 9
    for i, (pr, pg, pb) in enumerate(PAL):
        d = (r - pr) ** 2 + (g - pg) ** 2 + (b - pb) ** 2
        if d < bd:
            bd, best = d, i
    return best

def main():
    shot_path, ref_path, sx, sy, u = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5])
    shot = Image.open(shot_path).convert("RGB")
    ref = Image.open(ref_path).convert("RGB")
    if ref.size != (48, 48):
        print(f"[FAIL] ref 尺寸非 48x48: {ref.size}")
        sys.exit(2)
    bad = []
    for j in range(48):
        for i in range(48):
            cx, cy = sx + i * u + u // 2, sy + j * u + u // 2
            if cx >= shot.width or cy >= shot.height:
                print(f"[FAIL] 采样越界 ({cx},{cy})")
                sys.exit(2)
            a, b = q(shot.getpixel((cx, cy))), q(ref.getpixel((i, j)))
            if a != b:
                bad.append((i, j, a, b))
    total = 48 * 48
    print(f"[INFO] 采样 {total} 像素 @ ({sx},{sy}) u={u}；不一致 {len(bad)}")
    for i, j, a, b in bad[:12]:
        print(f"  ({i},{j}) shot={a} ref={b}")
    if not bad:
        print("[PASS] FcFace 48x48 像素级完全一致（0/2304）")
    else:
        print(f"[FAIL] 存在 {len(bad)} 处不一致")
    sys.exit(0 if not bad else 1)

main()
