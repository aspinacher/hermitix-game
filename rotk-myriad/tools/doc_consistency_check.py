#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""doc gate：重建工程文档一致性门禁（CL-22，2026-12-01 移植简化版）

检查项（任一 FAIL → 退出码 1）：
  D1  文档骨架存在：docs/游戏总纲.md、docs/文档地图.md、docs/06-变更日志.md
  D2  变更日志非空且含最近条目
  D3  总纲含里程碑表（## 里程碑 或 表格含"里程碑"）
  D4  文本键闭合：scripts/ 下 T("字面量") 与 T($"前缀{...}") 引用均在 data/text/*.json 有定义
      - 剥离 C# 注释与字符串外干扰；JSON 中以 "//" 开头的键为注释键，不参与
      - 插值键取首个 "{" 前的静态前缀做族校验（族内至少 1 个已定义键）
      - CL-24 增补：data/assets/npc_roles.json 的 labelKey 同计入引用集（动态引用防线）
      - 孤儿键（已定义无引用）仅 WARN 不计失败（CL-19 目标态=零孤儿）
  D5  i18n 对称：存在多语言 json 时键集必须一致（当前仅 zh_cn，Q-15 裁决后启用）
  D6  占位符元数一致（CL-19）：T("k", 实参...) 实参个数与键值 {n} 占位符个数相同，
      且占位符索引从 0 连续；不一致即 FAIL（string.Format 错参/花括号泄漏防线）
  D7  路径引用活路（CL-58）：外置 pathlint.py 扫活跃面所有 D:/... 与顶层目录相对引用，
      断裂即 FAIL（防"文件不存在/目录输出错了"复发；写出目标/通配/待建/历史归档已抑制误报）

退出码 0 = 全绿。用法：python tools/doc_consistency_check.py（cwd=rotk-myriad）
"""
import json
import os
import re
import sys
from datetime import date

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEXT_DIR = os.path.join(ROOT, 'data', 'text')
DOCS = os.path.join(ROOT, 'docs')
SCRIPTS = os.path.join(ROOT, 'scripts')

fails, warns = [], []


def fail(msg):
    fails.append(msg)


def warn(msg):
    warns.append(msg)


def strip_comments(src):
    """剥离 C# 行注释与块注释（保留字符串字面量内的 //）"""
    out = []
    i, n = 0, len(src)
    in_str = False
    while i < n:
        c = src[i]
        if in_str:
            if c == '\\':
                out.append(src[i:i + 2]); i += 2; continue
            if c == '"':
                in_str = False
            out.append(c); i += 1; continue
        if c == '"':
            in_str = True; out.append(c); i += 1; continue
        if c == '/' and i + 1 < n and src[i + 1] == '/':
            j = src.find('\n', i)
            i = n if j < 0 else j
            continue
        if c == '/' and i + 1 < n and src[i + 1] == '*':
            j = src.find('*/', i)
            i = n if j < 0 else j + 2
            continue
        out.append(c); i += 1
    return ''.join(out)


KEY_LIT = re.compile(r'\bT\("((?:[^"\\]|\\.)*)"')
KEY_INT = re.compile(r'\bT\(\$"([^"{]*)\{')
CALL_ARGS = re.compile(r'\bT\("((?:[^"\\]|\\.)*)"\s*(,)?')
PH_IDX = re.compile(r'\{(\d+)[^{}]*\}')


def collect_calls():
    """C# 调用点 [(key, 实参个数)]：T("k") 与 T("k", a, b)（T2.T 前缀由 \\bT\\( 匹配）。
    支持一层嵌套调用实参（如 T2.T("battle.crit")）；插值键 T($"...") 不在此列（无实参）。"""
    calls = []
    for dirpath, _, files in os.walk(SCRIPTS):
        for f in files:
            if not f.endswith('.cs'):
                continue
            src = strip_comments(open(os.path.join(dirpath, f), encoding='utf-8').read())
            for m in CALL_ARGS.finditer(src):
                key = m.group(1)
                if not m.group(2):
                    calls.append((key, 0))
                    continue
                i, commas, depth = m.end(), 0, 1
                while i < len(src) and depth > 0:
                    c = src[i]
                    if c == '(':                      # 跳过嵌套括号（实参内的调用/元组）
                        d, i = 1, i + 1
                        while i < len(src) and d > 0:
                            if src[i] == '(':
                                d += 1
                            elif src[i] == ')':
                                d -= 1
                            i += 1
                        continue
                    if c == ')':
                        depth -= 1
                    elif c == ',':
                        commas += 1
                    i += 1
                calls.append((key, commas + 1))
    return calls


