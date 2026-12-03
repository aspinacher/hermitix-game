#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""romcfg.py — ROM 路径统一解析（外置配置 rom_config.json，禁止在脚本内写死 ROM 路径）
用法:
  import romcfg
  rom = romcfg.resolve_rom()                  # 配置默认 ROM
  rom = romcfg.resolve_rom(args.rom)          # CLI 指定优先（键名或完整路径均可）
行为:
  - 配置文件缺失/损坏/键缺失 -> 显式失败（FileNotFoundError/KeyError 带中文说明）
  - 解析到的文件必须存在；md5 与登记不一致 -> 显式失败（防拿错 ROM 静默跑错数据）
"""
import hashlib, json, os

_HERE = os.path.dirname(os.path.abspath(__file__))
CFG_PATH = os.path.join(_HERE, 'rom_config.json')

def load_rom_config():
    if not os.path.isfile(CFG_PATH):
        raise FileNotFoundError('ROM 配置缺失: %s（应由 rom_config.json 登记 ROM 路径与 md5）' % CFG_PATH)
    try:
        with open(CFG_PATH, encoding='utf-8') as f:
            return json.load(f)
    except Exception as e:
        raise ValueError('ROM 配置损坏: %s: %s' % (CFG_PATH, e))

def _md5(path):
    h = hashlib.md5()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()

def resolve_rom(cli_value=None):
    """cli_value: 空=用配置默认；否则先按 roms 键名解析，不是已知键名则视为完整文件路径。"""
    cfg = load_rom_config()
    key = cli_value or cfg.get('default_rom')
    if not key:
        raise KeyError('rom_config.json 未配置 default_rom 且 CLI 未指定 ROM')
    if key in cfg['roms']:
        ent = cfg['roms'][key]
        path, md5 = ent['path'], ent.get('md5')
    elif os.path.isfile(cli_value):
        path, md5 = cli_value, None      # CLI 直接给路径：允许，但不做登记校验
    else:
        raise KeyError('未知 ROM 键 %r（可用: %s）' % (key, ', '.join(sorted(cfg['roms']))))
    if not os.path.isfile(path):
        raise FileNotFoundError('ROM 文件不存在: %s' % path)
    if md5 and _md5(path) != md5:
        raise ValueError('ROM 内容与登记 md5 不符: %s（md5=%s，登记=%s）' % (path, _md5(path), md5))
    return path

if __name__ == '__main__':
    print(resolve_rom())