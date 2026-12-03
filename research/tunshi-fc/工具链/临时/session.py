#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""session.py — 模拟器检查点会话：避免每次从 boot 重放
用法:
  # 新 boot：跑到指定帧存检查点（不带输入则纯跑帧）
  python session.py new --name title --script "905:8:8" --at 1010
  # 从检查点续跑：--script 帧号相对载入帧；每30帧截图+nametable；可再存检查点
  python session.py run --name title --script "10:16:4,25:1:6" --frames 150 \
      --out ../调查档案/跑测/menu_up [--save game0]
按钮位: A=1 B=2 SELECT=4 START=8 UP=16 DOWN=32 LEFT=64 RIGHT=128
"""
import argparse, os, pickle, sys
from collections import deque
_HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, _HERE)
sys.path.insert(0, os.path.dirname(_HERE))
from nesemu import NES
from play import parse_script
import render

import os as _os, sys as _sys
_sys.path.insert(0, _os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))))  # 工具链/
import romcfg

ROM = romcfg.resolve_rom('original')
STATES = os.path.join(os.path.dirname(_HERE), '调查档案', '跑测', 'states')
os.makedirs(STATES, exist_ok=True)


def spath(name):
    return os.path.join(STATES, name + '.pkl')


def clear_logs(nes):
    nes.btn_script = []
    nes.log_bank.clear(); nes.log_vram.clear()
    nes.log_irq.clear(); nes.log_nmi.clear(); nes.log_oam.clear()
    if hasattr(nes, 'log_pc'):
        nes.log_pc.clear()


def save_state(nes, name):
    clear_logs(nes)
    with open(spath(name), 'wb') as f:
        pickle.dump(nes, f)
    print('[save] %s @frame %d' % (spath(name), nes.frame))


def load_state(name):
    with open(spath(name), 'rb') as f:
        nes = pickle.load(f)
    if hasattr(nes, 'log_pc'):
        nes.log_pc = deque(maxlen=20000)   # pickle 不保留 maxlen
    print('[load] %s @frame %d' % (spath(name), nes.frame))
    return nes


def offset_script(nes, rel):
    """rel: '帧:按键[:hold],...' → 相对帧改写为绝对帧"""
    base = nes.frame
    out = []
    for tok in rel.split(','):
        tok = tok.strip()
        if not tok:
            continue
        f, _, rest = tok.partition(':')
        out.append('%d:%s' % (base + int(f), rest))
    return ','.join(out)


def capture(nes, out, base):
    w, h, px = render.compose_screen(nes, scale=3)
    render.write_png(os.path.join(out, 'screen_%05d.png' % nes.frame), w, h, px)
    with open(os.path.join(out, 'nt_%05d.csv' % nes.frame), 'w') as fo:
        for ty in range(30):
            fo.write(','.join('%02X' % nes.vram[ty * 32 + tx] for tx in range(32)) + '\n')


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest='cmd', required=True)
    apn = sub.add_parser('new')
    apn.add_argument('--name', required=True)
    apn.add_argument('--script', default='')
    apn.add_argument('--at', type=int, required=True)
    apr = sub.add_parser('run')
    apr.add_argument('--name', required=True)
    apr.add_argument('--script', default='')
    apr.add_argument('--frames', type=int, required=True)
    apr.add_argument('--out', required=True)
    apr.add_argument('--save', default='')
    args = ap.parse_args()

    if args.cmd == 'new':
        raw = open(ROM, 'rb').read()
        nes = NES(raw, fixed_mode='A', trace=False)
        nes.btn_script = parse_script(args.script)
        def on_frame(n):
            if n.frame >= args.at:
                save_state(n, args.name)
                raise SystemExit(0)
        nes.run_frames(args.at + 1, on_frame=on_frame)
        save_state(nes, args.name)
    else:
        nes = load_state(args.name)
        base = nes.frame
        nes.btn_script = parse_script(offset_script(nes, args.script))
        os.makedirs(args.out, exist_ok=True)
        def on_frame(n):
            if (n.frame - base) % 30 == 0:
                capture(n, args.out, base)
        nes.run_frames(args.frames, on_frame=on_frame)
        if args.save:
            save_state(nes, args.save)
        print('[done] frame=%d out=%s' % (nes.frame, args.out))


if __name__ == '__main__':
    main()