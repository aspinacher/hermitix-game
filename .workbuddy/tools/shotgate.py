# -*- coding: utf-8 -*-
"""shotgate.py — CL-37 截图回归门禁：引擎实跑截图 + 基准图容差比对。

用法：
  py shotgate.py                  # 按 shotgate_cases.json 逐视点截图到 shots/gate/
  py shotgate.py --check          # 截图中与 ref/ 基准比对（超容差判 FAIL，exit 1）
  py shotgate.py --ref            # 将本次截图固化为 ref/ 基准（新建基线时用）

机制（2026-12-02 定案）：
- 引擎必须**窗口模式**实跑（真实 GL 上下文）：headless 下 SaveShot 有显式守卫
  （DisplayServer=="headless" 直接 return），historically 记为「GL 挂起 exit 124」实为误判——
  headless 结构上 3.4s exit 0 静默无产物；窗口模式即 12-01 chain 的成功模式。
- 渲染确定性实测：同 shot 两次重跑逐像素 0 差异，故容差取 strict 防抖口径。
- 截图协议：`-- --shot=<abs.png>,<mapId>,<x>,<y>`（用户参数在 `--` 后）；
  mapId=title 走标题流；其余走 EnterMap 流（到站消息窗由游戏内确认键自动推进）。
"""
import json
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageChops

HERE = Path(__file__).resolve().parent


def load_cfg() -> dict:
    cfg = json.loads((HERE / "shotgate_cases.json").read_text(encoding="utf-8"))
    return cfg


def capture(cfg: dict, only=None) -> list:
    """单次启动批量截图（CL-126）：--shots= 一次运行截全视点，禁每视点重启从 title 重走。"""
    ws = Path(cfg["workspace"])
    live = ws / cfg["shots_live"]
    live.mkdir(parents=True, exist_ok=True)
    godot = cfg["godot_exe"]
    proj = cfg["project_dir"]
    tmo = int(cfg.get("timeout_sec", 120))
    cases = [c for c in cfg["cases"] if not (only and c["name"] != only)]
    # 组装 --shots=name:map:x,y;...
    parts = []
    for c in cases:
        xy = "%d,%d" % (int(c["x"]), int(c["y"]))
        parts.append("%s:%s:%s" % (c["name"], c["map"], xy))
    spec = ";".join(parts)
    arg = "--shots=" + spec
    print("[SHOT] BATCH %d cases, single process" % len(cases))
    try:
        r = subprocess.run([godot, "--path", proj, "--", arg],
                           capture_output=True, timeout=tmo)
        print("[SHOT] batch exit=%d" % r.returncode)
        # 输出游戏侧 SHOTBATCH_OK 日志（便于诊断）
        out = (r.stdout or b"").decode("utf-8", "replace")
        for line in out.splitlines():
            if "SHOTBATCH" in line or "SHOTFLOW" in line:
                print("  " + line.strip())
    except subprocess.TimeoutExpired:
        print("[SHOT] BATCH TIMEOUT(%ds)" % tmo)
    out = []
    for c in cases:
        png = live / (c["name"] + ".png")
        if png.exists():
            out.append(png)
            print("[SHOT] %-14s OK" % c["name"])
        else:
            print("[SHOT] %-14s MISSING" % c["name"])
    return out


def check(cfg: dict, shots: list) -> bool:
    """与 ref/ 基准逐张比对：changed_pct + mean_abs 双口径，任一超差判 FAIL。"""
    ws = Path(cfg["workspace"])
    ref = ws / cfg["shots_ref"]
    tol = cfg.get("tolerance", {})
    tol_pct = float(tol.get("changed_pct", 0.5))
    tol_mean = float(tol.get("mean_abs", 2.0))
    allok = True
    for png in shots:
        rp = ref / png.name
        if not rp.exists():
            print("[CHECK] %-14s NO-REF（无基准，先 --ref）" % png.stem)
            allok = False
            continue
        a = Image.open(png).convert("RGB")
        b = Image.open(rp).convert("RGB")
        if a.size != b.size:
            print("[CHECK] %-14s FAIL size %s != %s" % (png.stem, a.size, b.size))
            allok = False
            continue
        d = ImageChops.difference(a, b).convert("L")
        hist = d.histogram()
        total = a.size[0] * a.size[1]
        changed = sum(hist[1:])
        mean = sum(i * c for i, c in enumerate(hist)) / total
        pct = 100.0 * changed / total
        ok = pct <= tol_pct and mean <= tol_mean
        allok &= ok
        print("[CHECK] %-14s %s changed=%.4f%% mean=%.3f (tol %.2f%%/%.1f)"
              % (png.stem, "PASS" if ok else "FAIL", pct, mean, tol_pct, tol_mean))
    return allok


def main() -> int:
    cfg = load_cfg()
    mode_check = "--check" in sys.argv
    mode_ref = "--ref" in sys.argv
    only = next((a.split("=", 1)[1] for a in sys.argv[1:] if a.startswith("--only=")), None)
    if only:
        print("[ONLY] 单视点精准模式: %s" % only)
    shots = capture(cfg, only)
    if mode_ref:
        ws = Path(cfg["workspace"])
        ref = ws / cfg["shots_ref"]
        ref.mkdir(parents=True, exist_ok=True)
        for p in shots:
            shutil.copy2(p, ref / p.name)
        print("[REF] %d 张固化为基准 → %s" % (len(shots), ref))
        return 0
    if mode_check:
        ok = check(cfg, shots)
        print("SHOTGATE_%s" % ("PASS" if ok else "FAIL"))
        return 0 if ok else 1
    print("SHOTGATE_CAPTURED (%d)\n下一步：核对无误后执行 `py shotgate.py --ref` 固化基准" % len(shots))
    return 0


if __name__ == "__main__":
    sys.exit(main())