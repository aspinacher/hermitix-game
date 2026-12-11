import json
from PIL import Image

VW = r"D:\WorkSpace\hermitix-game\tools\verify_work"
DUMP = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump"

shot = Image.open(VW + r"\shot_title.png").convert("RGB")
k = 881.0 / 960.0
ox = (1024 - 1024 * k) / 2.0
oy = 0.0
s = 3
fx = (1024 - 256 * s) / 2.0
fy = (881 - 240 * s) / 2.0

def scr_center(x, y):
    X = ox + k * (fx + s * x + s / 2.0)
    Y = oy + k * (fy + s * y + s / 2.0)
    return int(round(X)), int(round(Y))

BX, BY, BW, BH = 49, 145, 158, 78

def bright(c):
    return (c[0] + c[1] + c[2]) > 150

pairs = [
    ("shot_story1.png", "png_09_story_1.png"),
    ("shot_story2.png", "png_10_story_2.png"),
    ("shot_story3.png", "png_11_story_3.png"),
]

report = []
for shot_name, truth_name in pairs:
    sim = Image.open(VW + "\\" + shot_name).convert("RGB")
    tim = Image.open(DUMP + "\\" + truth_name).convert("RGB")
    sp = sim.load(); tp = tim.load()
    SW, SH = sim.size

    exact = miss = extra = 0
    ring_mism = ring_total = 0
    interior_mism = 0
    samples = []
    bx0 = by0 = 10**9; bx1 = by1 = -1
    for ry in range(BH):
        for rx in range(BW):
            vx, vy = BX + rx, BY + ry
            cx, cy = scr_center(vx, vy)
            t = tp[vx, vy]
            if cx < 0 or cx >= SW or cy < 0 or cy >= SH:
                continue
            g = sp[cx, cy]
            tb, gb = bright(t), bright(g)
            if tb and not gb: miss += 1
            if gb and not tb: extra += 1
            if t != g: exact += 1
            is_ring = rx < 2 or ry < 2 or rx >= BW - 2 or ry >= BH - 2
            if is_ring:
                ring_total += 1
                if t != g:
                    ring_mism += 1
                    if len(samples) < 6:
                        samples.append({"rxy": [rx, ry], "truth": list(t), "shot": list(g)})
            else:
                if t != g: interior_mism += 1
            if gb:
                bx0 = min(bx0, rx); by0 = min(by0, ry)
                bx1 = max(bx1, rx); by1 = max(by1, ry)
    total = BW * BH
    res = {
        "pair": shot_name + " vs " + truth_name,
        "region_total": total,
        "exact_mismatch": exact, "exact_pct": round(100.0 * exact / total, 3),
        "missing_ink(truth_bright_shot_dark)": miss,
        "extra_ink(truth_dark_shot_bright)": extra,
        "border_ring_mismatch": ring_mism, "border_ring_total": ring_total,
        "interior_mismatch": interior_mism,
        "detected_bright_rect_in_region": [bx0, by0, bx1, by1] if bx1 >= 0 else None,
        "ring_samples": samples,
    }
    report.append(res)
    print(json.dumps(res, ensure_ascii=False))

    # evidence crop: truth region vs shot region side by side, upscaled 3x
    def region_img(img, px):
        im = Image.new("RGB", (BW, BH))
        ip = im.load()
        for ry in range(BH):
            for rx in range(BW):
                cx, cy = scr_center(BX + rx, BY + ry)
                ip[rx, ry] = px[cx, cy] if (0 <= cx < img.width and 0 <= cy < img.height) else (255, 0, 255)
        return im
    a = region_img(tim, tp).resize((BW * 3, BH * 3), Image.NEAREST)
    b = region_img(sim, sp).resize((BW * 3, BH * 3), Image.NEAREST)
    canvas = Image.new("RGB", (BW * 6 + 12, BH * 3), (40, 40, 40))
    canvas.paste(a, (0, 0)); canvas.paste(b, (BW * 3 + 12, 0))
    tag = shot_name.replace("shot_", "").replace(".png", "")
    out = VW + "\\dialog_compare_" + tag + ".png"
    canvas.save(out)
    print("saved", out)
