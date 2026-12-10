# -*- coding: utf-8 -*-
"""渲染参考字体字模池（11px，二值化，居中放置）。只读系统字体。输出 pool_hanzi.npz / pool_symbol.npz。"""
import os, sys, time
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
FONTS_DIR = os.path.join(os.environ.get("WINDIR", "C:\\Windows"), "Fonts")
SIZE, CAN = 11, 40

def render_char(font, ch):
    try:
        tmp = Image.new("L", (CAN, CAN), 0)
        d = ImageDraw.Draw(tmp)
        d.text((10, 10), ch, fill=255, font=font)
        bb = tmp.getbbox()
        if bb is None:
            return None
        tight = tmp.crop(bb)
        w, h = tight.size
        if w == 0 or h == 0:
            return None
        if w > SIZE or h > SIZE:
            cx, cy = w // 2, h // 2
            l = max(0, cx - SIZE // 2); t = max(0, cy - SIZE // 2)
            tight = tight.crop((l, t, min(w, l + SIZE), min(h, t + SIZE)))
            w, h = tight.size
            if w == 0 or h == 0:
                return None
        cell = Image.new("L", (SIZE, SIZE), 0)
        cell.paste(tight, ((SIZE - w) // 2, (SIZE - h) // 2))
        return np.array(cell) > 127
    except Exception:
        return None

def build(charset, font_files, out_path):
    chars = list(charset)
    store = {}
    for ff in font_files:
        path = os.path.join(FONTS_DIR, ff)
        if not os.path.exists(path):
            print("skip missing font:", ff)
            continue
        try:
            font = ImageFont.truetype(path, SIZE)
        except Exception as e:
            print("skip bad font:", ff, e)
            continue
        masks, ok = [], []
        t0 = time.time()
        for ch in chars:
            m = render_char(font, ch)
            if m is not None:
                masks.append(m.reshape(-1))
                ok.append(ch)
        M = np.stack(masks).astype(bool) if masks else np.zeros((0, SIZE * SIZE), dtype=bool)
        store["chars_" + ff] = np.array(ok, dtype=np.str_)
        store["masks_" + ff] = M
        print("%-14s rendered %6d / %6d  (%.1fs)" % (ff, len(ok), len(chars), time.time() - t0))
    np.savez_compressed(out_path, **store)
    print("saved:", out_path)

hanzi = [chr(c) for c in range(0x4E00, 0xA000)]
symbol = ([chr(c) for c in range(0x20, 0x7F)]
          + [chr(c) for c in range(0x2190, 0x2194)]
          + [chr(c) for c in range(0x2460, 0x2474)]
          + [chr(c) for c in range(0x2000, 0x27C0)]
          + [chr(c) for c in range(0x3000, 0x3040)]
          + [chr(c) for c in range(0x3041, 0x3100)]
          + [chr(c) for c in range(0xFF01, 0xFF5F)]
          + [chr(c) for c in range(0xFF61, 0xFFA0)])
symbol = sorted(set(symbol))

build(hanzi, ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "simkai.ttf", "simfang.ttf"],
      os.path.join(HERE, "pool_hanzi.npz"))
build(symbol, ["simhei.ttf", "msjh.ttc", "simsun.ttc", "msyh.ttc", "msgothic.ttc", "YuGothM.ttc", "arial.ttf", "consola.ttf"],
      os.path.join(HERE, "pool_symbol.npz"))
