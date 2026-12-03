#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""render.py — 把 nesemu 的 CHR-RAM / NameTable / OAM 渲染成 PNG（纯标准库）
产出两类图：
  1) 屏幕视图：按 scroll_x/scroll_y 与当前镜像模式合成 32x30 可见区（对话/地图直接读图）
  2) 命名表dump：NT0/NT1 全量 32x30 平铺（取证地图上传结果用）
  3) CHR 瓦片表：256 个 8x8 瓦片（字体/图块识别用）
"""
import zlib, struct

# 标准 NES 2C02 调色板（含通用灰/黑替代色）
PALETTE = [
(84,84,84),(0,30,116),(8,16,144),(48,0,136),(68,0,100),(92,0,48),(84,4,0),(60,24,0),
(32,42,0),(8,58,0),(0,64,0),(0,60,0),(0,50,60),(0,0,0),(0,0,0),(0,0,0),
(152,150,152),(8,76,196),(48,50,236),(92,30,228),(136,20,176),(160,20,100),(152,34,32),(120,60,0),
(84,90,0),(40,114,0),(8,124,0),(0,118,40),(0,102,120),(0,0,0),(0,0,0),(0,0,0),
(236,238,236),(76,154,236),(120,124,236),(176,98,236),(228,84,236),(236,88,180),(236,106,100),(212,136,32),
(160,170,0),(116,196,0),(76,208,32),(56,200,80),(56,180,160),(60,60,60),(0,0,0),(0,0,0),
(236,238,236),(168,204,236),(188,188,236),(212,178,236),(236,174,236),(236,174,212),(236,180,176),(228,196,144),
(204,210,120),(180,222,120),(168,226,144),(152,226,180),(160,214,228),(160,162,156),(0,0,0),(0,0,0),
]

def write_png(path, w, h, rgb):
    """rgb: bytes/bytearray, len = w*h*3"""
    def chunk(tag, data):
        c = struct.pack('>I', len(data)) + tag + data
        return c + struct.pack('>I', zlib.crc32(tag + data) & 0xFFFFFFFF)
    raw = bytearray()
    stride = w * 3
    for y in range(h):
        raw.append(0)  # filter none
        raw += rgb[y*stride:(y+1)*stride]
    png = b'\x89PNG\r\n\x1a\n'
    png += chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
    png += chunk(b'IDAT', zlib.compress(bytes(raw), 9))
    png += chunk(b'IEND', b'')
    with open(path, 'wb') as f:
        f.write(png)

def tile_pixels(chrram, idx, base=0):
    """8x8 瓦片 → 8 行 x 8 个色号(0-3)。base: 图案表基址 0x0000 或 0x1000（按 $2000 ctrl 位选）。"""
    base = base + (idx & 0xFF) * 16
    rows = []
    for r in range(8):
        lo = chrram[base + r]
        hi = chrram[base + 8 + r]
        row = []
        for c in range(7, -1, -1):
            row.append(((lo >> c) & 1) | (((hi >> c) & 1) << 1))
        rows.append(row)
    return rows

def _pal_color(nes, pal_idx, ci):
    """调色板条目 → RGB。ci=0 用统一底色 pal[0]。"""
    if ci == 0:
        pal_idx = 0
    v = nes.pal[(pal_idx * 4 + ci) & 0x1F]
    v &= 0x3F
    if v == 0x1D or v == 0x2D or v == 0x3D:  # 未定义槽位按黑处理
        return (0, 0, 0)
    return PALETTE[v]

def _put(dst, dw, dh, ox, oy, tile_rows, color_fn, scale=1):
    """把 8x8 瓦片以 scale 倍放大贴到 (ox,oy)（ox/oy 为已缩放坐标）。"""
    for r in range(8):
        y0 = oy + r * scale
        if y0 < 0 or y0 + scale > dh:
            continue
        for c in range(8):
            x0 = ox + c * scale
            if x0 < 0 or x0 + scale > dw:
                continue
            rgb = bytes(color_fn(tile_rows[r][c]))
            for yy in range(scale):
                p = ((y0 + yy) * dw + x0) * 3
                dst[p:p + scale * 3] = rgb * scale

def render_nt(nes, page, scale=1):
    """page 0/1 → RGB bytes（32*8*scale x 30*8*scale）"""
    W, H = 32 * 8 * scale, 30 * 8 * scale
    dst = bytearray(W * H * 3)
    base = 0x400 * page
    pt = 0x1000 if (nes.ctrl & 0x10) else 0x0000   # 背景图案表（$2000 bit4）
    for ty in range(30):
        for tx in range(32):
            t = nes.vram[base + ty * 32 + tx]
            attr_b = nes.vram[base + 0x3C0 + (ty >> 2) * 8 + (tx >> 2)]
            shift = (4 if (ty & 2) else 0) + (2 if (tx & 2) else 0)
            pal_idx = (attr_b >> shift) & 3
            rows = tile_pixels(nes.chrram, t, pt)
            _put(dst, W, H, tx * 8 * scale, ty * 8 * scale, rows,
                 lambda ci, pi=pal_idx: _pal_color(nes, pi, ci), scale)
    return W, H, bytes(dst)

def _put_ci(dst, ci_buf, dw, dh, ox, oy, tile_rows, color_fn, scale=1):
    """背景瓦片上屏：rgb 写 dst（已缩放坐标），同时把 8x8 色号按未缩放坐标记入 ci_buf。
    ci_buf 供精灵优先级/透明判定（值与像素位置 = py*256+px 对齐）。"""
    for r in range(8):
        y0 = oy + r * scale
        if y0 < 0 or y0 + scale > dh:
            continue
        for c in range(8):
            x0 = ox + c * scale
            if x0 < 0 or x0 + scale > dw:
                continue
            ci = tile_rows[r][c]
            rgb = bytes(color_fn(ci))
            for yy in range(scale):
                p = ((y0 + yy) * dw + x0) * 3
                dst[p:p + scale * 3] = rgb * scale
            # 整个 scale 块 = 同一个未缩放像素，只记一条色号
            ci_buf[(y0 // scale) * 256 + (x0 // scale)] = ci

def compose_screen(nes, scale=1, sprites=True):
    """合成 32x30 可见画面：scroll_x/scroll_y + 镜像模式决定窗口位置；默认含 OAM 精灵。"""
    W, H = 32 * 8 * scale, 30 * 8 * scale
    dst = bytearray(W * H * 3)
    bgci = bytearray(256 * 240)   # 未缩放背景色号（0=底色/透明），精灵 behind-bg 判定用
    pt = 0x1000 if (nes.ctrl & 0x10) else 0x0000   # 背景图案表（$2000 bit4）
    sx, sy = nes.scroll_x, nes.scroll_y
    for ty in range(30):
        for tx in range(32):
            # 全局像素坐标(9 位, 512 宽/高逻辑面) → 页 + 页内偏移
            px = (sx + tx * 8) & 0x1FF
            py = (sy + ty * 8) & 0x1FF
            # 线性 addr → NT/tile/attr
            ntx, nty = (px & 0xFF) >> 3, (py & 0xFF) >> 3
            # 由镜像模式决定取哪一物理页：
            # vertical:   页 = px>>8（$2000/$2800=p0, $2400/$2C00=p1 交替按列）
            # horizontal: 页 = py>>8
            if nes.mirror_vertical:
                pg = (px >> 8) & 1
            else:
                pg = (py >> 8) & 1
            base = 0x400 * pg
            t = nes.vram[base + nty * 32 + ntx]
            attr_b = nes.vram[base + 0x3C0 + (nty >> 2) * 8 + (ntx >> 2)]
            shift = (4 if (nty & 2) else 0) + (2 if (ntx & 2) else 0)
            pal_idx = (attr_b >> shift) & 3
            rows = tile_pixels(nes.chrram, t, pt)
            _put_ci(dst, bgci, W, H, tx * 8 * scale, ty * 8 * scale, rows,
                    lambda ci, pi=pal_idx: _pal_color(nes, pi, ci), scale)
    if sprites:
        _compose_sprites(nes, dst, bgci, W, H, scale)
    return W, H, bytes(dst)

def _compose_sprites(nes, dst, bgci, W, H, scale=1):
    """按 2C02 规则合成 64 个 OAM 精灵：
    - 8x8 / 8x16（ctrl bit5）尺寸；8x16 图案表由 tile 低位选（t&1）
    - 调色板 4+(at&3)；at bit6/7 = 水平/垂直翻转；at bit5 = 位于背景下之后
    - ci==0 透明跳过（不污染背景）；y>=0xEF 视为隐藏；低 OAM 序号优先
    """
    sp_solid = bytearray(256 * 240)   # 精灵已占像素（低序号优先）
    big = bool(nes.ctrl & 0x20)
    ph = 16 if big else 8
    st = 0x1000 if (nes.ctrl & 0x08) else 0x0000   # 8x8 图案表（$2000 bit3）
    for i in range(64):
        sy = nes.oam[i * 4]; t = nes.oam[i * 4 + 1]
        at = nes.oam[i * 4 + 2]; sx = nes.oam[i * 4 + 3]
        if sy >= 0xEF:
            continue
        pal_idx = (at & 3) + 4
        behind = bool(at & 0x20)
        hf = bool(at & 0x40); vf = bool(at & 0x80)
        if big:
            pt = 0x1000 if (t & 1) else 0x0000
            top = tile_pixels(nes.chrram, t & 0xFE, pt)
            bot = tile_pixels(nes.chrram, (t & 0xFE) | 1, pt)
        else:
            top = tile_pixels(nes.chrram, t, st)
            bot = None
        for vis_r in range(ph):
            src_r = (ph - 1 - vis_r) if vf else vis_r
            rows = bot if (src_r >= 8) else top
            r = src_r & 7
            py = sy + 1 + vis_r          # OAM Y 有 +1 偏移（硬件行为）
            if py >= 240:
                continue
            for c in range(8):
                src_c = (7 - c) if hf else c
                ci = rows[r][src_c]
                if ci == 0:
                    continue
                px = sx + c
                if px >= 256:
                    continue
                if behind and bgci[py * 256 + px] != 0:
                    continue
                if sp_solid[py * 256 + px]:
                    continue
                sp_solid[py * 256 + px] = 1
                rgb = bytes(_pal_color(nes, pal_idx, ci))
                x0, y0 = px * scale, py * scale
                for yy in range(scale):
                    p = ((y0 + yy) * W + x0) * 3
                    dst[p:p + scale * 3] = rgb * scale

def chr_tilesheet(nes, scale=1):
    """256 个 8x8 瓦片 → 16 列 x 16 行（128*scale x 128*scale）"""
    W, H = 16 * 8 * scale, 16 * 8 * scale
    dst = bytearray(W * H * 3)
    for i in range(256):
        tx, ty = (i % 16) * 8, (i // 16) * 8
        rows = tile_pixels(nes.chrram, i)
        for r in range(8):
            for c in range(8):
                ci = rows[r][c]
                rgb = PALETTE[ci * 16] if ci else (0, 0, 0)  # 灰度看轮廓
                for yy in range(scale):
                    for xx in range(scale):
                        p = ((ty + r) * scale + yy) * W + (tx + c) * scale + xx
                        dst[p*3:p*3+3] = bytes(rgb)
    return W, H, bytes(dst)

def oam_overlay(nes, scale=1):
    """OAM 精灵导出：64 个 8x8（含翻折信息），灰度色号 0-3 直接示图。"""
    W, H = 16 * 8 * scale, 16 * 8 * scale
    dst = bytearray(W * H * 3)
    for i in range(64):
        sy = nes.oam[i*4]; t = nes.oam[i*4+1]; at = nes.oam[i*4+2]; sx = nes.oam[i*4+3]
        rows = tile_pixels(nes.chrram, t, 0x1000 if (nes.ctrl & 0x08) else 0x0000)
        pal_idx = (at & 3) + 4
        _put(dst, W, H, (i % 16)*8*scale, (i // 16)*8*scale, rows,
             lambda ci, pi=pal_idx: _pal_color(nes, pi, ci), scale)
    return W, H, bytes(dst)