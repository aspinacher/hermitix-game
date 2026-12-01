# -*- coding: utf-8 -*-
"""redraw_batch.py — 项目素材图片批量重绘工具（CL-35 收口后的资产治理工具，tools 层，非游戏运行时代码）。

功能：
  1. 遍历配置指定的全部资源目录（多 root），自动识别图片文件（按扩展名白名单）；
  2. 按配置的「统一重绘规则」（pipeline：NES 64 色重投影 / 透明边裁剪 / 描边 / 最近邻缩放）生成新图像内容；
  3. 输出保持原有文件名与目录结构不变：
     - mirror 模式：输出到平行目录树（默认，源文件零改动）；
     - in_place 模式：原地覆写，覆写前自动备份到 <目录>/<in_place_backup_subdir>/；
  4. 可重复执行：manifest 记录 源hash/规则hash/输出hash，未变化的文件自动跳过（幂等）；
  5. 日志与汇总：控制台 + 文件日志、每文件 OK/SKIP/ERR、run_summary.json；
  6. 错误处理：单文件失败不中断整批（损坏图/超限/未知步骤/配置缺项均显式报错），退出码区分配置错误与处理错误。

反硬编码纪律：一切阈值/路径/规则参数全部来自 --config 指定的 JSON；缺必填配置显式失败，不内置兜底默认。
调色板数据来自游戏自身 data/assets/palette.json（2C02 64 色），不复制色值进代码。

用法：
  py redraw_batch.py --config redraw_config.json [--dry-run] [--force]

退出码：0=全部成功（含跳过）；1=存在文件级处理失败且 fail_on_any_error=true；2=配置/系统错误。
"""

from __future__ import annotations

import argparse
import fnmatch
import hashlib
import json
import logging
import os
import sys
import time
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageFilter

Image.MAX_IMAGE_PIXELS = None  # 像素上限由配置 limits.max_pixels 控制，不依赖 PIL 内置告警阈值

# ---------------------------------------------------------------------------
# 常量（仅结构型常量；一切业务参数必须来自配置文件）
# ---------------------------------------------------------------------------

TOOL_VERSION = "1.0"
SCRIPT_PATH = Path(__file__).resolve()
PROJECT_ROOT = SCRIPT_PATH.parents[2]  # .workbuddy/tools/redraw_batch.py -> 项目根

REQUIRED_TOP_KEYS = [
    "roots", "extensions", "include", "exclude",
    "output", "rule", "manifest", "log", "limits", "fail_on_any_error",
]
REQUIRED_OUTPUT_KEYS = ["mode", "dir", "in_place_backup_subdir", "png_compress_level", "jpeg_quality"]
REQUIRED_RULE_KEYS = ["name", "pipeline", "palette_source", "quantize_nes"]
REQUIRED_MANIFEST_KEYS = ["path", "skip_unchanged"]
REQUIRED_LOG_KEYS = ["level", "dir"]
REQUIRED_LIMITS_KEYS = ["max_pixels", "max_file_bytes"]
VALID_OUTPUT_MODES = ("mirror", "in_place")
VALID_DISTANCE_SPACES = ("rgb",)
VALID_TIE_BREAKS = ("lowest_index",)
JPEG_EXTS = (".jpg", ".jpeg")


class ConfigError(Exception):
    """配置缺项/非法——显式失败，不兜底。"""


class FileProcessError(Exception):
    """单文件处理失败（可继续批处理）。"""


# ---------------------------------------------------------------------------
# 日志
# ---------------------------------------------------------------------------

