#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""gen_pipeline.py — CL-66：配置驱动的统一生成管线（Excel 唯一事实源）。

每帧一流程：OpenPose骨架 → KSampler → RMBG-1.4 AI 抠像（原生节点）→ JoinImageWithAlpha
→ bbox/画布归一化 → assets/characters/<id>_<dir>_<frame>.png（尺寸=配置）。
"""
import io
import json
import shutil
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from collections import deque
from pathlib import Path
from PIL import Image

sys.path.insert(0, "D:/WorkSpace/hermitix-game/.workbuddy/tools")
import gen_config as gc

BASE_URL = "http://127.0.0.1:8188"
INPUT_DIR = Path("D:/SoftWare/ComfyUI/ComfyUI/input")
SK = Path("D:/WorkSpace/hermitix-game/.workbuddy/tools/out/skeletons")
GAME = Path("D:/WorkSpace/hermitix-game/rotk-myriad/assets/characters")
CFG = gc.load()
INPUT_DIR.mkdir(parents=True, exist_ok=True)

CKPT = CFG["模型"]
SAMPLER = CFG["采样器"]
SCHED = CFG["调度器"]
STEPS = int(CFG["步数"])
CFG_V = float(CFG["CFG"])
W, H = int(CFG["宽"]), int(CFG["高"])
SEED_BASE = int(CFG["种子基数"])
SEED_OFF = int(CFG["种子偏移"])
CN_NAME = CFG["ControlNet"]
CN_STRENGTH = float(CFG["CN强度"])
BG_MODE = str(CFG["抠图方式"] or "flood")
FLOOD_TOL = int(CFG["洪灌容差"])
FILL = float(CFG["底图填充"])
ASSET = int(CFG["资产尺寸"])
NEG = gc.negative()


def gen_one(prompt, skel_path, seed, prefix):
    shutil.copyfile(skel_path, INPUT_DIR / skel_path.name)
    nodes = {
        "4": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT}},
        "11": {"class_type": "LoadImage", "inputs": {"image": skel_path.name}},
        "12": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": CN_NAME}},
        "6": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["4", 1]}},
        "7": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["4", 1]}},
        "20": {"class_type": "ControlNetApply", "inputs": {"conditioning": ["6", 0], "control_net": ["12", 0], "image": ["11", 0], "strength": CN_STRENGTH}},
        "5": {"class_type": "EmptyLatentImage", "inputs": {"width": W, "height": H, "batch_size": 1}},
        "3": {"class_type": "KSampler", "inputs": {"seed": seed, "steps": STEPS, "cfg": CFG_V, "sampler_name": SAMPLER, "scheduler": SCHED, "denoise": 1.0, "model": ["4", 0], "positive": ["20", 0], "negative": ["7", 0], "latent_image": ["5", 0]}},
        "8": {"class_type": "VAEDecode", "inputs": {"samples": ["3", 0], "vae": ["4", 2]}},
    }
    if BG_MODE == "ai_rmbg":
        nodes["30"] = {"class_type": "LoadBackgroundRemovalModel", "inputs": {"bg_removal_name": "birefnet.safetensors"}}
        nodes["31"] = {"class_type": "RemoveBackground", "inputs": {"bg_removal_model": ["30", 0], "image": ["8", 0]}}
        nodes["32"] = {"class_type": "JoinImageWithAlpha", "inputs": {"image": ["8", 0], "alpha": ["31", 0]}}
        nodes["9"] = {"class_type": "SaveImage", "inputs": {"filename_prefix": prefix, "images": ["32", 0]}}
    else:
        nodes["9"] = {"class_type": "SaveImage", "inputs": {"filename_prefix": prefix, "images": ["8", 0]}}
    req = urllib.request.Request(BASE_URL + "/prompt", data=json.dumps({"prompt": nodes}).encode(), headers={"Content-Type": "application/json"})
    try:
        pid = json.loads(urllib.request.urlopen(req, timeout=120).read())["prompt_id"]
    except urllib.error.HTTPError as e:
        print("HTTP", e.code, e.read().decode()[:300]); return None
    for _ in range(100):
        time.sleep(3)
        hst = json.loads(urllib.request.urlopen(BASE_URL + "/history/" + pid, timeout=60).read())
        if pid in hst and hst[pid].get("outputs"):
            imgs = hst[pid]["outputs"].get("9", {}).get("images", [])
            if imgs:
                q = urllib.parse.urlencode({"filename": imgs[0]["filename"], "subfolder": imgs[0].get("subfolder", ""), "type": imgs[0].get("type", "output")})
                return urllib.request.urlopen(BASE_URL + "/view?" + q, timeout=120).read()
    return None


def bg_flood(rgba, tol=22):
    """每角自适应 flood（CL-66 成熟做法：四角各为种子独立洪灌，兼容平底/渐变底）。"""
    from collections import deque
    px = rgba.load()
    w, h = rgba.size
    mask = Image.new("L", (w, h), 0)
    mpx = mask.load()

    def lum(c):
        return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]

    for ox, oy in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        seed = lum(px[ox, oy][:3])
        visited = [[False] * w for _ in range(h)]
        dq = deque()
        dq.append((ox, oy))
        visited[oy][ox] = True
        while dq:
            x, y = dq.popleft()
            mpx[x, y] = 255
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < w and 0 <= ny < h and not visited[ny][nx]:
                    if abs(lum(px[nx, ny][:3]) - seed) <= tol:
                        visited[ny][nx] = True
                        dq.append((nx, ny))
    return mask


def post(data, cid, direction, frame):
    im = Image.open(io.BytesIO(data))
    if BG_MODE == "ai_rmbg":
        rgba = im.convert("RGBA")
    else:
        rgba = im.convert("RGB").convert("RGBA")
        mask = bg_flood(rgba, FLOOD_TOL)
        mpx = mask.load()
        w, h = rgba.size
        apx = rgba.load()
        for y in range(h):
            for x in range(w):
                if mpx[x, y] > 0:
                    apx[x, y] = (apx[x, y][0], apx[x, y][1], apx[x, y][2], 0)
    bbox = rgba.getchannel("A").getbbox()
    if not bbox:
        return False
    cw, ch = bbox[2] - bbox[0], bbox[3] - bbox[1]
    s = int(max(cw, ch) / FILL)
    canvas = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    scale = min(s / cw, s / ch)
    nw, nh = int(cw * scale), int(ch * scale)
    fig = rgba.crop(bbox).resize((nw, nh), Image.LANCZOS)
    canvas.paste(fig, ((s - nw) // 2, s - nh), fig)
    canvas.resize((ASSET, ASSET), Image.LANCZOS).save(GAME / (cid + "_" + direction + "_" + str(frame) + ".png"))
    return True


TARGETS = sys.argv[1:] if len(sys.argv) > 1 else sorted(CFG["designs"].keys())
DIRS = ["down", "up", "left", "right"]
FRAMES = [0, 1, 2]
done = fail = 0
total = len(TARGETS) * 12
for cid in TARGETS:
    for d in DIRS:
        for f in FRAMES:
            dst = GAME / (cid + "_" + d + "_" + str(f) + ".png")
            if dst.exists():
                continue
            prompt = gc.prompt_for(cid, d, f)
            seed = SEED_BASE + f * SEED_OFF
            data = gen_one(prompt, SK / (d + "_" + str(f) + ".png"), seed, "gp_" + cid + "_" + d)
            if not data:
                print("[FAIL] " + cid + " " + d + " " + str(f)); fail += 1; continue
            if not post(data, cid, d, f):
                print("[EMPTY] " + cid + " " + d + " " + str(f)); fail += 1; continue
            done += 1
            print("[OK] " + cid + "_" + d + "_" + str(f) + " (" + str(done + fail) + "/" + str(total) + ")")
print("[DONE] ok=" + str(done) + " fail=" + str(fail))
