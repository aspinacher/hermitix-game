# -*- coding: utf-8 -*-
"""ROM 2bpp tile extractor: extract all tile graphics from 吞食天地2 ROM.
Decodes CHR-RAM format tiles (16B each, 8x8px, 4 colors) and renders as PNG.
"""
import struct, os, sys
from PIL import Image, ImageDraw

ROM_PATH = "tools/vendor/nes/tstd2_remake.nes"
OUT_DIR = ".rom-research/tiles"
os.makedirs(OUT_DIR, exist_ok=True)

# Read ROM
with open(ROM_PATH, "rb") as f:
    data = f.read()

# Skip iNES header (16 bytes)
prg = data[16:]
print(f"ROM: {len(data)} bytes, PRG: {len(prg)} bytes ({len(prg)//16384} banks of 16KB)")

# NES palette (2C02 PPU) - the colors that would be in the palette RAM
# We'll use the ones from our NesPal.cs
PALETTE = [
    (0x66,0x66,0x66), (0x00,0x2A,0x88), (0x14,0x12,0xA7), (0x3B,0x00,0xA4),
    (0xAD,0xAD,0xAD), (0x15,0x5F,0xD9), (0x42,0x40,0xFF), (0x3B,0x00,0xA4),
    (0xB5,0x31,0x20), (0x99,0x47,0x00), (0x6B,0x6D,0x00), (0x38,0x87,0x00),
    (0xFF,0xFF,0xFF), (0x64,0xB0,0xFF), (0x42,0x40,0xFF), (0x00,0x00,0x00),
]

def decode_tile(data, offset):
    """Decode a 16-byte 2bpp tile into 8x8 pixel indices (0-3)."""
    pixels = [[0]*8 for _ in range(8)]
    for row in range(8):
        lo = data[offset + row]
        hi = data[offset + row + 8]
        for col in range(8):
            bit = 7 - col
            lo_bit = (lo >> bit) & 1
            hi_bit = (hi >> bit) & 1
            pixels[row][col] = lo_bit | (hi_bit << 1)
    return pixels

def render_tile(pixels, palette_subset, scale=4):
    """Render a tile to PIL Image using palette subset."""
    img = Image.new("RGB", (8*scale, 8*scale))
    draw = ImageDraw.Draw(img)
    for y in range(8):
        for x in range(8):
            color_idx = pixels[y][x]
            if color_idx < len(palette_subset):
                c = palette_subset[color_idx]
            else:
                c = (0,0,0)
            draw.rectangle([x*scale, y*scale, (x+1)*scale-1, (y+1)*scale-1], fill=c)
    return img

# Scan each 16KB bank for tile data
# A tile bank = 512 tiles (512 * 16 = 8KB) or patterns
bank_size = 16384  # 16KB
tile_size = 16
tiles_per_bank = bank_size // tile_size  # 1024 per bank

# Known graphics banks from ROM analysis (docs/01-总览/调研/ROM解析.md)
# bank14 48KB(0.32) / bank25 28KB(0.61) / bank00 24KB(0.27) / bank18 24KB / bank05 20KB / bank31 16KB / bank09 12KB
GRAPHICS_BANKS = [14, 25, 0, 18, 5, 31, 9]

all_tiles = {}  # (bank, tile_offset_in_bank) -> pixels

for bank_num in GRAPHICS_BANKS:
    bank_offset = bank_num * bank_size
    if bank_offset + bank_size > len(prg):
        continue
    bank_data = prg[bank_offset:bank_offset + bank_size]
    
    # Scan for tile patterns - look for regions with high tile-like structure
    # We'll extract in 8KB blocks (512 tiles each) from known graphics regions
    for block_start in range(0, bank_size, 8192):
        block = bank_data[block_start:block_start + 8192]
        if len(block) < 8192:
            continue
            
        # Score this block - count tiles that look like graphics (not all zeros or all FF)
        good_tiles = 0
        for t in range(0, 8192, 16):
            tile = block[t:t+16]
            # A graphics tile has variety - not all same byte
            unique_bytes = len(set(tile))
            if 2 <= unique_bytes <= 14:  # Has some variety but not random
                good_tiles += 1
        
        if good_tiles > 256:  # More than half are tile-like
            for t in range(0, 8192, 16):
                tile_data = block[t:t+16]
                pixels = decode_tile(block, t)
                key = (bank_num, block_start + t)
                all_tiles[key] = pixels

print(f"Extracted {len(all_tiles)} tiles from {len(GRAPHICS_BANKS)} banks")

# Render tile sheets per bank
for bank_num in GRAPHICS_BANKS:
    bank_tiles = {k: v for k, v in all_tiles.items() if k[0] == bank_num}
    if not bank_tiles:
        continue
    
    # Sort by offset
    sorted_tiles = sorted(bank_tiles.items(), key=lambda x: x[0][1])
    
    # Render as 32x16 grid tile sheet (512 tiles per sheet)
    cols = 16
    scale = 4  # 4x = each tile is 32x32 px in the sheet
    rows = (len(sorted_tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * 8 * scale, rows * 8 * scale), (0, 0, 0))
    
    for idx, ((bank, offset), pixels) in enumerate(sorted_tiles):
        col = idx % cols
        row = idx // cols
        tile_img = render_tile(pixels, PALETTE, scale)
        sheet.paste(tile_img, (col * 8 * scale, row * 8 * scale))
    
    out_path = os.path.join(OUT_DIR, f"bank{bank_num:02d}_tiles.png")
    sheet.save(out_path)
    print(f"Saved {out_path} ({len(sorted_tiles)} tiles)")

# Also create a contact sheet of the most "interesting" tiles
# (tiles with most color variety = likely character/building sprites)
print("\nDone. Check .rom-research/tiles/ for extracted tile sheets.")