def setup_logging(log_dir: Path, level_name: str) -> logging.Logger:
    log_dir.mkdir(parents=True, exist_ok=True)
    ts = time.strftime("%Y%m%d_%H%M%S")
    log_file = log_dir / f"redraw_{ts}.log"
    logger = logging.getLogger("redraw_batch")
    logger.setLevel(getattr(logging, level_name.upper(), logging.INFO))
    logger.handlers.clear()
    fmt = logging.Formatter("%(asctime)s %(levelname)-7s %(message)s", datefmt="%H:%M:%S")
    fh = logging.FileHandler(log_file, encoding="utf-8")
    fh.setFormatter(fmt)
    logger.addHandler(fh)
    sh = logging.StreamHandler(sys.stdout)
    sh.setFormatter(fmt)
    logger.addHandler(sh)
    logger.propagate = False
    logger.info("日志文件: %s", log_file)
    return logger


# ---------------------------------------------------------------------------
# 配置加载与校验（缺项即失败）
# ---------------------------------------------------------------------------

@dataclass
class RedrawConfig:
    roots: list
    extensions: list
    include: list
    exclude: list
    output: dict
    rule: dict
    manifest: dict
    log: dict
    limits: dict
    fail_on_any_error: bool
    raw: dict = field(repr=False, default_factory=dict)


def _require(mapping: dict, keys: list, where: str):
    missing = [k for k in keys if k not in mapping]
    if missing:
        raise ConfigError(f"配置节 [{where}] 缺必填键: {missing}（不得以默认值兜底）")


