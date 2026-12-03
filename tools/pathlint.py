#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""pathlint.py — 路径引用静态检查（防"文件不存在/目录输出错了"复发）

背景：工程结构变更（如 rotk-myriad 扁平化，game/ 子目录消失）后，脚本/配置/文档里
硬编码的旧路径不会自动失效——直到运行/消费时才报"文件不存在"。本工具把这类断裂
从"运行期才炸"提前到"提交前可查"。

检查对象：
  - 绝对路径引用：D:/... （含 /d/ 归一化；允许路径中含空格，如桌面 ROM 中文名）
  - 工程内相对引用：以已知顶层目录名开头的路径（rotk-myriad/、research/、.workbuddy/、
    tools/、docs/、.rom-research/），按 --root（默认工作区根）解析；rotk-myriad 内部文件里的 docs/...
     shorthand 同时按 rotk-myriad 子根试解析（两处均不存在才判断裂）
误报抑制：
  - http(s):// URL、res:// 、user:// 、含 % { } < > * ? [ ] 的（格式串/通配符/占位符）不判
  - 引用须以已知扩展名结尾或本身已存在，否则视为行文片段（散文）不判
  - 行内标注「待建/待落地/TODO」的引用=有意前瞻引用（登记的计划产物），不判存在性
  - 写出目标（open(path,'w')、--out default、OUT=...、makedirs(path)）：产物路径允许
    尚不存在（跑之前本就没有）；目录拼错由运行期 open() 自己抛错
  - 通配引用（紧跟 * ，如 交接_2026-12-01*.md、screen_*.png）：按字面前缀的父目录判存在
  - .git/__pycache__/node_modules 不扫描
  - 默认只扫"活跃面"（工具脚本/配置/门禁/当前工程与文档）；历史归档
    （memory 日志、旧交接文档、.task-memory、.tmp、_backup、快照、历史归档目录、
    cl32_manifest* 迁移快照）按定义含旧结构路径，不默认扫描——确需查时用
    --include-historical 显式纳入
  - research/xiuxian-reference/（修仙版，2026-11-29 用户裁决保留的历史快照，其 docs/...
    shorthand 按该方向的旧工程根解析）不在默认检查面；只在 --targets 显式列出时检查
  - --exclude 追加排除目录；--allow 追加白名单前缀