def placeholders(v):
    """占位符索引集合 + 是否从 0 连续。"""
    idx = sorted({int(m.group(1)) for m in PH_IDX.finditer(v)})
    return idx, (idx == list(range(len(idx))))


def collect_refs():
    lits, prefixes = set(), set()
    for dirpath, _, files in os.walk(SCRIPTS):
        for f in files:
            if not f.endswith('.cs'):
                continue
            src = strip_comments(open(os.path.join(dirpath, f), encoding='utf-8').read())
            for m in KEY_LIT.finditer(src):
                lits.add(m.group(1))
            for m in KEY_INT.finditer(src):
                prefixes.add(m.group(1))
    return lits, prefixes


def collect_npc_label_keys():
    """npc_roles.json 的 labelKey 是文本表动态引用（CL-24 素材清单驱动地图 NPC 标签）：
    计入 D4 引用集（labelKey 未定义即 FAIL；同时消除动态引用键的孤儿误报）。"""
    p = os.path.join(ROOT, 'data', 'assets', 'npc_roles.json')
    keys = set()
    if not os.path.isfile(p):
        return keys
    try:
        for e in json.load(open(p, encoding='utf-8')):
            k = e.get('labelKey', '') if isinstance(e, dict) else ''
            if k and not k.startswith('//'):
                keys.add(k)
    except Exception as ex:
        warn('npc_roles.json 解析失败：%s' % ex)
    return keys


def looks_like_text_key(s):
    """CL-221：区分「文本表键」与「直写文案」。
    地图触发器/NPC 对白两种写法并存：
      键式   world.zhangFei.before / story.ch1.enter  （含点、无中文、无空格）
      直写式 （汉帝坐于御座，神色忧戚。）            （含中文/标点/空格）
    只有键式才应参与 D4 文本键闭合；直写式是成句文案，不是键。"""
    if not s or not isinstance(s, str):
        return False
    if any('\u4e00' <= ch <= '\u9fff' for ch in s):   # 含汉字
        return False
    if any(ch.isspace() for ch in s):                 # 含空白
        return False
    if any(ch in s for ch in '，。！？；：、（）「」『』…—·《》【】'):
        return False
    return True


def collect_map_dialog_keys():
    """CL-92：data/maps/*.json 触发器 before/after 是文本表动态引用。
    计入 D4 引用集（消除 json 数据引用键的孤儿误报；同时真孤儿可检出）。
    CL-221：仅「键式」条目计入；直写中文文案不是键（见 looks_like_text_key）。"""
    keys = set()
    md = os.path.join(ROOT, 'data', 'maps')
    if not os.path.isdir(md):
        return keys
    for f in sorted(os.listdir(md)):
        if not f.endswith('.json'):
            continue
        try:
            m = json.load(open(os.path.join(md, f), encoding='utf-8'))
        except Exception as ex:
            warn('%s 解析失败：%s' % (f, ex))
            continue
        for t in (m.get('triggers') or []):
            for field in ('before', 'after'):
                for k in (t.get(field) or []):
                    if isinstance(k, str) and k and not k.startswith('//') and looks_like_text_key(k):
                        keys.add(k)
            ri = t.get('runIn') or {}
            for field in ('before', 'afterYes', 'afterNo'):
                for k in (ri.get(field) or []):
                    if isinstance(k, str) and k and not k.startswith('//') and looks_like_text_key(k):
                        keys.add(k)
    return keys

def collect_engine_default_keys():
    """CL-92：引擎默认值引用的文本键（非 T(字面量)、非 maps 数据）——
    BattleInfo.StoryDefeatTextKey 默认 story.defeatRetreat（CL-69 剧情战撤退）。
    这些键随类型默认值引用，静态扫描不可见，计入引用集消除孤儿误报。"""
    return {'story.defeatRetreat'}

def load_langs():
    langs = {}
    if not os.path.isdir(TEXT_DIR):
        return langs
    for f in sorted(os.listdir(TEXT_DIR)):
        if f.endswith('.json'):
            langs[f] = json.load(open(os.path.join(TEXT_DIR, f), encoding='utf-8'))
    return langs


def run_pathlint():
    """D7：路径引用静态检查（外置 tools/pathlint.py，CL-58）。
    失败返回 (ok, output) 由调用方登记。"""
    ws_root = os.path.dirname(ROOT)                             # rotk-myriad/ → 工作区根
    pl = os.path.join(ws_root, 'tools', 'pathlint.py')
    if not os.path.isfile(pl):
        return False, 'D7 pathlint 缺失：%s' % pl
    import subprocess
    r = subprocess.run([sys.executable, pl, '--root', ws_root],
                       capture_output=True, text=True, encoding='utf-8')
    head = chr(10).join(l for l in r.stdout.splitlines() if l.strip())[:1500]
    return r.returncode == 0, head