def load_config(config_path: Path) -> RedrawConfig:
    if not config_path.is_file():
        raise ConfigError(f"配置文件不存在: {config_path}")
    try:
        raw = json.loads(config_path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as e:
        raise ConfigError(f"配置文件不是合法 JSON: {config_path}: {e}")
    if not isinstance(raw, dict):
        raise ConfigError("配置顶层必须是 JSON 对象")
    _require(raw, REQUIRED_TOP_KEYS, "<root>")
    _require(raw["output"], REQUIRED_OUTPUT_KEYS, "output")
    _require(raw["rule"], REQUIRED_RULE_KEYS, "rule")
    _require(raw["manifest"], REQUIRED_MANIFEST_KEYS, "manifest")
    _require(raw["log"], REQUIRED_LOG_KEYS, "log")
    _require(raw["limits"], REQUIRED_LIMITS_KEYS, "limits")

    # 结构性校验
    if not isinstance(raw["roots"], list) or not raw["roots"]:
        raise ConfigError("roots 必须是非空数组")
    if raw["output"]["mode"] not in VALID_OUTPUT_MODES:
        raise ConfigError(f"output.mode 必须是 {VALID_OUTPUT_MODES} 之一，当前: {raw['output']['mode']!r}")
    for k in ("max_pixels", "max_file_bytes"):
        v = raw["limits"][k]
        if not isinstance(v, int) or v <= 0:
            raise ConfigError(f"limits.{k} 必须是正整数，当前: {v!r}")
    for k in ("png_compress_level", "jpeg_quality"):
        v = raw["output"][k]
        if not isinstance(v, int) or not (0 <= v <= (9 if k == "png_compress_level" else 100)):
            raise ConfigError(f"output.{k} 超出合法域，当前: {v!r}")
    exts = raw["extensions"]
    if not isinstance(exts, list) or not exts:
        raise ConfigError("extensions 必须是非空数组")
    for e in exts:
        if not isinstance(e, str) or not e.startswith("."):
            raise ConfigError(f"extensions 条目必须以 . 开头，当前: {e!r}")
    # 规则校验（pipeline 步骤 + 每步参数域）
    rule = raw["rule"]
    pipeline = rule["pipeline"]
    if not isinstance(pipeline, list) or not pipeline:
        raise ConfigError("rule.pipeline 必须是非空数组")
    unknown = [s for s in pipeline if s not in STEP_REGISTRY]
    if unknown:
        raise ConfigError(f"rule.pipeline 含未登记步骤: {unknown}；可用步骤: {sorted(STEP_REGISTRY)}")
    q = rule["quantize_nes"]
    if q.get("distance_space", "rgb") not in VALID_DISTANCE_SPACES:
        raise ConfigError(f"quantize_nes.distance_space 非法: {q.get('distance_space')!r}")
    if q.get("tie_break", "lowest_index") not in VALID_TIE_BREAKS:
        raise ConfigError(f"quantize_nes.tie_break 非法: {q.get('tie_break')!r}")
    ol = rule.get("outline", {})
    if ol.get("enabled", False):
        if not isinstance(ol.get("palette_index"), int):
            raise ConfigError("outline.enabled=true 时 palette_index 必须为整数")
        if not isinstance(ol.get("width"), int) or ol["width"] < 1:
            raise ConfigError("outline.enabled=true 时 width 必须 >= 1")
    rz = rule.get("resize_nearest", {})
    if rz.get("enabled", False):
        has_scale = isinstance(rz.get("scale"), (int, float)) and rz["scale"] > 0
        has_wh = isinstance(rz.get("width"), int) and isinstance(rz.get("height"), int) and rz["width"] > 0 and rz["height"] > 0
        if not has_scale and not has_wh:
            raise ConfigError("resize_nearest.enabled=true 时必须提供合法 scale 或 width/height（不兜底默认尺寸）")
    return RedrawConfig(
        roots=list(raw["roots"]),
        extensions=[e.lower() for e in exts],
        include=list(raw["include"]),
        exclude=list(raw["exclude"]),
        output=dict(raw["output"]),
        rule=dict(rule),
        manifest=dict(raw["manifest"]),
        log=dict(raw["log"]),
        limits=dict(raw["limits"]),
        fail_on_any_error=bool(raw["fail_on_any_error"]),
        raw=raw,
    )


# ---------------------------------------------------------------------------
# 重绘规则步骤注册表（每步：确定性、无随机源；参数全部来自配置）
# ---------------------------------------------------------------------------

def _load_palette(palette_source: str) -> np.ndarray:
    """调色板来自游戏数据文件（data/assets/palette.json 的 raw 数组），不硬编码色值。"""
    p = PROJECT_ROOT / palette_source
    if not p.is_file():
        raise ConfigError(f"调色板数据文件不存在: {p}")
    data = json.loads(p.read_text(encoding="utf-8"))
    raw = data.get("raw")
    if not isinstance(raw, list) or not raw:
        raise ConfigError(f"调色板文件缺 raw 数组: {p}")
    pal = np.asarray(raw, dtype=np.int16)
    if pal.ndim != 2 or pal.shape[1] != 3:
        raise ConfigError(f"调色板 raw 必须为 N×3 RGB 数组，当前 shape={pal.shape}")
    return pal


def step_quantize_nes(img: Image.Image, pal: np.ndarray, params: dict) -> Image.Image:
    """统一重绘规则核心：把每张图的 RGB 重投影到 NES 64 色调色板（最近色，并列取最低索引，确定性）。"""
    skip_transparent = bool(params.get("skip_fully_transparent", True))
    arr = np.asarray(img.convert("RGBA")).copy()  # (H, W, 4) uint8
    alpha = arr[..., 3]
    mask = alpha > 0 if skip_transparent else np.ones(alpha.shape, dtype=bool)
    if not mask.any():
        return img  # 全透明图：内容不变（确定性）
    rgb = arr[..., :3][mask]                                  # (N, 3)
    uniq, inv = np.unique(rgb, axis=0, return_inverse=True)   # 唯一色 -> 索引，加速
    # 欧氏距离（RGB）：(U,1,3)-(1,P,3)，argmin 遇并列取首个 = 最低调色板索引
    d = ((uniq[:, None, :].astype(np.int32) - pal[None, :, :].astype(np.int32)) ** 2).sum(axis=2)
    nearest = d.argmin(axis=1)                                # (U,)
    arr[..., :3][mask] = pal[nearest][inv].astype(np.uint8)
    return Image.fromarray(arr, mode="RGBA")


def step_trim_transparent_border(img: Image.Image, params: dict) -> Image.Image:
    if img.mode != "RGBA":
        img = img.convert("RGBA")
    bbox = img.getchannel("A").getbbox()
    if bbox is None:
        return img
    cropped = img.crop(bbox)
    if params.get("keep_min_size", True):
        orig_w, orig_h = img.size
        if cropped.size != (orig_w, orig_h):
            canvas = Image.new("RGBA", (orig_w, orig_h), (0, 0, 0, 0))
            canvas.paste(cropped, (bbox[0], bbox[1]))
            return canvas
    return cropped


def step_outline(img: Image.Image, pal: np.ndarray, params: dict) -> Image.Image:
    if img.mode != "RGBA":
        img = img.convert("RGBA")
    width = int(params.get("width", 1))
    thr = int(params.get("alpha_threshold", 128))
    idx = int(params["palette_index"])
    if not (0 <= idx < len(pal)):
        raise FileProcessError(f"outline.palette_index 越界: {idx}（调色板 {len(pal)} 色）")
    color = tuple(int(c) for c in pal[idx])
    mask = img.getchannel("A").point(lambda v: 255 if v >= thr else 0)
    grown = mask
    for _ in range(width):
        grown = grown.filter(ImageFilter.MaxFilter(3))
    ring = Image.eval(ImageChops.difference(grown, mask), lambda v: 255 if v > 0 else 0)
    solid = Image.new("RGBA", img.size, color + (255,))
    img.paste(solid, (0, 0), ring)
    return img


def step_resize_nearest(img: Image.Image, params: dict) -> Image.Image:
    scale = params.get("scale")
    w, h = img.size
    if isinstance(scale, (int, float)) and scale > 0:
        w2, h2 = max(1, round(w * scale)), max(1, round(h * scale))
    else:
        w2, h2 = int(params["width"]), int(params["height"])
    return img.resize((w2, h2), Image.NEAREST)


STEP_REGISTRY = {
    "quantize_nes": step_quantize_nes,           # 需调色板
    "trim_transparent_border": step_trim_transparent_border,
    "outline": step_outline,                     # 需调色板
    "resize_nearest": step_resize_nearest,
}
STEPS_NEED_PALETTE = {"quantize_nes", "outline"}


def apply_pipeline(img: Image.Image, cfg: RedrawConfig, pal: np.ndarray) -> Image.Image:
    for name in cfg.rule["pipeline"]:
        fn = STEP_REGISTRY[name]
        params = cfg.rule.get(name, {})
        if name in STEPS_NEED_PALETTE:
            img = fn(img, pal, params)
        else:
            img = fn(img, params)
    return img


def rule_hash(cfg: RedrawConfig) -> str:
    payload = json.dumps(cfg.rule, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


# ---------------------------------------------------------------------------
# 遍历与输出路径
# ---------------------------------------------------------------------------

def discover(cfg: RedrawConfig, logger: logging.Logger) -> list:
    """按 include/exclude 通配规则遍历 roots，返回 (源路径, 输出相对路径) 列表（去重、保序）。"""
    found: dict = {}
    for root_rel in cfg.roots:
        root = PROJECT_ROOT / root_rel
        if not root.is_dir():
            raise ConfigError(f"资源目录不存在: {root}（roots 配置项）")
        for dirpath, dirnames, filenames in os.walk(root, followlinks=False):
            dirnames.sort()
            for name in sorted(filenames):
                src = Path(dirpath) / name
                if src.suffix.lower() not in cfg.extensions:
                    continue
                rel = src.relative_to(root).as_posix()
                if not any(fnmatch.fnmatch(rel, pat) for pat in cfg.include):
                    continue
                if any(fnmatch.fnmatch(rel, pat) for pat in cfg.exclude):
                    continue
                if src in found:
                    continue
                found[src] = rel
    items = sorted(found.items(), key=lambda kv: kv[1])
    logger.info("发现待处理图片: %d 个（roots=%d）", len(items), len(cfg.roots))
    return items


def output_path(cfg: RedrawConfig, src: Path, rel: str) -> Path:
    if cfg.output["mode"] == "mirror":
        return PROJECT_ROOT / cfg.output["dir"] / rel
    return src  # in_place


def sha256_file(p: Path) -> str:
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def save_image(img: Image.Image, dst: Path, cfg: RedrawConfig):
    dst.parent.mkdir(parents=True, exist_ok=True)
    tmp = dst.with_name(dst.name + ".tmp")
    ext = dst.suffix.lower()
    if ext in JPEG_EXTS:
        img.convert("RGB").save(tmp, format="JPEG", quality=cfg.output["jpeg_quality"])
    elif ext == ".gif":
        img.save(tmp, format="GIF")
    else:
        img.save(tmp, format="PNG", compress_level=cfg.output["png_compress_level"])
    os.replace(tmp, dst)  # 原子替换，中断不留半文件


# ---------------------------------------------------------------------------
# 主流程
# ---------------------------------------------------------------------------

def main() -> int:
    ap = argparse.ArgumentParser(description="项目素材图片批量重绘（规则/路径/阈值全部配置驱动）")
    ap.add_argument("--config", default=os.environ.get("REDRAW_CONFIG"),
                    help="配置文件路径（JSON；也可用环境变量 REDRAW_CONFIG）")
    ap.add_argument("--dry-run", action="store_true", help="只遍历与试算，不写任何文件")
    ap.add_argument("--force", action="store_true", help="忽略 manifest 跳过判定，全部重处理")
    args = ap.parse_args()

    if not args.config:
        print("[CONFIG-ERROR] 未提供 --config 且环境变量 REDRAW_CONFIG 未设置", file=sys.stderr)
        return 2

    # --- 配置（失败即退出码 2，不写任何文件）---
    try:
        cfg = load_config(Path(args.config).resolve())
    except ConfigError as e:
        print(f"[CONFIG-ERROR] {e}", file=sys.stderr)
        return 2

    logger = setup_logging(PROJECT_ROOT / cfg.log["dir"], cfg.log["level"])
    logger.info("==== redraw_batch v%s 启动 ====", TOOL_VERSION)
    logger.info("配置: %s | 规则: %s | pipeline=%s | 输出模式: %s | dry_run=%s force=%s",
                args.config, cfg.rule["name"], cfg.rule["pipeline"], cfg.output["mode"],
                args.dry_run, args.force)

    try:
        items = discover(cfg, logger)
        rhash = rule_hash(cfg)
        logger.info("规则 hash: %s", rhash)
        pal = _load_palette(cfg.rule["palette_source"])
        logger.info("调色板: %s 色（来自 %s）", len(pal), cfg.rule["palette_source"])
    except ConfigError as e:
        logger.error("[CONFIG-ERROR] %s", e)
        return 2

    # --- manifest（幂等/可重复执行）---
    manifest_path = PROJECT_ROOT / cfg.manifest["path"]
    manifest = {"tool": f"redraw_batch/{TOOL_VERSION}", "rule_hash": rhash, "entries": {}}
    if manifest_path.is_file():
        try:
            old = json.loads(manifest_path.read_text(encoding="utf-8"))
            if old.get("rule_hash") == rhash:
                manifest = old
                manifest.setdefault("entries", {})
            else:
                logger.info("规则 hash 变化，manifest 旧条目全部失效，将全量重处理")
        except (json.JSONDecodeError, OSError) as e:
            logger.warning("manifest 读取失败，按空 manifest 处理: %s", e)

    ok = skip = err = 0
    errors: list = []
    t0 = time.time()
    for src, rel in items:
        try:
            fbytes = src.stat().st_size
            if fbytes > cfg.limits["max_file_bytes"]:
                raise FileProcessError(f"文件超限 {fbytes}B > max_file_bytes={cfg.limits['max_file_bytes']}")
            with Image.open(src) as im0:
                w, h = im0.size
                if w * h > cfg.limits["max_pixels"]:
                    raise FileProcessError(f"像素超限 {w}x{h} > max_pixels={cfg.limits['max_pixels']}")
                fmt0 = im0.format
                img = im0.convert("RGBA") if fmt0 == "GIF" else im0.copy()

            dst = output_path(cfg, src, rel)
            src_sha = sha256_file(src)

            # 跳过判定：源未变 + 规则未变 + 输出存在且 hash 吻合
            if cfg.manifest["skip_unchanged"] and not args.force and not args.dry_run:
                ent = manifest["entries"].get(rel)
                if ent and ent.get("src_sha256") == src_sha and dst.is_file() \
                        and sha256_file(dst) == ent.get("out_sha256"):
                    logger.info("[SKIP] %s（源/规则/输出均未变）", rel)
                    skip += 1
                    continue

            if args.dry_run:
                logger.info("[DRY ] %s（%s %dx%d，将执行: %s）", rel, fmt0, w, h,
                            " -> ".join(cfg.rule["pipeline"]))
                ok += 1
                continue

            # 处理（in_place 模式先备份）
            if cfg.output["mode"] == "in_place":
                bak = src.parent / cfg.output["in_place_backup_subdir"] / src.name
                bak.parent.mkdir(parents=True, exist_ok=True)
                if not bak.exists():
                    bak.write_bytes(src.read_bytes())
                    logger.info("[BAK ] %s -> %s", rel, bak.relative_to(PROJECT_ROOT))

            out = apply_pipeline(img, cfg, pal)
            save_image(out, dst, cfg)
            out_sha = sha256_file(dst)
            manifest["entries"][rel] = {
                "src_sha256": src_sha,
                "out_sha256": out_sha,
                "src_size": [w, h],
                "out_size": list(out.size),
                "format": fmt0,
                "steps": list(cfg.rule["pipeline"]),
            }
            logger.info("[OK  ] %s（%s %dx%d -> %dx%d，规则 %s）",
                        rel, fmt0, w, h, out.size[0], out.size[1], cfg.rule["name"])
            ok += 1
        except Exception as e:  # 单文件失败不中断整批
            err += 1
            errors.append({"file": rel, "error": f"{type(e).__name__}: {e}"})
            logger.exception("[ERR ] %s: %s", rel, e)

    # --- manifest 落盘（dry-run 不写）---
    if not args.dry_run:
        manifest_path.parent.mkdir(parents=True, exist_ok=True)
        tmp = manifest_path.with_name(manifest_path.name + ".tmp")
        tmp.write_text(json.dumps(manifest, ensure_ascii=False, indent=2, sort_keys=True), encoding="utf-8")
        os.replace(tmp, manifest_path)
        logger.info("manifest: %s（%d 条目）", manifest_path, len(manifest["entries"]))

    summary = {
        "tool": f"redraw_batch/{TOOL_VERSION}",
        "rule": cfg.rule["name"],
        "rule_hash": rhash,
        "pipeline": list(cfg.rule["pipeline"]),
        "output_mode": cfg.output["mode"],
        "output_dir": None if cfg.output["mode"] == "in_place" else cfg.output["dir"],
        "dry_run": args.dry_run,
        "force": args.force,
        "total": len(items),
        "ok": ok,
        "skip": skip,
        "error": err,
        "elapsed_sec": round(time.time() - t0, 3),
        "errors": errors,
    }
    logger.info("==== 汇总: total=%d ok=%d skip=%d error=%d 耗时 %.3fs ====",
                len(items), ok, skip, err, summary["elapsed_sec"])
    if not args.dry_run:
        sp = Path(cfg.output["dir"]) / "run_summary.json" if cfg.output["mode"] == "mirror" \
            else PROJECT_ROOT / cfg.log["dir"] / "run_summary.json"
        sp = PROJECT_ROOT / sp if not sp.is_absolute() else sp
        sp.parent.mkdir(parents=True, exist_ok=True)
        sp.write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
        logger.info("汇总: %s", sp)

    if err and cfg.fail_on_any_error:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())