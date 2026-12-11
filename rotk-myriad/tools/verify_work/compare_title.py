import json
from PIL import Image

SHOT = r"D:\WorkSpace\hermitix-game\tools\verify_work\shot_title.png"
TRUTH = r"D:\WorkSpace\hermitix-game\rotk-myriad\tools\dump\png_01_title.png"

shot = Image.open(SHOT).convert("RGB")
truth = Image.open(TRUTH).convert("RGB")
print("shot_size", shot.size)
print("truth_size", truth.size)

small = shot.resize((256, 240), Image.NEAREST)
tpx = truth.load(); spx = small.load()
W = min(truth.width, small.width); H = min(truth.height, small.height)

def compare(dx, dy):
    mism = 0; total = 0
    for y in range(H):
        sy = y - dy
        if sy < 0 or sy >= small.height: continue
        for x in range(W):
            sx = x - dx
            if sx < 0 or sx >= small.width: continue
            total += 1
            if tpx[x, y] != spx[sx, sy]: mism += 1
    return mism, total

grid = []
best = None
for dy in range(-3, 4):
    for dx in range(-3, 4):
        m, t = compare(dx, dy)
        grid.append((m, dx, dy, t))
        if best is None or m < best[0]: best = (m, dx, dy, t)
grid.sort(key=lambda r: r[0])
for r in grid[:7]:
    print("shift dx=%+d dy=%+d mismatch=%d/%d" % (r[1], r[2], r[0], r[3]))

m, dx, dy, total = best
print("BEST dx=%d dy=%d mismatch=%d total=%d pct=%.4f%%" % (dx, dy, m, total, 100.0*m/max(total,1)))

blocks = {}
samples = []
maxdev = 0
for y in range(H):
    sy = y - dy
    if sy < 0 or sy >= small.height: continue
    for x in range(W):
        sx = x - dx
        if sx < 0 or sx >= small.width: continue
        t = tpx[x, y]; s = spx[sx, sy]
        if t != s:
            b = (x // 16, y // 16)
            blocks[b] = blocks.get(b, 0) + 1
            dev = abs(t[0]-s[0])+abs(t[1]-s[1])+abs(t[2]-s[2])
            if dev > maxdev: maxdev = dev
            if len(samples) < 20:
                samples.append({"xy": [x, y], "truth": list(t), "shot": list(s)})
print("maxdev", maxdev)
print("blocks_with_diff:", len(blocks))
if blocks:
    print("diff_x_range", min(b[0] for b in blocks)*16, "-", max(b[0] for b in blocks)*16+15)
    print("diff_y_range", min(b[1] for b in blocks)*16, "-", max(b[1] for b in blocks)*16+15)
    print("top_blocks", sorted(blocks.items(), key=lambda kv: -kv[1])[:10])
print("samples", json.dumps(samples))
