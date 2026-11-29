#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""文档一致性门禁（docs 治理）—— 检查跨文档事实一致性，退出码非 0 即阻塞。

检查项：
 1. 旗标引用闭合：周目方案/索引/总纲/修仙体系 引用的 pt{n}_flag_* 必须在 旗标网.md 注册
    （支持通式 pt{n}_flag_sky_{k} / pt{n}_flag_tiancai_{k} 的具体实例化与通配写法 pt{n}_flag_*）。
 2. 周目主题名一致：GDD §3 / 周目分层索引 / 周目目录 三处同名。
 3. 相对路径无死链（docs 目录内 .md 链接）。
 4. 无绝对路径残留（C:/ 或 D:/ 形式，排除散文中的反例引用行）。
 5. 十二周目主题数据连续、契包绑定正确、flag hooks 已注册，且无旧镜像换阵营配置。
"""
import argparse
import io
import json
import os
import re
import sys

FLAG_RE = re.compile(r"\bpt\d+_flag_[a-z0-9_]*")
WILDCARD_RE = re.compile(r"\bpt\d+_flag_[a-z0-9_]*\*")
THEMES = ["凡尘三国", "裂天初临", "仙道棋局", "宗门时代", "魔道禁区",
          "域外战场", "天庭秩序", "镜像反转", "轮回初醒", "大道归一",
          "道外纪元", "万象归墟"]
DETAIL_THEMES = THEMES[:10]
PACT_PACKS = ["classic", "qi", "fate", "sect", "demon", "outer",
              "heaven", "mirror", "chaos", "chaos", "epoch", "nexus"]


def read(p):
    return io.open(p, encoding="utf-8").read()


def collect_md(root, skip=("历史归档",)):
    out = []
    for dirpath, _, files in os.walk(root):
        if any(s in dirpath for s in skip):
            continue
        for f in files:
            if f.endswith(".md"):
                out.append(os.path.join(dirpath, f))
    return out


def registered_flags(reg_src):
    """现行注册 id 集合 + 通式前缀集合；废止说明不算注册。
    通式 = 旗标网中形如 pt{n}_flag_<名>_{k} 的行（如 sky/tiancai/mercy），
    其具体实例化（pt7_flag_sky_31 / pt1_flag_mercy_2）视为已覆盖。"""
    active_src = "\n".join(
        line for line in reg_src.splitlines()
        if "废止" not in line and "不再注册" not in line
    )
    ids = set(FLAG_RE.findall(active_src))
    prefixes = set()
    for m in re.finditer(r"pt\{n\}_flag_([a-z0-9]+)_\{[a-z]\}", active_src):
        prefixes.add((m.group(1),))
    return ids, prefixes


def is_registered(fid, ids, prefixes):
    """已注册 / 通式实例 / 通配写法（pt{n}_flag_*、pt{n}_flag_xxx_、pt{n}_flag_xxx_k）均视为已覆盖。"""
    if fid in ids:
        return True
    # 通式实例化：pt7_flag_sky_31 ← pt{n}_flag_sky_{k}；pt1_flag_mercy_2 ← pt{n}_flag_mercy_{m}
    m = re.match(r"pt(\d+)_flag_([a-z0-9]+)_\d+", fid)
    if m and (m.group(2),) in prefixes:
        return True
    # 通式/通配写法：结尾带 _ 或 _k（模板占位）
    if fid.endswith("_") or fid.endswith("_k"):
        return True
    return False


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    args = ap.parse_args()
    root = args.root
    docs = os.path.join(root, "docs")
    problems = []

    reg_path = os.path.join(docs, "详细设计", "旗标网.md")
    if not os.path.exists(reg_path):
        print("缺少旗标网.md，无法校验旗标闭合", file=sys.stderr)
        return 2
    reg_src = read(reg_path)
    ids, prefixes = registered_flags(reg_src)

    files = collect_md(docs)
    for p in files:
        s = read(p)
        for line_no, line in enumerate(s.splitlines(), 1):
            for fid in set(FLAG_RE.findall(line)):
                # 权威文档可保留明确的废止说明；现行写点、hooks 和门控不得豁免。
                if fid == "pt9_flag_one" and ("旧 `pt9_flag_one`" in line or "废止" in line):
                    continue
                if not is_registered(fid, ids, prefixes):
                    problems.append(f"[旗标未注册] {os.path.relpath(p, root)}:{line_no}: {fid}")

    gdd = read(os.path.join(docs, "游戏总纲.md"))
    idx = read(os.path.join(docs, "周目分层", "索引.md"))
    for t in THEMES:
        if t not in gdd:
            problems.append(f"[主题名缺 GDD] {t}")
        if t not in idx:
            problems.append(f"[主题名缺索引] {t}")
    for t in DETAIL_THEMES:
        dirs = [x for x in os.listdir(os.path.join(docs, "周目分层")) if x.endswith(t)] if os.path.isdir(os.path.join(docs, "周目分层")) else []
        if not dirs:
            problems.append(f"[主题名缺目录] {t}")

    themes_path = os.path.join(root, "game", "data", "worldthemes.json")
    themes = []
    try:
        with io.open(themes_path, encoding="utf-8-sig") as f:
            theme_data = json.load(f)
        themes = theme_data if isinstance(theme_data, list) else theme_data.get("themes", [])
        if [t.get("cycle") for t in themes] != list(range(1, 13)):
            problems.append("[主题数据] cycle 必须为连续的 1—12")
        if [t.get("theme") for t in themes] != THEMES:
            problems.append("[主题数据] theme 与十二周目权威名称或顺序不一致")
        if [t.get("pact_pack") for t in themes] != PACT_PACKS:
            problems.append("[主题数据] pact_pack 与方案裁决 R10 不一致")
        if len(themes) == 12:
            if "_mirrorFactions" in json.dumps(themes[7], ensure_ascii=False):
                problems.append("[主题数据] cycle=8 仍含旧 _mirrorFactions 换阵营配置")
            if "pt9_flag_one" in themes[8].get("flag_hooks", []):
                problems.append("[主题数据] cycle=9 仍引用已废止 pt9_flag_one")
            disabled = {m.get("target"): m.get("value") for m in themes[11].get("rule_modifiers", [])}
            for target in ("imprintEnabled", "metaStatBonusEnabled", "freeHeatEnabled"):
                if disabled.get(target) is not False:
                    problems.append(f"[主题数据] cycle=12 必须禁用 {target}")
        for t in themes:
            cycle = t.get("cycle", "?")
            for fid in t.get("flag_hooks", []):
                if not is_registered(fid, ids, prefixes):
                    problems.append(f"[主题旗标未注册] cycle={cycle}: {fid}")
    except (OSError, ValueError, TypeError, AttributeError) as exc:
        problems.append(f"[主题数据] 无法解析 worldthemes.json: {exc}")

    link_re = re.compile(r"\]\(([^)#]+\.md)(?:#[^)]*)?\)")
    for p in files:
        s = read(p)
        for m in link_re.finditer(s):
            target = os.path.normpath(os.path.join(os.path.dirname(p), m.group(1)))
            if not os.path.exists(target):
                problems.append(f"[死链] {os.path.relpath(p, root)} -> {m.group(1)}")

    abs_re = re.compile(r"(?<![\w`])([A-Za-z]:[\\/][A-Za-z0-9_\\.\-]+)")
    for p in files:
        for i, line in enumerate(read(p).splitlines(), 1):
            if "无绝对路径" in line or "无 `C:" in line or "无 `D:" in line:
                continue
            for m in abs_re.finditer(line):
                problems.append(f"[绝对路径] {os.path.relpath(p, root)}:{i} -> {m.group(1)}")

    print(f"检查文件 {len(files)} 篇；注册旗标 {len(ids)} 个；通式 {sorted(prefixes)}；主题数据 {len(themes)} 条")
    if problems:
        print(f"\n✗ 发现 {len(problems)} 个问题：")
        for x in problems:
            print("  " + x)
        return 1
    print("\n✓ 文档一致性门禁通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
