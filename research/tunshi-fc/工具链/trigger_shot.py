#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""trigger_shot.py — 帧/状态触发截图工具（替代"定时盲抓"）

核心思想：截图不在固定帧号触发，而在"页面状态稳定"时触发——
  每帧计算页面签名 (NT 全量 + palette + scroll/ctrl/mask + OAM)；
  签名连续 settle_frames 帧不变（+ dwell 帧等待动画/光标稳定）= 该页 settled；
  settled 瞬间截图（含 OAM 精灵的完整画面），并按 config 的按键计划注入输入，
  等待下一页签名变化后再次武装——事件驱动，与游戏状态机同步。

两种模式（config.mode）：
  walk  — 按 steps 顺序推进：每步 settled → 校验 expect(可选) → 截图 → 注入按键
  probe — 无步骤：记录全部 settled 签名及 NT 行内容（锚点发现用），可带盲按脚本

按键注入原理：on_frame 中向 nes.btn_script 追加 (frame,buttons,hold)，
apply_input 每帧重读该列表，实现"满足状态再按键"。
config 外置（schema: trigger-shot/v1），ROM 经 romcfg 解析，无任何页面/按键硬编码。
"""
import argparse, collections, hashlib, json, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from nesemu import NES
import render, romcfg

BTN = {'A': 1, 'B': 2, 'SELECT': 4, 'START': 8,
       'UP': 16, 'DOWN': 32, 'LEFT': 64, 'RIGHT': 128}


def page_sig(nes):
    """页面签名：NT 0/1 全量 + 调色板 + scroll/ctrl/mask + OAM 全量。"""
    h = hashlib.md5()
    h.update(bytes(nes.vram[0:0x800]))
    h.update(bytes(nes.pal[0:0x20]))
    h.update(bytes([nes.scroll_x & 0xFF, nes.scroll_y & 0xFF,
                    nes.ctrl & 0xFF, nes.mask & 0xFF]))
    h.update(bytes(nes.oam))
    return h.hexdigest()[:12]


def nt_rows(nes, rows=range(30)):
    return {r: ''.join('%02X' % nes.vram[r * 32 + c] for c in range(32)) for r in rows}


def visible_sprites(nes):
    return sum(1 for i in range(64) if nes.oam[i * 4] < 0xEF)


def check_expect(step, nes):
    """返回 None=通过；否则返回未过原因。缺 expect 视为通过。"""
    exp = step.get('expect')
    if not exp:
        return None
    if 'scroll' in exp:
        sx, sy = exp['scroll']
        if (nes.scroll_x, nes.scroll_y) != (sx, sy):
            return 'scroll=(%d,%d)!=%s' % (nes.scroll_x, nes.scroll_y, exp['scroll'])
    if 'oam_min' in exp:
        n = visible_sprites(nes)
        if n < exp['oam_min']:
            return 'visible_sprites=%d<%d' % (n, exp['oam_min'])
    if 'nt_row' in exp:
        row, col, hexs = exp['nt_row']
        hexs = hexs.upper()
        if col + len(hexs) // 2 > 32:
            return 'nt_row 越界 row=%d col=%d' % (row, col)
        got = ''.join('%02X' % nes.vram[row * 32 + col + i] for i in range(len(hexs) // 2))
        if got != hexs:
            return 'nt_row[%d,%d]=%s!=%s' % (row, col, got, hexs)
    if 'nt_row_not' in exp:
        row, col, hexs = exp['nt_row_not']
        hexs = hexs.upper()
        got = ''.join('%02X' % nes.vram[row * 32 + col + i] for i in range(len(hexs) // 2))
        if got == hexs:
            return 'nt_row[%d,%d] 命中排除值 %s' % (row, col, hexs)
    return None


def parse_press(tok):
    """'START' / 'A' / 8 / 'DOWN' → 按钮位。"""
    if isinstance(tok, int):
        return tok
    t = str(tok).strip().upper()
    return BTN[t] if t in BTN else int(t)


def load_cfg(path):
    if not os.path.isfile(path):
        raise FileNotFoundError('config 缺失: %s' % path)
    with open(path, encoding='utf-8') as f:
        cfg = json.load(f)
    for k in ('mode', 'outdir', 'max_frames'):
        if k not in cfg:
            raise KeyError('config 缺必填字段: %s' % k)
    if cfg['mode'] not in ('walk', 'probe'):
        raise ValueError('mode 须为 walk/probe')
    if cfg['mode'] == 'walk' and not cfg.get('steps'):
        raise ValueError('walk 模式须提供非空 steps')
    cfg.setdefault('scale', 2)
    cfg.setdefault('settle_frames', 10)
    cfg.setdefault('dwell_default', 0)
    return cfg


def dump_capture(nes, outdir, name, frame, cfg):
    base = os.path.join(outdir, '%s_f%05d' % (name, frame))
    w, h, px = render.compose_screen(nes, scale=cfg['scale'])
    render.write_png(base + '_screen.png', w, h, px)
    w, h, px = render.render_nt(nes, 0, scale=cfg['scale'])
    render.write_png(base + '_nt0.png', w, h, px)
    with open(base + '_nt0.csv', 'w') as fo:
        for ty in range(30):
            fo.write(','.join('%02X' % nes.vram[ty * 32 + tx] for tx in range(32)) + '\n')
    with open(base + '_oam.csv', 'w') as fo:
        fo.write('i,y,tile,attr,x\n')
        for i in range(64):
            if nes.oam[i * 4] < 0xEF:
                fo.write('%d,%d,%02X,%02X,%d\n' % (
                    i, nes.oam[i * 4], nes.oam[i * 4 + 1], nes.oam[i * 4 + 2], nes.oam[i * 4 + 3]))
    return base


def run(cfg, cfg_path):
    outdir = cfg['outdir']
    os.makedirs(outdir, exist_ok=True)
    rom = romcfg.resolve_rom(cfg.get('rom'))
    raw = open(rom, 'rb').read()
    nes = NES(raw, fixed_mode=cfg.get('fixed', 'A'), trace=False)
    # probe 模式可带 input_script 盲按脚本（仅用于发现状态机；walk 模式禁用）
    if cfg['mode'] == 'probe':
        for ent in cfg.get('input_script', []):
            f, b, h = ent[0], parse_press(ent[1]), int(ent[2] if len(ent) > 2 else 6)
            nes.btn_script.append((int(f), b, h))

    meta_path = os.path.join(outdir, 'meta.jsonl')
    meta_f = open(meta_path, 'w', encoding='utf-8')
    report = collections.OrderedDict()
    report['rom'] = rom
    report['mode'] = cfg['mode']
    report['frames_budget'] = cfg['max_frames']
    report['settle_frames'] = cfg['settle_frames']
    report['captures'] = []
    report['steps_executed'] = []
    report['mismatch'] = []
    report['unmet'] = []

    state = {'sig': None, 'stable': 0, 'armed': False, 'idx': 0,
             'seen': {}, 'stopped': False}

    def emit(rec):
        meta_f.write(json.dumps(rec, ensure_ascii=False) + '\n')
        meta_f.flush()

    def fire(nes, step, frame, expect_err):
        rec = {'frame': frame, 'name': step.get('name', 'step%d' % state['idx']),
               'sig': state['sig'], 'scroll': [nes.scroll_x, nes.scroll_y],
               'ctrl': nes.ctrl, 'visible_sprites': visible_sprites(nes),
               'expect_error': expect_err}
        if expect_err:
            report['mismatch'].append({'step': rec['name'], 'frame': frame, 'why': expect_err})
        base = dump_capture(nes, outdir, rec['name'], frame, cfg)
        rec['files'] = os.path.basename(base) + '_*'
        emit(rec)
        report['captures'].append({k: rec[k] for k in ('name', 'frame', 'sig', 'expect_error')})
        # 注入按键（事件驱动：满足状态才按）
        press = step.get('press')
        if press is not None and not expect_err:
            hold = int(step.get('hold', 6))
            nes.btn_script.append((nes.frame, parse_press(press), hold))
            rec['pressed'] = {'button': press, 'hold': hold, 'at_frame': nes.frame}
        return rec

    def on_frame(nes):
        if state['stopped']:
            return
        n = nes.frame
        sig = page_sig(nes)
        if sig == state['sig']:
            state['stable'] += 1
        else:
            state['sig'] = sig
            state['stable'] = 0
            state['armed'] = True     # 页面变化后重新武装
        if not state['armed']:
            return
        if cfg['mode'] == 'probe':
            if state['stable'] >= cfg['settle_frames']:
                state['armed'] = False
                rec = {'frame': n, 'sig': sig, 'scroll': [nes.scroll_x, nes.scroll_y],
                       'visible_sprites': visible_sprites(nes), 'nt_rows': nt_rows(nes)}
                if sig not in state['seen']:
                    state['seen'][sig] = n
                    base = dump_capture(nes, outdir, 'sig%s' % sig[:8], n, cfg)
                    rec['files'] = os.path.basename(base) + '_*'
                    emit(rec)
                    report['captures'].append({'sig': sig, 'first_frame': n,
                                               'sprites': rec['visible_sprites']})
            return
        # walk 模式
        steps = cfg['steps']
        if state['idx'] >= len(steps):
            state['stopped'] = True
            return
        step = steps[state['idx']]
        dwell = int(step.get('dwell', cfg['dwell_default']))
        if state['stable'] >= cfg['settle_frames'] + dwell:
            state['armed'] = False
            frame = n
            err = check_expect(step, nes)
            fire(nes, step, frame, err)
            report['steps_executed'].append(step.get('name', 'step%d' % state['idx']))
            state['idx'] += 1
            if state['idx'] >= len(steps):
                state['stopped'] = True

    ok = nes.run_frames(cfg['max_frames'], on_frame=on_frame)
    report['halted'] = (not ok)
    report['halt_reason'] = nes.halt_reason or '-'
    report['last_frame'] = nes.frame
    if cfg['mode'] == 'walk' and state['idx'] < len(cfg['steps']):
        report['unmet'] = [s.get('name', 'step%d' % i)
                           for i, s in enumerate(cfg['steps']) if i >= state['idx']]
    meta_f.close()
    with open(os.path.join(outdir, 'report.json'), 'w', encoding='utf-8') as fo:
        json.dump(report, fo, ensure_ascii=False, indent=1)
    print('[walk] steps=%d captures=%d frames=%d halted=%s %s' % (
        len(report['steps_executed']), len(report['captures']), nes.frame,
        report['halted'], report['halt_reason']))
    for m in report['mismatch']:
        print('  [mismatch] %s @f%d: %s' % (m['step'], m['frame'], m['why']))
    for u in report['unmet']:
        print('  [unmet] %s' % u)
    print('[ok] outdir =', outdir)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--config', required=True)
    ap.add_argument('--check', action='store_true', help='只校验 config 不运行')
    args = ap.parse_args()
    cfg = load_cfg(args.config)
    if args.check:
        print('[check ok] mode=%s steps=%d max_frames=%d outdir=%s' % (
            cfg['mode'], len(cfg.get('steps', [])), cfg['max_frames'], cfg['outdir']))
        return
    run(cfg, args.config)


if __name__ == '__main__':
    main()