#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""drive_open.py — 驱动 FC 吞食2 走「开始游戏」进入新局，录制开场剧情
路径：标题(900f) → START → 菜单第一项「开始游戏」→ A
然后周期性 A 推进剧情文本框/对话，全程截图 + nametable 落盘。
"""
import os, sys
_HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _HERE)
sys.path.insert(0, os.path.dirname(_HERE))   # 工具链根（nesemu/play/render）
from nesemu import NES
from play import parse_script
import render

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
OUT = r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/open_new'
os.makedirs(OUT, exist_ok=True)

# ---- 按钮：A=1 B=2 SELECT=4 START=8 UP=16 DOWN=32 LEFT=64 RIGHT=128 ----
parts = ["905:8:8",            # START
         "975:1:6"]            # A：开始游戏（菜单第一项）
# 之后周期性 A 推进剧情文本框/对话
for f in range(1200, 16000, 100):
    parts.append("%d:1:6" % f)
script = ",".join(parts)

raw = open(ROM, 'rb').read()
nes = NES(raw, fixed_mode='A', trace=False)
nes.btn_script = parse_script(script)

def on_frame(n):
    if n.frame % 30 == 0:
        w, h, px = render.compose_screen(n, scale=3)
        render.write_png(os.path.join(OUT, 'screen_%05d.png' % n.frame), w, h, px)
        with open(os.path.join(OUT, 'nt_%05d.csv' % n.frame), 'w') as fo:
            for ty in range(30):
                fo.write(','.join('%02X' % n.vram[ty * 32 + tx] for tx in range(32)) + '\n')

ok = nes.run_frames(16000, on_frame=on_frame)
print('ok=%s frame=%d halted=%s %s' % (ok, nes.frame, nes.halt, nes.halt_reason or ''))
print('[out]', OUT)