#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""cl56_capture_palace.py — CL-56 专项：驱动 FC 原版走到徐州城宫殿，抓献帝/曹操/朱灵/吕昭原版形象
复用 drive_open.py 链路（标题 → START → 开始游戏 → 周期性 A 推进），延长到 18000 帧、
20 帧粒度截图，供「FC 版本作参考图」生图用。输出：.workbuddy/cl56_fc/open_new/（不入库）。
"""
import os, sys
_HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _HERE)
sys.path.insert(0, os.path.dirname(_HERE))   # 工具链根（nesemu/play/render）
from nesemu import NES
from play import parse_script
import romcfg
import render

ROM = romcfg.resolve_rom()
OUT = r'D:/workspace/hermitix-game/.workbuddy/cl56_fc/open_new'
os.makedirs(OUT, exist_ok=True)

# ---- 按钮：A=1 B=2 SELECT=4 START=8 UP=16 DOWN=32 LEFT=64 RIGHT=128 ----
parts = ["905:8:8",            # START
         "975:1:6"]            # A：开始游戏（菜单第一项）
for f in range(1200, 18000, 100):
    parts.append("%d:1:6" % f)
script = ",".join(parts)

raw = open(ROM, 'rb').read()
nes = NES(raw, fixed_mode='A', trace=False)
nes.btn_script = parse_script(script)

def on_frame(n):
    if n.frame % 20 == 0 and n.frame >= 6800:   # 序章尾部之后每 20 帧截（宫殿入场窗口）
        w, h, px = render.compose_screen(n, scale=3)
        render.write_png(os.path.join(OUT, 'screen_%05d.png' % n.frame), w, h, px)

ok = nes.run_frames(18000, on_frame=on_frame)
print('ok=%s frame=%d halted=%s %s' % (ok, nes.frame, nes.halt, nes.halt_reason or ''))
print('[out]', OUT)