def main():
    # D7 路径引用活路（先于文档检查跑：结构类断裂 FAIL 时其余项仍照常评估）
    ok, out = run_pathlint()
    if not ok:
        fail('D7 路径引用断裂（详见下）:' + chr(10) + out)

    # D1 文档骨架
    for name in ('游戏总纲.md', '文档地图.md', '06-变更日志.md'):
        p = os.path.join(DOCS, name)
        if not os.path.isfile(p):
            fail('D1 缺失文档：docs/%s' % name)
        elif os.path.getsize(p) == 0:
            fail('D1 空文档：docs/%s' % name)

    # D2 变更日志非空且有日期条目
    chlog = os.path.join(DOCS, '06-变更日志.md')
    if os.path.isfile(chlog):
        body = open(chlog, encoding='utf-8').read()
        if not re.search(r'\d{4}-\d{2}-\d{2}', body):
            fail('D2 变更日志无日期条目')
        latest = re.findall(r'(\d{4}-\d{2}-\d{2})', body)
        if latest and max(latest) < '2026-11-01':
            warn('D2 变更日志最近条目较早：%s' % max(latest))

    # D3 总纲里程碑表
    zong = os.path.join(DOCS, '游戏总纲.md')
    if os.path.isfile(zong):
        body = open(zong, encoding='utf-8').read()
        if '里程碑' not in body:
            fail('D3 总纲缺里程碑表')
        elif not re.search(r'\|\s*[^|]*里程碑|\|\s*A\b', body):
            warn('D3 里程碑表未检出表格行')

    # D4 文本键闭合
    langs = load_langs()
    if not langs:
        fail('D4 无语言文本表：data/text/*.json')
    else:
        lits, prefixes = collect_refs()
        lits |= collect_npc_label_keys()          # CL-24：NPC 外观清单 labelKey 计入引用集
        lits |= collect_map_dialog_keys()         # CL-92：地图触发器 before/after 对话键计入引用集
        lits |= collect_engine_default_keys()      # CL-92：引擎默认值文本键（StoryDefeatTextKey）计入引用集
        for lf, table in langs.items():
            defined = {k for k in table if not k.startswith('//')}
            for k in sorted(lits):
                if k not in defined:
                    fail('D4 [%s] 引用未定义键：%s' % (lf, k))
            for p in sorted(prefixes):
                if not any(k.startswith(p) for k in defined):
                    fail('D4 [%s] 插值键族无定义：%s*' % (lf, p))
            referenced = lits | prefixes
            for k in sorted(defined):
                if k not in referenced and not any(k.startswith(p) for p in prefixes):
                    warn('孤儿键 [%s]：%s' % (lf, k))

        # D5 i18n 对称
        if len(langs) > 1:
            base_name, base = next(iter(langs.items()))
            base_keys = {k for k in base if not k.startswith('//')}
            for lf, table in langs.items():
                keys = {k for k in table if not k.startswith('//')}
                if keys != base_keys:
                    fail('D5 i18n 键集不对称：%s vs %s（缺 %s / 多 %s）' % (
                        lf, base_name,
                        sorted(base_keys - keys)[:5], sorted(keys - base_keys)[:5]))

        # D6 占位符元数一致（CL-19：模板占位符同参格式化后比对）
        base_name, base_table = next(iter(langs.items()))
        for key, n in collect_calls():
            v = base_table.get(key)
            if v is None:
                continue                          # 未定义由 D4 拦
            idx, contiguous = placeholders(v)
            if not contiguous:
                fail('D6 占位符索引不连续：%s -> %s' % (key, v))
                continue
            if n != len(idx):
                fail('D6 占位符元数不符：%s 需 %d 实参 %d（值=%s）' % (key, len(idx), n, v))
        # 键数登记（CL-19：随批次在变更日志登记增量）
        for lf, table in langs.items():
            n_keys = len({k for k in table if not k.startswith('//')})
            print('[INFO] %s 键数 = %d' % (lf, n_keys))

    print('=== doc gate：%s ===' % date.today().isoformat())
    for w in warns:
        print('[WARN] %s' % w)
    for f in fails:
        print('[FAIL] %s' % f)
    if fails:
        print('DOC_GATE_FAILED (%d)' % len(fails))
        return 1
    print('DOC_GATE_OK')
    return 0


if __name__ == '__main__':
    sys.exit(main())