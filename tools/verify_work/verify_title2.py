import json
from PIL import Image

SHOT = r"D:\WorkSpace\hermitix-game\tools\verify_work\shot_title.png"
TRUTH = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump\png_01_title.png"
OUT = r"D:\WorkSpace\hermitix-game\tools\verify_work\title_diff_heat.png"

shot = Image.open(SHOT).convert("RGB")
truth = Image.open(TRUTH).convert("RGB")
sp = shot.load(); tp = truth.load()
SW, SH = shot.size  # 1024 x 881

# --- render model (from project.godot + PixelPerfectRoot.cs) ---
# canvas 1024x960, stretch canvas_items aspect=keep, client 1024x881
k = 881.0 / 960.0
ox = (1024 - 1024 * k) / 2.0
oy = 0.0
# PixelPerfectRoot: s = min(1024//256, 881//240) = 3 ; frame pos ((1024-768)/2, (881-720)/2)
s = 3
fx = (1024 - 256 * s) / 2.0
fy = (881 - 240 * s) / 2.0

def scr_center(x, y):
    # center of the on-screen rect that renders truth pixel (x,y)
    X = ox + k * (fx + s * x + s / 2.0)
    Y = oy + k * (fy + s * y + s / 2.0)
    return int(round(X)), int(round(Y))

def scr_rect(x, y):
    x0 = ox + k * (fx + s * x); y0 = oy + k * (fy + s * y)
    x1 = ox + k * (fx + s * (x + 1)); y1 = oy + k * (fy + s * (y + 1))
    return x0, y0, x1, y1

mism_exact = 0; mism_tol = 0; total = 0
samples = []
heat = Image.new("RGB", (256, 240), (0, 0, 0))
hp = heat.load()
for y in range(240):
    for x in range(256):
        cx, cy = scr_center(x, y)
        if cx < 0 or cx >= SW or cy < 0 or cy >= SH: continue
        t = tp[x, y]; g = sp[cx, cy]
        total += 1
        dev = abs(t[0]-g[0]) + abs(t[1]-g[1]) + abs(t[2]-g[2])
        if dev == 0:
            continue
        mism_exact += 1
        if dev > 18: mism_tol += 1
        hp[x, y] = (255, 0, 0) if dev > 18 else (128, 128, 0)
        if len(samples) < 12:
            samples.append({"xy": [x, y], "truth": list(t), "shot": list(g), "dev": dev})

print("model: k=%.6f ox=%.3f fy=%.1f eff_scale=%.4f" % (k, ox, fy, k * s))
print("center-sample: mismatch_exact=%d/%d (%.4f%%)  mismatch_dev>18=%d (%.4f%%)"
      % (mism_exact, total, 100.0 * mism_exact / total, mism_tol, 100.0 * mism_tol / total))
print("samples", json.dumps(samples))

heat2 = heat.resize((512, 480), Image.NEAREST)
heat2.save(OUT)
print("heat saved", OUT)
