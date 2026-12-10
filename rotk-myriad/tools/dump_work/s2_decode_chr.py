# -*- coding: utf-8 -*-
import os, struct, json
from collections import Counter, defaultdict
import numpy as np
from PIL import Image

ROOT = r"D:\WorkSpace\hermitix-game\rotk-myriad"
DUMP = os.path.join(ROOT, "tools", "dump")
WORK = os.path.join(ROOT, "tools", "dump_work")
for d in ("chr_index", "chr_render", "bg_recon"):
    os.makedirs(os.path.join(WORK, d), exist_ok=True)

def load_gd(path):
    data = open(path, "rb").read()
    w, h = struct.unpack(">HH", data[2:6])
    px = np.frombuffer(data[11:11 + w*h*4], dtype=np.uint8).reshape(h, w, 4)
    return px[..., 1:4].copy()  # drop junk byte0 -> (h,w,3) RGB

def load_bin(name):
    return open(os.path.join(DUMP, name), "rb").read()

# ---------- 1. corrected PNG vs GD verify (f_ pairs) ----------
print("== PNG vs GD (correct channels gd[...,1:4]) ==")
png_rows = []
for f in sorted(os.listdir(DUMP)):
    if not (f.startswith("png_0") or f.startswith("png_1")): continue
    base = f[4:-4]
    gd = load_gd(os.path.join(DUMP, "f_" + base + ".gd"))
    arr = np.asarray(Image.open(os.path.join(DUMP, f)).convert("RGB"))
    mis = float(np.any(gd != arr, axis=2).mean()) * 100
    png_rows.append((base, mis))
    print(f"  {base}: mismatch={mis:.4f}%")

# ---------- 2. decode tiles ----------
def decode_tiles(chrdata, table):
    base = table * 4096
    tiles = np.zeros((256, 8, 8), np.uint8)
    for t in range(256):
        ch = chrdata[base + t*16: base + t*16 + 16]
        lo = np.unpackbits(np.frombuffer(ch[0:8], np.uint8).reshape(8, 1), axis=1)
        hi = np.unpackbits(np.frombuffer(ch[8:16], np.uint8).reshape(8, 1), axis=1)
        tiles[t] = (lo | (hi << 1)).astype(np.uint8)
    return tiles

