# -*- coding: utf-8 -*-
"""ROM 静态提取器 v3（复刻机制 引擎B，2026-11-21）。

三扫描器全 PRG 结构化扫描（纯静态，不依赖模拟器）：
  meta_scan  地图元块索引阵列候选——值域受限长段 + 行周期自相关定宽
  text_scan  汉化文本候选——双字节编码连续段 + 终止符模式
  ptr_scan   16bit 指针表候选——高字节>=0x80 连续小端指针段

用法: python rom_extract_v3.py <rom.nes> [--out 绝对路径输出json] [--top 12]
产出: v3scan.json（全部候选段）+ console 摘要（头部候选）
合规: 产物仅本地研究（.rom-research/，不入库）；格式结论回写 docs/01-总览/调研/ROM解析.md
判据沿革: v1 密度误报→v2 4KB窗tile重复率→v3 本扫描器（见 ROM解析.md §7.2）
"""
import sys, json, struct
from pathlib import Path
from collections import Counter

def read_rom(p):
    data = Path(p).read_bytes()
    if data[:4] != b'NES\x1a':
        raise SystemExit('not iNES: %r' % data[:4])
    prg16, chr8 = data[4], data[5]
    mapper = (data[6] >> 4) | (data[7] & 0xF0)
    off = 16 + (16 if data[6] & 0x04 else 0)
    prg_end = off + prg16 * 16384
    return dict(prg_banks=prg16, chr_banks=chr8, mapper=mapper,
                prg=data[off:prg_end], tail_len=len(data) - prg_end)

def seg_stats(start, seg):
    n = len(seg)
    nz = sum(1 for v in seg if v)
    cnt = Counter(seg)
    # 行周期自相关：lag 8..128 中匹配率最高者（地图阵列宽度的强判据）
    best_lag, best_rate = 0, 0.0
    for lag in (8, 16, 24, 32, 40, 48, 56, 64, 96, 128):
        if n <= lag * 2:
            continue
        m = sum(1 for i in range(n - lag) if seg[i] == seg[i + lag])
        r = m / (n - lag)
        if r > best_rate:
            best_lag, best_rate = lag, r
    # 2-gram 重复率（元块阵列相邻对大量重复）
    grams = Counter((seg[i], seg[i + 1]) for i in range(n - 1))
    g2 = sum(v for _, v in grams.most_common(1))
    top = cnt.most_common(6)
    return dict(off=start, len=n, nonzero=round(nz / n, 3),
                distinct=len(cnt), maxval=max(seg),
                autocorr_lag=best_lag, autocorr=round(best_rate, 3),
                top2gram_rate=round(g2 / max(n - 1, 1), 3),
                top_vals=['%02X*%d' % (v, c) for v, c in top])

def meta_scan(prg, min_len=1024, max_val=0x40):
    hits, run = [], None
    for i, v in enumerate(prg):
        if v < max_val:
            if run is None:
                run = i
        else:
            if run is not None and i - run >= min_len:
                hits.append(seg_stats(run, prg[run:i]))
            run = None
    if run is not None and len(prg) - run >= min_len:
        hits.append(seg_stats(run, prg[run:]))
    # 过滤纯 padding：distinct>=8 且 nonzero>=0.5
    return [h for h in hits if h['distinct'] >= 8 and h['nonzero'] >= 0.5]

def text_scan(prg, min_len=48):
    # 汉化编码未知 → 判据放宽：连续双字节序列（首字节>=0x80）游程
    hits, run = [], None
    i, n = 0, len(prg)
    while i < n:
        if prg[i] >= 0x80 and i + 1 < n:
            if run is None:
                run = i
            i += 2
        else:
            if run is not None and i - run >= min_len:
                hits.append(seg_stats(run, prg[run:i]))
            run = None
            i += 1
    if run is not None and n - run >= min_len:
        hits.append(seg_stats(run, prg[run:]))
    return sorted(hits, key=lambda h: -h['len'])[:40]

def ptr_scan(prg, min_ptrs=16):
    # 连续小端 16bit 指针，高字节>=0x80（PRG 空间 $8000-$FFFF）
    hits, run = [], None
    i, n = 0, len(prg) - 1
    while i < n:
        if prg[i + 1] >= 0x80:
            if run is None:
                run = i
            i += 2
        else:
            if run is not None and (i - run) // 2 >= min_ptrs:
                hits.append(seg_stats(run, prg[run:i]))
            run = None
            i += 1
    if run is not None and (n - run) // 2 >= min_ptrs:
        hits.append(seg_stats(run, prg[run:]))
    return sorted(hits, key=lambda h: -h['len'])[:30]

def main():
    rom_path, out, top = None, None, 12
    a = sys.argv[1:]
    i = 0
    while i < len(a):
        if a[i] == '--out':
            out = a[i + 1]; i += 2
        elif a[i] == '--top':
            top = int(a[i + 1]); i += 2
        else:
            rom_path = a[i]; i += 1
    rom = read_rom(rom_path)
    prg = rom['prg']
    print('iNES: PRG=%d*16KB CHR=%d mapper=%d tail=%dB PRG=%dB' % (
        rom['prg_banks'], rom['chr_banks'], rom['mapper'], rom['tail_len'], len(prg)))
    meta = meta_scan(prg)
    text = text_scan(prg)
    ptrs = ptr_scan(prg)
    print('meta_scan(地图阵列候选)=%d 段' % len(meta))
    for h in sorted(meta, key=lambda h: (-h['autocorr'], -h['len']))[:top]:
        print('  @%06X len=%5d distinct=%3d max=%02X lag=%3d ac=%.2f 2g=%.2f top=%s'
              % (h['off'], h['len'], h['distinct'], h['maxval'], h['autocorr_lag'],
                 h['autocorr'], h['top2gram_rate'], ','.join(h['top_vals'][:4])))
    print('text_scan(文本候选)=%d 段' % len(text))
    for h in text[:top]:
        print('  @%06X len=%5d distinct=%3d top=%s'
              % (h['off'], h['len'], h['distinct'], ','.join(h['top_vals'][:3])))
    print('ptr_scan(指针表候选)=%d 段' % len(ptrs))
    for h in ptrs[:top]:
        print('  @%06X len=%5d(top%02X*%s)' % (h['off'], h['len'], int(h['top_vals'][0].split('*')[0], 16), h['top_vals'][0].split('*')[1]))
    if out:
        Path(out).mkdir(parents=True, exist_ok=True)
        Path(out, 'v3scan.json').write_text(json.dumps(dict(
            rom=dict(prg_banks=rom['prg_banks'], mapper=rom['mapper'], tail_len=rom['tail_len']),
            meta=meta, text=text, ptrs=ptrs), ensure_ascii=False, indent=1), encoding='utf-8')
        print('JSON → %s/v3scan.json' % out)

if __name__ == '__main__':
    main()
