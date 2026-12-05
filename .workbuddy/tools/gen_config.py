#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""gen_config.py — CL-66：Excel 配置加载器（素材生成参数唯一事实源，脚本禁硬编码）。"""
from pathlib import Path

XLSX = Path(__file__).resolve().parent.parent.parent / "data" / "素材生成配置_v1.xlsx"
_cache = None


def load():
    global _cache
    if _cache is not None:
        return _cache
    from openpyxl import load_workbook
    wb = load_workbook(XLSX, data_only=True)
    cfg = {}

    # 生成参数
    ws = wb["生成参数"]
    for row in ws.iter_rows(min_row=2, values_only=True):
        if row[0] is None:
            continue
        cfg[row[0]] = row[1]

    # 提示词
    prompts = {"direction_words": {}, "frame_words": {}}
    ws = wb["提示词"]
    for row in ws.iter_rows(min_row=2, values_only=True):
        if not row or row[0] is None:
            continue
        cat, key, val = row[0], row[1], row[2]
        if cat == "风格":
            prompts.setdefault("style", {})[key] = val
        elif cat == "场景":
            prompts.setdefault("scene", {})[key] = val
        elif cat == "负面":
            prompts.setdefault("negative", {})[key] = val
        elif cat == "方向词":
            prompts["direction_words"][key] = val
        elif cat == "帧词":
            prompts["frame_words"][key.replace("frame_", "")] = val
    cfg["prompts"] = prompts

    # 设计词表
    designs = {}
    ws = wb["设计词表"]
    for row in ws.iter_rows(min_row=2, values_only=True):
        if not row or row[0] is None:
            continue
        designs[row[0]] = {"category": row[1], "prompt": row[2]}
    cfg["designs"] = designs

    # 骨架规格
    skel = {}
    ws = wb["骨架规格"]
    for row in ws.iter_rows(min_row=2, values_only=True):
        if row[0] is not None:
            skel[row[0]] = row[1]
    cfg["skeleton"] = skel

    # 兵器表
    weapons = {}
    ws = wb["兵器表"]
    for row in ws.iter_rows(min_row=2, values_only=True):
        if not row or row[0] is None:
            continue
        weapons[row[0]] = {"name": row[1], "prompt": row[2], "bind": str(row[3] or "").split(",")}
    cfg["weapons"] = weapons

    # 挂点偏移
    attach = {}
    ws = wb["挂点偏移"]
    for row in ws.iter_rows(min_row=2, values_only=True):
        if row[0] is not None:
            attach[row[0]] = [row[1], row[2]]
    cfg["attachments"] = attach

    _cache = cfg
    return cfg


def prompt_for(cid, direction, frame):
    """拼装某角色某方向某帧的完整 prompt（配置驱动）。"""
    cfg = load()
    p = cfg["prompts"]
    d = cfg["designs"][cid]["prompt"]
    parts = [d, p["direction_words"][direction], p["frame_words"].get(str(frame), ""), p["scene"]["standalone"]]
    return ", ".join(x for x in parts if x)


def negative(bg=True):
    cfg = load()
    p = cfg["prompts"]
    return p["negative"]["base"] if bg else p["negative"]["weapon"]
