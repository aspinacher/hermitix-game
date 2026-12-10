# -*- coding: utf-8 -*-
"""s22_final_measure.py - 汉字格(12x12)占格法测字/帧 + play.log 节拍 + sprite_manifest.json"""
import os, struct, json
import numpy as np

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
ASSETS = os.path.join(ROOT, "game", "assets")
WORK = os.path.join(ROOT, "tools", "dump_work")

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()

def gd(k):
    cands = [f for f in os.listdir(DUMP) if f.startswith(f"a_bright_k{k}_")]
    return load_gd(os.path.join(DUMP, cands[0]))

# 文字行 y=157,173,189,205；列 x=20+12*i (i=0..12)
ROWS = [157, 173, 189, 205]
def glyph_cells(fr):
    wm = np.all(fr >= 250, axis=2)
    cells = set()
    for ry in ROWS:
        if ry + 12 > 240: continue
        for ci in range(13):
            cx = 20 + ci*12
            if cx + 12 > 256: continue
            if wm[ry:ry+12, cx:cx+12].any():
                cells.add((ry, ci))
    return cells

seq = {}
for k in range(121, 144):
    seq[k] = glyph_cells(gd(k))
print("k: 占格数 -> 逐帧新增格")
prev = None
for k in range(121, 144):
    add = len(seq[k] - (seq.get(k-1, set()) if k-1 in seq else set()))
    print(f"  k{k}: {len(seq[k]):2d}  (+{add if prev is not None else '-'})")
    prev = len(seq[k])

# play.log / capture.log 节拍
print("\n== play.log ==")
print(open(os.path.join(DUMP, "play.log"), encoding="utf-8", errors="replace").read())
print("== capture.log ==")
print(open(os.path.join(DUMP, "capture.log"), encoding="utf-8", errors="replace").read())

# ---- sprite_manifest.json ----
with open(os.path.join(WORK, "player_extract_report.json"), "r", encoding="utf-8") as fh:
    per = json.load(fh)
with open(os.path.join(WORK, "dialog_box_truth.json"), "r", encoding="utf-8") as fh:
    dia = json.load(fh)

manifest = {
  "_meta": {
    "generated_by": "img-extract-2 (接任前任图像子智能体)",
    "data_source": "tools/dump/ (FCEUX 运行时 dump, 只读)",
    "rgb_rule": "全部颜色直接取自 .gd 帧像素(px[...,1:4])，与模拟器输出逐位一致",
    "date": "2026-12-11"
  },
  "player_real_1x.png": {
    "file": "game/assets/player_real_1x.png",
    "source": "a_bright_k118_nb302.gd(背景真值,玩家缺席帧) + a_bright_k110_nb217.gd(姿态P1) + a_bright_k119_nb302.gd(姿态P2)",
    "kind": "NPC/player walk sprite, 2-pose sheet",
    "size": [32, 16],
    "layout": "两帧横排各16x16：P1|P2；截取框=屏幕(x160,y140)-(x175,y155)",
    "tile_indices": None,
    "tile_indices_note": "不可恢复：宫殿行走场景的 CHR-RAM 未在 dump 中转储(f_01~f_14 均为文字屏 CHR；地图 tile 在全部 14 份 CHR 中分区同构率 0%)",
    "palette_bytes": None,
    "palette_bytes_note": "同上不可恢复；精灵实测三色 RGB=[36,24,142]/[255,154,56]/[255,190,178]+透明，其中 [255,154,56] 与地板橙同色，橙底上的精灵橙像素存在透明歧义",
    "colors_rgb": [[36,24,142],[255,154,56],[255,190,178]],
    "verify": {
      "per_pose": per["poses"],
      "composite_check": "每姿态将精灵贴回 k118 背景与原帧逐像素比较，不匹配=0",
      "multi_frame_identical": True,
      "sprite_px": {"P1": 160, "P2": 152}
    }
  },
  "player_real_4x.png": {
    "file": "game/assets/player_real_4x.png",
    "source": "player_real_1x.png 最近邻 4x 放大",
    "size": [128, 64],
    "verify": "由 1x 最近邻放大，无插值"
  },
  "dialog_box_truth.png": {
    "file": "game/assets/dialog_box_truth.png",
    "source": "tools/dump/png_09_story_1.png (文字屏对话框, 空框)",
    "size": [158, 78],
    "geometry": dia["story_screens_png09_14"]["png_09"],
    "border_structure": dia["border_structure"]["story_png09"],
    "verify": "png_09/10/11/13/14 五帧几何完全一致 rect=(49,145,158,78)；png_12 无框(过场)"
  },
  "palace_dialog_box_truth.png": {
    "file": "game/assets/palace_dialog_box_truth.png",
    "source": "a_bright_k122_nb218.gd (宫殿场景底部对话框, 全开含样例文字)",
    "size": [158, 78],
    "geometry": dia["palace_bottom_dialog_k122"],
    "border_structure": dia["border_structure"]["palace_k122"],
    "verify": "与文字屏框同尺寸 158x78；白边 2px、四角 1px 圆角缺口、内部纯黑；位于 x17(文字屏版在 x49)"
  },
  "title_screen_1x.png": {
    "file": "game/assets/title_screen_1x.png",
    "source": "tools/dump/f_01_title.gd (RGB=px[...,1:4])",
    "size": [256, 240],
    "colors_rgb": [[0,0,0],[0,235,219],[158,255,243],[203,77,12],[231,0,89],[255,154,56],[255,231,162],[255,255,255]],
    "verify": "与 png_01_title.png 同源(s1 已验证一致)"
  },
  "title_screen_4x.png": {
    "file": "game/assets/title_screen_4x.png",
    "source": "title_screen_1x.png 最近邻 4x",
    "size": [1024, 960],
    "verify": "由 1x 最近邻放大，无插值"
  }
}
with open(os.path.join(WORK, "sprite_manifest.json"), "w", encoding="utf-8") as fh:
    json.dump(manifest, fh, indent=1, ensure_ascii=False)
with open(os.path.join(ASSETS, "sprite_manifest.json"), "w", encoding="utf-8") as fh:
    json.dump(manifest, fh, indent=1, ensure_ascii=False)
print("\nsprite_manifest.json written (dump_work + assets)")
