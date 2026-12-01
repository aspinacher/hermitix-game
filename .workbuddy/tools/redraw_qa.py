# -*- coding: utf-8 -*-
"""redraw_qa.py — redraw_batch 输出集合的质量审计（只读，不修改任何图片）。

指标（对每张 src vs redrawn）：
  - alpha 一致性（逐像素相等比例，应=100%）
  - 尺寸一致性
  - SSIM（亮度通道，均匀窗 8×8，常量 C1/C2 标准公式）
  - 梯度幅度相关（Sobel，结构保持的关键指标；像素艺术尤其敏感）
  - 平均色距 RMS（RGB 欧氏，NES 化固有代价的量化）
  - 输出色数 / 是否全部 ⊆ NES 64 色
产出：out/redraw/qa_report.md（人读）+ out/redraw/qa_report.json（机读）+ contact_sheet.png（评审用对比总表）
"""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[2]
SRC_ROOT = PROJECT / "rotk-myriad" / "assets"
OUT_ROOT = PROJECT / ".workbuddy" / "tools" / "out" / "redraw" / "assets_redrawn"
REPORT_DIR = PROJECT / ".workbuddy" / "tools" / "out" / "redraw"
PAL = set(tuple(c) for c in json.loads(
    (PROJECT / "rotk-myriad" / "data" / "assets" / "palette.json").read_text(encoding="utf-8"))["raw"])