def bg_index_image(nt, tiles):
    img = np.zeros((240, 256), np.uint8)
    for ty in range(30):
        for tx in range(32):
            t = nt[ty*32 + tx]
            at = nt[960 + (ty//4)*8 + (tx//4)]
            shift = ((ty % 4)//2)*4 + ((tx % 4)//2)*2
            group = (at >> shift) & 3
            v = tiles[t]
            blk = np.where(v == 0, 0, group*4 + v).astype(np.uint8)
            img[ty*8:ty*8+8, tx*8:tx*8+8] = blk
    return img

# ---------- 3. scenes: f_01..f_14 ; old dumps chr_N/pal_N/nt_N = f_(N+1) ----------
scenes = []
for i in range(1, 15):
    sc = {"id": i, "name": f"f_{i:02d}", "chr": load_bin(f"c_{i:02d}_" + ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"][i-1] + ".bin")}
    sc["pal"] = load_bin(f"p_{i:02d}_" + ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"][i-1] + ".bin")
    old_n = i - 1
    if old_n == 0: ntname = "nt_0_title.bin"
    elif old_n == 1: ntname = "nt_1_afterstart.bin"
    elif old_n <= 12: ntname = f"nt_{old_n}.bin"
    else: ntname = None
    sc["nt"] = load_bin(ntname) if ntname else None
    sc["frame"] = load_gd(os.path.join(DUMP, f"f_{i:02d}_" + ["title","after_start","intro_1","intro_2","intro_3","intro_4","intro_5","menu_probe","story_1","story_2","story_3","story_4","story_5","story_6"][i-1] + ".gd"))
    scenes.append(sc)

# sanity: c_XX == chr_(X-1)?
dup_ok = True
for i in range(1, 14):
    oldn = i - 1
    nm = "chr_0_title.bin" if oldn == 0 else ("chr_1_afterstart.bin" if oldn == 1 else f"chr_{oldn}.bin")
    if load_bin(nm) != load_bin([f for f in os.listdir(DUMP) if f.startswith(f"c_{i:02d}_")][0]):
        dup_ok = False; print(f"  WARN c_{i:02d} != {nm}")
print("c_XX vs chr_N duplicate check:", "identical" if dup_ok else "DIFFER")

# ---------- 4. table determination via vote consistency ----------
def vote_consistency(frame, idx_img, pal):
    votes = defaultdict(Counter)
    flat_i = idx_img.ravel(); flat_c = [tuple(c) for c in frame.reshape(-1, 3)]
    for slot, c in zip(flat_i.tolist(), flat_c):
        votes[slot][c] += 1
    total = flat_i.size; agree = 0; mapping = {}
    for slot, cnt in votes.items():
        rgb, n = cnt.most_common(1)[0]
        mapping[slot] = (rgb, n)
        agree += n
    return agree / total, mapping, votes

print("\n== BG table determination (per scene) ==")
calib = defaultdict(Counter)   # slot -> Counter(rgb) across scenes
scene_info = {}
for sc in scenes:
    if sc["nt"] is None:
        print(f"  {sc['name']}: no nt -> skip BG test"); continue
    res = {}
    for tbl in (0, 1):
        tiles = decode_tiles(sc["chr"], tbl)
        idx = bg_index_image(sc["nt"], tiles)
        cons, mapping, votes = vote_consistency(sc["frame"], idx, sc["pal"])
        res[tbl] = (cons, mapping, votes, idx)
    best = 0 if res[0][0] >= res[1][0] else 1
    cons, mapping, votes, idx = res[best]
    for slot, cnt in votes.items():
        calib[slot].update(cnt)
    scene_info[sc["id"]] = {"bg_table": best, "consistency": cons, "idx_img": idx,
                            "mapping": {k: v[0] for k, v in mapping.items()}}
    print(f"  {sc['name']}: tbl0_cons={res[0][0]*100:.2f}% tbl1_cons={res[1][0]*100:.2f}% -> BG=table{best} cons={cons*100:.2f}%")

# ---------- 5. calibration table ----------
print("\n== NES index -> RGB (from BG votes) ==")
calib_map = {}
for slot in sorted(calib):
    cnt = calib[slot]; rgb, n = cnt.most_common(1)[0]
    tot = sum(cnt.values())
    calib_map[slot] = {"rgb": list(rgb), "votes": tot, "consistency": n / tot}
    print(f"  slot {slot:2d}: rgb={rgb} votes={tot} cons={n/tot*100:.1f}%")
with open(os.path.join(WORK, "nes_rgb_calibration.json"), "w") as fh:
    json.dump(calib_map, fh, indent=1)

# ---------- 6. BG render match + mismatch clusters per scene ----------
def render_idx(idx_img, mapping, fallback=(0, 0, 0)):
    out = np.zeros((240, 256, 3), np.uint8)
    for slot, rgb in mapping.items():
        out[idx_img == slot] = rgb
    return out

def clusters(mask, min_px=4):
    seen = np.zeros_like(mask, bool)
    out = []
    H, W = mask.shape
    for y in range(H):
        xs = np.nonzero(mask[y] & ~seen[y])[0]
        for x in xs:
            if seen[y, x]: continue
            stack = [(y, x)]; seen[y, x] = True; pts = []
            while stack:
                cy, cx = stack.pop(); pts.append((cy, cx))
                for dy, dx in ((1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)):
                    ny, nx = cy+dy, cx+dx
                    if 0 <= ny < H and 0 <= nx < W and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; stack.append((ny, nx))
            if len(pts) >= min_px:
                ys = [p[0] for p in pts]; xs2 = [p[1] for p in pts]
                out.append((min(xs2), min(ys), max(xs2), max(ys), len(pts)))
    return sorted(out, key=lambda c: -c[4])[:6]

print("\n== BG render match & mismatch clusters ==")
for i, info in scene_info.items():
    sc = scenes[i-1]
    m = {k: v for k, v in info["mapping"].items()}
    rend = render_idx(info["idx_img"], m)
    diff = np.any(rend != sc["frame"], axis=2)
    cl = clusters(diff)
    Image.fromarray(rend).save(os.path.join(WORK, "bg_recon", f"bg_{i:02d}_t{info['bg_table']}.png"))
    print(f"  {sc['name']}: match={100*(1-diff.mean()):.2f}%  diffPx={int(diff.sum())} clusters(top)={[(c[0],c[1],c[2],c[3],c[4]) for c in cl[:3]]}")

# ---------- 7. index sheets + sprite-palette renders ----------
print("\n== save index sheets & sprite-palette renders ==")
for sc in scenes:
    for tbl in (0, 1):
        tiles = decode_tiles(sc["chr"], tbl)
        sheet = np.zeros((128, 128), np.uint8)
        for t in range(256):
            sheet[(t//16)*8:(t//16)*8+8, (t%16)*8:(t%16)*8+8] = tiles[t]
        im = Image.fromarray(sheet).convert("RGB")
        pal4 = [(0,0,0),(85,85,85),(170,170,170),(255,255,255)]
        im.putdata([pal4[v] for v in sheet.ravel()]); im.save(os.path.join(WORK, "chr_index", f"s{sc['id']:02d}_t{tbl}.png"))
        # sprite palette render: 4 groups side by side (512x128), idx0 transparent (checker)
        spal = sc["pal"][16:32]
        big = np.zeros((128, 512, 3), np.uint8)
        for g in range(4):
            cm = {0: (40, 40, 40)}
            for v in (1, 2, 3):
                cm[v] = calib_map.get(16 + g*4 + v, {}).get("rgb", (255, 0, 255))
            col = np.zeros((128, 128, 3), np.uint8)
            for t in range(256):
                blk = np.where(tiles[t] == 0, 0, tiles[t]).astype(np.uint8)
                col[(t//16)*8:(t//16)*8+8, (t%16)*8:(t%16)*8+8] = [cm[int(v)] for v in tiles[t][..., None].ravel()] if False else 0
            # simpler fill below
        # (do simple per-pixel fill)
        for g in range(4):
            for t in range(256):
                v = tiles[t]
                blk = np.zeros((8, 8, 3), np.uint8)
                for py in range(8):
                    for px in range(8):
                        vv = int(v[py, px])
                        blk[py, px] = (40, 40, 40) if vv == 0 else calib_map.get(16 + g*4 + vv, {}).get("rgb", (255, 0, 255))
                big[(t//16)*8:(t//16)*8+8, g*128+(t%16)*8:g*128+(t%16)*8+8] = blk
        Image.fromarray(big).save(os.path.join(WORK, "chr_render", f"s{sc['id']:02d}_t{tbl}_sprpal.png"))
print("sheets saved.")
