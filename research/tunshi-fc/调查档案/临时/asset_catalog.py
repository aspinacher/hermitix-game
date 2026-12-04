#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""asset_catalog.py — 产出 数据表/chr-catalog.csv 与 数据表/palettes.csv"""
import os, sys, csv
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', '..', '工具链'))
import render
DATA = r'D:/workspace/hermitix-game/research/tunshi-fc/数据表'
import os as _os, sys as _sys
_sys.path.insert(0, _os.path.join(_os.path.dirname(_os.path.dirname(_os.path.abspath(__file__))), '工具链'))
import romcfg

ROM = romcfg.resolve_rom('original')
raw = open(ROM, 'rb').read()

def rgb(byte):
    v = byte & 0x3F
    if v in (0x1D, 0x2D, 0x3D):
        return (0, 0, 0)
    return render.PALETTE[v]
def hexc(t):
    return '#%02X%02X%02X' % t

# ---------------- chr-catalog.csv ----------------
rows = [
    # file_off, size, tile_range, content_type, src_bank_cpu, evidence, notes
    dict(file_off='0x37210', rom_bank='13(8KB页27)', cpu_src='$B200',
         tiles='0x000-0x0DF & 0x100-0x1DF', ntile=224, size='3584B (0xE00)',
         content_type='标题logo+日文标题+地图/界面 2bpp 图块(bg+sprite 镜像同源)',
         evidence='O', method='nesemu CHR写流量→紧前PRG读→文件偏移(0 mismatch);静态解码已出PNG',
         notes='boot上传 $C643(loop $C63A) 上传7168→标题/菜单/大地图共用;标题CHR-RAM逐字节=之'),
    dict(file_off='0x1D810', rom_bank='14(page0E)', cpu_src='$9800',
         tiles='PT1 0x100+(字形号N映射)', ntile='256字形x4=1024', size='8192B (0x2000)',
         content_type='汉字四联 16x16 外星科技字体(plane0/1bpp, plane1=0)',
         evidence='O', method='stats-analyst 定位+反汇编 $C000/$C60C(mode4)确认;PNG已渲染,256字清晰可读',
         notes='每字形32B=TL,BL,TR,BR 4x8B(4瓦片/字,内容已证);按屏按需上传(mode4=$C63A拷plane0 8B + $C64F填plane1)。plane1填零页变量$13值: $C5D3复位$13=0, 仅$14低半字节bit0置位→$FF; 字体上传该位恒0→plane1恒$00(运行时$C658 1536写实测全0x00[O])。PT1目标槽步长以 角色组/font-map.csv 为准(该列stats-analyst已标记需复核,此处不断言)'),
    dict(file_off='(切页按屏)', rom_bank='17/20/21/29/30(运行时MMC3切页)', cpu_src='$C5BB→$C4DB切页→$C5C4',
         tiles='按画面重填PT0/PT1', ntile='变', size='按画面',
         content_type='战斗/场景专属 2bpp/字体(per-screen bank切换上传)',
         evidence='I', method='静态定位: $C5BB(带$C4DB切页)被 bank17/20/21/29/30 调用=22处, 区别于boot的 $C5B2',
         notes='确切数据偏移需运行到各画面由 CHR写流量→紧前PRG读→文件偏移 得出(本机导航未稳定到达, 待补)'),
    dict(file_off='0x84330 & 0x84730', rom_bank='33(8KB页66)', cpu_src='$8320/$8720',
         tiles='PT1 0x110-0x11B(plane0行)', ntile='12(plane0)', size='96B (两段: 0x84330-0x84370=64B, 0x84730-0x84750=32B)',
         content_type='汉字笔画/偏旁片段 plane0(按屏覆盖字体区)',
         evidence='O', method='跑到记录码界面(2次START), writer_pc=5343 上传器; 截12段8B→dest行, plane1不写',
         notes='writer_pc=$5343(独立内联上传器, 疑似在$5000克隆RAM执行, 不经$C5C4/$C658); 实测96写dest低半字节∈{0-7}全为plane0行, plane1槽0写入→解读A: 12瓦片/1bpp(plane1留字表的0)[O], 解读B(2bpp)排除; f0x84730 全ROM重复存于 f0x3FB70(bank15); dest $1100-$11B0=PT1瓦片$11-$1A 会临时覆盖字体(字形4-7区), 离开界面需重传字体'),
]
with open(os.path.join(DATA, 'chr-catalog.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    w.writeheader(); w.writerows(rows)
print('wrote chr-catalog.csv (%d rows)' % len(rows))

# ---------------- palettes.csv ----------------
def load_pal(path):
    s = open(path).read().strip()
    if s.startswith('pal='): s = s[4:].strip()
    return [int(x, 16) for x in s.split()]
pal_screens = [
    ('标题title(稳定)', r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/dmp_title/pal.hex'),
    ('主菜单mainmenu(START后)', r'D:/workspace/hermitix-game/research/tunshi-fc/调查档案/跑测/dmp_menu/pal.hex'),
]
profiles = ['bg0','bg1','bg2','bg3','spr0','spr1','spr2','spr3']
out = []
for name, path in pal_screens:
    pals = load_pal(path)
    for p in range(8):
        idxs = pals[p*4:p*4+4]
        for ci in range(4):
            out.append(dict(screen=name, pal_prof='%s[%d]'%(profiles[p],ci), index='0x%02X'%(p*4+ci),
                            nes_byte='0x%02X'%idxs[ci], rgb=hexc(rgb(idxs[ci])),
                            evidence='O', src='WRAM $03E0 → $3F00 (上传例程 $EFB7, 写PC=$EFC7)'))
with open(os.path.join(DATA, 'palettes.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=list(out[0].keys()))
    w.writeheader(); w.writerows(out)
print('wrote palettes.csv (%d rows)' % len(out))
print('title bg0 =', [hexc(rgb(int(open(pal_screens[0][1]).read().strip()[4:].split()[i],16))) for i in range(4)])