def box_mean(x: np.ndarray, k: int = 8) -> np.ndarray:
    """均匀窗均值（积分图实现，边界内缩）；x 为 2D float32。"""
    h, w = x.shape
    hh, ww = max(1, h - k + 1), max(1, w - k + 1)
    ii = np.pad(x.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
    ys = np.arange(hh)[:, None]
    xs = np.arange(ww)[None, :]
    a = ii[ys, xs]
    b = ii[ys, xs + k]
    c = ii[ys + k, xs]
    d = ii[ys + k, xs + k]
    return ((a + d - b - c) / (k * k)).astype(np.float32)


def ssim_gray(a: np.ndarray, b: np.ndarray, k: int = 8) -> float:
    """标准 SSIM（均匀窗，C1=(0.01*255)^2, C2=(0.03*255)^2），返回全图均值。"""
    x = a.astype(np.float32)
    y = b.astype(np.float32)
    ux, uy = box_mean(x, k), box_mean(y, k)
    vx = box_mean(x * x, k) - ux * ux
    vy = box_mean(y * y, k) - uy * uy
    vxy = box_mean(x * y, k) - ux * uy
    c1, c2 = (0.01 * 255) ** 2, (0.03 * 255) ** 2
    s = ((2 * ux * uy + c1) * (2 * vxy + c2)) / ((ux ** 2 + uy ** 2 + c1) * (vx + vy + c2))
    return float(np.clip(s, -1, 1).mean())


def grad_mag(gray: np.ndarray) -> np.ndarray:
    gx = np.gradient(gray.astype(np.float32), axis=1)
    gy = np.gradient(gray.astype(np.float32), axis=0)
    return np.sqrt(gx * gx + gy * gy)


def grad_corr(a: np.ndarray, b: np.ndarray) -> float:
    ga, gb = grad_mag(a).ravel(), grad_mag(b).ravel()
    ga = ga - ga.mean(); gb = gb - gb.mean()
    denom = float(np.sqrt((ga * ga).sum() * (gb * gb).sum()))
    return float((ga * gb).sum() / denom) if denom > 0 else 1.0


def lum(rgba: np.ndarray) -> np.ndarray:
    return (0.299 * rgba[..., 0] + 0.587 * rgba[..., 1] + 0.114 * rgba[..., 2])


def main() -> int:
    rows = []
    for src in sorted(SRC_ROOT.rglob("*.png")):
        rel = src.relative_to(SRC_ROOT).as_posix()
        dst = OUT_ROOT / rel
        if not dst.is_file():
            rows.append({"file": rel, "error": "输出缺失"}); continue
        a = np.asarray(Image.open(src).convert("RGBA"))
        b = np.asarray(Image.open(dst).convert("RGBA"))
        r = {"file": rel, "src_size": list(a.shape[1::-1]), "out_size": list(b.shape[1::-1])}
        r["size_ok"] = a.shape == b.shape
        r["alpha_identity"] = float((a[..., 3] == b[..., 3]).mean())
        op = a[..., 3] > 0
        ua, inv = np.unique(a[..., :3][op].reshape(-1, 3), axis=0, return_inverse=True)
        r["out_in_nes_palette"] = bool(set(
            map(tuple, np.unique(b[..., :3][op].reshape(-1, 3), axis=0).tolist())) <= PAL)
        r["out_color_count"] = int(len(np.unique(b[..., :3][op].reshape(-1, 3), axis=0)))
        diff = (a[..., :3][op].astype(np.int32) - b[..., :3][op].astype(np.int32))
        r["rgb_rms"] = float(np.sqrt((diff ** 2).sum(axis=1).mean()))
        r["ssim"] = ssim_gray(lum(a), lum(b))
        r["grad_corr"] = grad_corr(lum(a), lum(b))
        rows.append(r)

    ok = [r for r in rows if "error" not in r]
    def agg(key):
        return float(np.mean([r[key] for r in ok]))
    summary = {
        "files": len(rows),
        "size_all_ok": all(r.get("size_ok") for r in ok),
        "alpha_all_identity": all(abs(r["alpha_identity"] - 1.0) < 1e-9 for r in ok),
        "out_all_in_nes_palette": all(r["out_in_nes_palette"] for r in ok),
        "ssim_mean": agg("ssim"), "ssim_min": min(r["ssim"] for r in ok),
        "grad_corr_mean": agg("grad_corr"), "grad_corr_min": min(r["grad_corr"] for r in ok),
        "rgb_rms_mean": agg("rgb_rms"),
        "worst_ssim": sorted(ok, key=lambda r: r["ssim"])[:3],
        "worst_grad": sorted(ok, key=lambda r: r["grad_corr"])[:3],
    }

    lines = ["# redraw_batch 输出质量审计（QA）", "",
             f"- 文件数: {summary['files']}",
             f"- 尺寸一致: {summary['size_all_ok']}",
             f"- alpha 逐像素一致: {summary['alpha_all_identity']}",
             f"- 输出色全部 ⊆ NES 64 色: {summary['out_all_in_nes_palette']}",
             f"- SSIM 均值 / 最低: {summary['ssim_mean']:.4f} / {summary['ssim_min']:.4f}",
             f"- 梯度相关均值 / 最低: {summary['grad_corr_mean']:.4f} / {summary['grad_corr_min']:.4f}",
             f"- RGB 色距 RMS 均值: {summary['rgb_rms_mean']:.2f}",
             "", "| 文件 | SSIM | 梯度相关 | 色距RMS | 输出色数 |",
             "|---|---|---|---|---|"]
    for r in sorted(ok, key=lambda r: r["ssim"]):
        lines.append(f"| {r['file']} | {r['ssim']:.4f} | {r['grad_corr']:.4f} | {r['rgb_rms']:.2f} | {r['out_color_count']} |")
    (REPORT_DIR / "qa_report.md").write_text("\n".join(lines), encoding="utf-8")
    (REPORT_DIR / "qa_report.json").write_text(
        json.dumps({"summary": {k: v for k, v in summary.items() if k not in ("worst_ssim", "worst_grad")},
                    "files": rows}, ensure_ascii=False, indent=2), encoding="utf-8")

    # 评审用对比总表：左原图右重绘，2×N 网格
    picks = sorted(ok, key=lambda r: r["ssim"])
    picks = [r["file"] for r in picks]
    cell, pad, label = 96, 8, 14
    cols = 2
    rowsn = (len(picks) + cols - 1) // cols
    W = (cell + pad) * cols * 2 + pad
    H = rowsn * (cell + label + pad) + pad + 16
    from PIL import ImageDraw, ImageFont
    sheet = Image.new("RGB", (W, H), (24, 24, 28))
    d = ImageDraw.Draw(sheet)
    for i, rel in enumerate(picks):
        cx, cy = i % cols, i // cols
        x0 = pad + cx * (cell + pad) * 2
        y0 = pad + 16 + cy * (cell + label + pad)
        a = Image.open(SRC_ROOT / rel).convert("RGBA")
        b = Image.open(OUT_ROOT / rel).convert("RGBA")
        a.thumbnail((cell, cell)); b.thumbnail((cell, cell))
        sheet.paste(a, (x0, y0 + label), a)
        sheet.paste(b, (x0 + cell + pad, y0 + label), b)
        d.text((x0, y0), rel, fill=(235, 235, 235))
    d.text((pad, 2), f"redraft QA contact sheet  左=原图 右=重绘  SSIM均值={summary['ssim_mean']:.4f} 梯度相关均值={summary['grad_corr_mean']:.4f}（按 SSIM 升序，最不可辨者在最前）",
           fill=(255, 220, 120))
    sheet.save(REPORT_DIR / "contact_sheet.png")
    print(json.dumps(summary, ensure_ascii=False, indent=2, default=str)[:1200])
    return 0


if __name__ == "__main__":
    raise SystemExit(main())