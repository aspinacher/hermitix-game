#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""文档一致性门禁（docs 治理）—— 检查跨文档事实一致性，退出码非 0 即阻塞。

检查项：
 1. 旗标引用闭合：复刻方案/索引/总纲等文档引用的 pt{n}_flag_* 必须在 旗标网.md 注册
    （支持通式 pt{n}_flag_sky_{k} / pt{n}_flag_tiancai_{k} 的具体实例化与通配写法 pt{n}_flag_*）。
 2. 相对路径无死链（docs 目录内 .md 链接）。
 3. 无绝对路径残留（C:/ 或 D:/ 形式，排除散文中的反例引用行）。

B1 拆壳订正：一周目复刻立项后，「周目主题名三处一致」（原 GDD §3 / 周目分层索引 / 周目目录）
与 game/data/worldthemes.json 十二周目主题契包数据两项检查随修仙多周目体系一并移除；
一周目范围内旗标（pt{cycle}_* 恒展开为 pt1_*）仍按第 1 项闭合校验。
"""
import argparse
import io
import os
import re
import sys


FLAG_RE = re.compile(r"\bpt\d+_flag_[a-z0-9_]*")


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
        # B1 拆壳后旧旗标网.md 已随周目分层文档树移除；注册表缺失按空注册表处理——
        # 文档一旦引用 pt{n}_flag_* 即报「旗标未注册」，无引用则本项空过（不静默放行已注册项）。
        print("提示：docs/详细设计/旗标网.md 不存在，按空注册表校验旗标闭合", file=sys.stderr)
        reg_src = ""
    else:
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

    print(f"检查文件 {len(files)} 篇；注册旗标 {len(ids)} 个；通式 {sorted(prefixes)}")
    if problems:
        print(f"\n✗ 发现 {len(problems)} 个问题：")
        for x in problems:
            print("  " + x)
        return 1
    print("\n✓ 文档一致性门禁通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