输出：每个断裂引用给出 文件:行号 + 引用原文 + 解析路径，退出码 1（供门禁串联）。
配置外置：targets/扩展名/排除/白名单均可 CLI 覆盖（反硬编码）。
"""
import argparse, os, re, sys

SCAN_EXTS = ('.py', '.json', '.sh', '.md', '.cs', '.cfg', '.godot', '.tscn', '.txt', '.csv', '.log', '.wxs')
KNOWN_FILE_EXTS = ('.py', '.json', '.png', '.jpg', '.jpeg', '.csv', '.md', '.sh', '.cs', '.cfg',
                   '.godot', '.tscn', '.txt', '.log', '.wxs', '.nes', '.import', '.bat', '.ps1',
                   '.7z', '.msi', '.exe', '.yml', '.yaml', '.html', '.xml', '.ts', '.js')
# 绝对路径（D:/ 或 /d/）或工程内相对路径（已知顶层目录开头）；不含空白，空白另行贪心扩展。
# 排除字符：ASCII 分隔/闭合符 + 全角闭合标点（）【】「」『』、。，（逗号夹在路径后很常见）
PATH_TAIL = r'[^\s"\'`,;:)\]}|（(）)【】「」『』、。，\\*?[\]]+'
ABS_PAT = re.compile(r'(?<![\w.])((?:D:|/d/)' + PATH_TAIL + r')')
REL_PAT = re.compile(r'(?<![\w./-])((?:rotk-myriad|research|\.workbuddy|tools|docs|\.rom-research)/' + PATH_TAIL + r')')
URL_PAT = re.compile(r'^[a-z][a-z0-9+.-]*://')
SKIP_PREFIX = ('res://', 'user://', 'http://', 'https://')
SKIP_CHARS = ('%', '{', '}', '<', '>', '*', '?', '[', ']')
HIST_MARKERS = ('memory', '.task-memory', '.tmp', '_backup', '_trash_', '快照', '历史归档', '回收站',
                'cl32_manifest', 'patch_p', 'report.json')  # report.json=探针跑测记录（历史 provenance，非活引用）
PLACEHOLDER = ('YYYY', 'MM-DD', '<', '>')


def norm_abs(p):
    p = p.replace('\\', '/')
    if p.lower().startswith('/d/'):
        p = 'D:/' + p[3:]
    return p


def extend_spaces(line, start, cand, is_abs):
    """路径含空格（如 Desktop 上的中文 ROM 名）：
    在候选不以已知扩展名结尾时，按空白向后贪心合并，直到扩展名命中或已存在。"""
    def ex(t):
        return os.path.exists(norm_abs(t)) if is_abs else False
    pos = start
    while not cand.lower().endswith(KNOWN_FILE_EXTS):
        rest = line[pos:]
        if not rest.startswith(' '):
            break
        nxt = rest[1:].split(' ')[0].rstrip('\'"),;')  # 剥掉行文伴随的引号/逗号/括号
        if not nxt or any(c in nxt for c in SKIP_CHARS):
            break
        trial = cand + ' ' + nxt
        pos += 1 + len(nxt)
        if trial.lower().endswith(KNOWN_FILE_EXTS) or ex(trial):
            cand = trial
        else:
            break
    return cand


def has_existing_ancestor(cand, is_abs, rel_top):
    """无扩展名候选的兜底判定：≥3 段且其某一级祖先目录存在 → 视为真实目录引用
    （防扁平化前的旧结构目录引用被当散文漏过）；2 段候选（如散文里的 'docs/00'）
    太像行文简写，不判。"""
    parts = [p for p in cand.replace('\\', '/').split('/') if p]
    if len(parts) < 3:
        return False
    base = norm_abs(parts[0]) if is_abs else rel_top
    for i in range(1, len(parts)):
        anc = os.path.join(base, *parts[:i])
        if os.path.isdir(anc):
            return True
    return is_abs and os.path.isdir(os.path.dirname(norm_abs(cand)))


def valid_ref(cand, is_abs, rel_top):
    if len(cand) < 4 or any(c in cand for c in SKIP_CHARS):
        return False
    if cand.startswith(SKIP_PREFIX) or URL_PAT.match(cand):
        return False
    if re.fullmatch(r'[\d.]+', cand):
        return False
    if any(m in cand for m in PLACEHOLDER):
        return False
    return (cand.lower().endswith(KNOWN_FILE_EXTS)
            or (is_abs and os.path.exists(norm_abs(cand)))
            or has_existing_ancestor(cand, is_abs, rel_top))


def glob_ok(cand, is_abs, rel_top, sub_tops):
    """通配引用（如 `.workbuddy/交接_2026-12-01*.md`、`screen_*.png`）：
    按字面前缀的父目录存在性判定——前缀目录在即引用有效（通配展开留给 shell/glob）。"""
    if is_abs:
        return os.path.isdir(os.path.dirname(norm_abs(cand)))
    return any(os.path.isdir(os.path.join(t, os.path.dirname(cand.replace('\\', '/'))))
               for t in [rel_top] + sub_tops)


def iter_refs(line, rel_top, sub_tops):
    # 行内标注「待建/待落地/TODO」的引用=有意前瞻引用（登记的计划产物），不判存在性
    if ('待建' in line) or ('待落地' in line) or ('TODO' in line):
        return
    for pat, kind in ((ABS_PAT, 'abs'), (REL_PAT, 'rel')):
        is_abs = kind == 'abs'
        for m in pat.finditer(line):
            cand = extend_spaces(line, m.end(), m.group(1), is_abs)
            if not valid_ref(cand, is_abs, rel_top):
                continue
            # 紧随其后的 * = 通配符引用（glob），改判前缀父目录存在性
            if line[m.end():m.end() + 1] == '*':
                if glob_ok(cand, is_abs, rel_top, sub_tops):
                    continue
                yield cand, (norm_abs(cand) if is_abs else os.path.join(rel_top, cand))
                continue
            if is_abs:
                yield cand, norm_abs(cand)
            else:
                rel = cand.replace('\\', '/')
                if any(os.path.exists(os.path.join(t, rel)) for t in [rel_top] + sub_tops):
                    continue  # 至少一个基下存在 → 引用有效
                yield cand, os.path.join(rel_top, rel)


def is_write_target(line, cand):
    """判定该行是否把 cand 当"写出目标"而非输入引用，允许尚不存在：
      1) open(...,'w'/'wb'/'a') / json.dump(...,open(...,'w'))
      2) 行级形态：`OUT = ... else "/abs/path"`、`--out default=r"..."`、
         `os.makedirs("/abs/path"`——输出目录/文件 CLI 默认值（候选常不含已知扩展名，
         此时 line 级判据优先于存在性检查）
    写出席位若拼错目录名，运行期 open()/save() 会自己抛错——本工具只闸"读到的输入断了"。"""
    import re as _re
    i = line.find(cand)
    if i < 0:
        return False
    tail = line[i + len(cand):i + len(cand) + 16]
    if _re.search(r"['\"]\s*,\s*['\"][warbx]+['\"]", tail):     # open(path,'w')
        return True
    if _re.search(r"""['"](,\s*['"][warbx]+['"])?\s*\)\s*$""", tail):  # makedirs("...")
        return True
    stripped = line.lstrip()
    if (_re.match(r"(?:OUT|OUTDIR|OUTPUT|OUT_DIR|out|output)\s*=", stripped, _re.I)
            or "--out" in stripped or re.search(r"\bout\s*=", stripped)):
        return True
    return False


def scan_file(p, rel_top, sub_tops, allow):
    out = []
    try:
        lines = open(p, encoding='utf-8', errors='ignore').read().splitlines()
    except OSError:
        return 0, out
    n = 0
    for ln, line in enumerate(lines, 1):
        for cand, target in iter_refs(line, rel_top, sub_tops):
            if any(cand.startswith(a) for a in allow):
                continue
            n += 1
            if os.path.exists(target):
                continue
            if is_write_target(line, cand):
                continue  # 写出目标：允许尚不存在
            out.append((p.replace('\\', '/'), ln, cand, target))
    return n, out


def scan_tree(root, rel_top, sub_tops, exclude, allow, include_hist):
    n, out = 0, []
    for dp, dn, fn in os.walk(root):
        dn[:] = [d for d in dn if d not in ('.git', '__pycache__', 'node_modules')
                 and not any(os.path.join(dp, d).startswith(e) for e in exclude)]
        for f in fn:
            if not f.endswith(SCAN_EXTS):
                continue
            p = os.path.join(dp, f)
            if any(p.startswith(e) for e in exclude):
                continue
            if not include_hist and (any(m in p for m in HIST_MARKERS)
                                     or os.path.basename(p).startswith('交接')):
                continue
            a, b = scan_file(p, rel_top, sub_tops, allow)
            n += a
            out.extend(b)
    return n, out


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    project_root = os.path.dirname(here)  # tools/ → 工作区根
    ap = argparse.ArgumentParser()
    ap.add_argument('--root', default=project_root, help='工作区根（相对路径引用按此解析）')
    ap.add_argument('--targets', nargs='*', default=[
        'rotk-myriad', 'research/tunshi-fc/工具链', 'tools', 'docs', 'README.md'],
        help='默认只扫这些活跃面（相对 --root 或绝对路径）；.workbuddy 本地工具另用全量扫')
    ap.add_argument('--exclude', action='append', default=[], help='追加排除目录')
    ap.add_argument('--allow', action='append', default=[], help='追加白名单引用前缀')
    ap.add_argument('--include-historical', action='store_true', help='纳入历史文档')
    args = ap.parse_args()
    root = os.path.abspath(args.root)
    exclude = [os.path.abspath(e) for e in args.exclude]
    # 子解析基：rotk-myriad 内部文件的 docs/<name>.md shorthand 按该子根再试一次
    sub_tops = [os.path.join(root, 'rotk-myriad')]
    n, broken = 0, []
    for t in args.targets:
        tp = t if os.path.isabs(t) else os.path.join(root, t)
        if not os.path.exists(tp):
            print('[pathlint] target missing: %s' % tp)
            return 2
        if os.path.isfile(tp):
            a, b = scan_file(tp, root, sub_tops, args.allow)
        else:
            a, b = scan_tree(tp, root, sub_tops, exclude, args.allow, args.include_historical)
        n += a
        broken.extend(b)
    print('[pathlint] refs=%d broken=%d' % (n, len(broken)))
    for p, ln, raw, t in broken:
        print('  BROKEN %s:%d  %s' % (p, ln, raw))
        print('         -> %s' % t)
    if broken:
        print('[pathlint] FAIL')
        return 1
    print('[pathlint] OK')
    return 0


if __name__ == '__main__':
    sys.exit(main())