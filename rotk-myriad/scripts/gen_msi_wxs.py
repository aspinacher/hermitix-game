#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成 WiX .wxs（发版链 MSI 打包；由 scripts/build_msi.sh 调用，配合 `wix build -arch <platform>`）。

设计纪律：
- 反硬编码：产品名/版本取自 project.godot（config/name + config/version，唯一事实源）；
  厂商/安装目录名/升级码等 MSI 元数据取自 data/release.json；本脚本不内置任何业务数据。
- 确定性：文件清单排序 + 组件 Id 由相对路径 uuid5 哈希派生——同版本重构建产物一致，
  不同版本间「组件↔文件」映射稳定（升级语义正确）。
- 缺必填配置显式失败，不兜底默认值。

用法：
  python gen_msi_wxs.py --staged <导出暂存根目录> --exe <导出的 exe 路径>
      [--version <x.y.z>] [--project-godot <path>] [--config <release.json>] [--out <wxs>]
  产出 .wxs 供 `wix build -arch <platform> installer.wxs -o <msi>` 使用。
"""
import argparse
import json
import os
import re
import sys
import uuid

WIX_NS = "http://wixtoolset.org/schemas/v4/wxs"


def die(msg):
    sys.stderr.write("ERR " + msg + "\n")
    sys.exit(1)


def read_godot(path):
    if not os.path.isfile(path):
        die("project.godot 不存在: " + path)
    s = open(path, encoding="utf-8", newline="").read()
    name = re.search(r'^config/name="([^"]*)"', s, re.M)
    ver = re.search(r'^config/version="([^"]*)"', s, re.M)
    if not name:
        die("project.godot 缺 config/name")
    if not ver:
        die("project.godot 缺 config/version（发版链唯一事实源）")
    return name.group(1), ver.group(1)


def read_release_cfg(path):
    if not os.path.isfile(path):
        die("发版配置不存在: " + path)
    try:
        cfg = json.load(open(path, encoding="utf-8"))
    except json.JSONDecodeError as e:
        die("release 配置 JSON 解析失败: %s" % e)
    msi = cfg.get("msi", {})
    for k in ("manufacturer", "installDirName"):
        if not cfg.get(k):
            die("release 配置缺必填键: " + k)
    code = msi.get("upgradeCode", "") or ""
    if not re.fullmatch(
        r"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", code
    ):
        die("release 配置 msi.upgradeCode 非法 GUID: " + repr(code))
    if not msi.get("platform"):
        die("release 配置缺 msi.platform")
    return cfg


# XML 实体（拼接构造，避免源码中字面量被外部处理误剥）
_AMP = "&" + "amp;"
_LT = "&" + "lt;"
_GT = "&" + "gt;"
_QUOT = "&" + "quot;"


def xml_esc(s):
    # XML 属性转义：先处理 & 本身（避免二次转义）
    return (
        s.replace("&", _AMP).replace("<", _LT).replace(">", _GT).replace('"', _QUOT)
    )


def comp_id(rel):
    return "C_" + uuid.uuid5(uuid.NAMESPACE_URL, "rotk-myriad-msi:" + rel).hex[:12]


def dir_id(rel):
    return "D_" + uuid.uuid5(uuid.NAMESPACE_URL, "rotk-myriad-dir:" + rel).hex[:12]


def build_tree(files):
    """rel 路径列表（/ 分隔）→ 嵌套目录树。约定键 '__files__' 存文件。"""
    tree = {}
    for f in files:
        node = tree
        for seg in f.split("/")[:-1]:
            node = node.setdefault(seg, {})
        node.setdefault("__files__", []).append(f)
    return tree


def render(node, rel_prefix, depth, staged, out, refs):
    pad = "  " * (depth + 3)  # Wix > Package > StandardDirectory > Directory 嵌套深度
    for f in sorted(node.get("__files__", [])):
        src = os.path.join(staged, f.replace("/", os.sep))
        cid = comp_id(f)
        out.append('%s<Component Id="%s">' % (pad, cid))
        out.append('%s  <File Source="%s" />' % (pad, xml_esc(src)))
        out.append("%s</Component>" % pad)
        refs.append(cid)
    for d in sorted(k for k in node if k != "__files__"):
        rel = d if not rel_prefix else rel_prefix + "/" + d
        out.append('%s<Directory Id="%s" Name="%s">' % (pad, dir_id(rel), xml_esc(d)))
        render(node[d], rel, depth + 1, staged, out, refs)
        out.append("%s</Directory>" % pad)


def main():
    ap = argparse.ArgumentParser(description="生成 WiX .wxs（rotk-myriad 发版链）")
    ap.add_argument("--staged", required=True, help="导出暂存根目录（含 exe 与 data_* 目录）")
    ap.add_argument("--exe", required=True, help="导出的 exe 路径（必须位于 --staged 内）")
    ap.add_argument("--version", default=None, help="版本号 x.y.z（缺省读 project.godot）")
    ap.add_argument("--project-godot", default=None, help="缺省 <脚本上级目录>/project.godot")
    ap.add_argument("--config", default=None, help="缺省 <脚本上级目录>/data/release.json")
    ap.add_argument("--out", required=True, help="输出 .wxs 路径")
    a = ap.parse_args()

    proj = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    godot = a.project_godot or os.path.join(proj, "project.godot")
    cfgp = a.config or os.path.join(proj, "data", "release.json")

    product_name, godot_ver = read_godot(godot)
    ver = a.version or godot_ver
    if not re.fullmatch(r"\d+\.\d+\.\d+", ver):
        die("版本号须为 x.y.z 三段: " + repr(ver))
    ver4 = ver + ".0"  # MSI ProductVersion 规范化为四段
    cfg = read_release_cfg(cfgp)
    msi = cfg["msi"]

    staged = os.path.abspath(a.staged)
    exe = os.path.abspath(a.exe)
    if not (exe == staged or exe.startswith(staged + os.sep)):
        die("--exe 必须位于 --staged 目录内: " + exe)
    if not os.path.isfile(exe):
        die("exe 不存在: " + exe)

    files = []
    for root, dirs, fs in os.walk(staged):
        dirs.sort()
        for f in sorted(fs):
            p = os.path.join(root, f)
            rel = os.path.relpath(p, staged).replace(os.sep, "/")
            files.append(rel)
    files.sort()
    if not files:
        die("暂存目录无文件: " + staged)
    if os.path.relpath(exe, staged).replace(os.sep, "/") not in files:
        die("暂存枚举未含 exe（不应发生）")

    out = []
    refs = []
    render(build_tree(files), "", 0, staged, out, refs)

    lines = [
        '<?xml version="1.0" encoding="utf-8"?>',
        '<Wix xmlns="%s">' % WIX_NS,
        '  <Package Name="%s" Manufacturer="%s" Version="%s" UpgradeCode="%s" Language="%s">'
        % (
            xml_esc(product_name),
            xml_esc(cfg["manufacturer"]),
            ver4,
            msi["upgradeCode"],
            msi.get("language", 2052),
        ),
        "    <MajorUpgrade DowngradeErrorMessage=\"%s\" />"
        % xml_esc(msi.get("downgradeErrorMessage", "A newer version is already installed.")),
        # 自包含：cab 内嵌 MSI（WiX 4 默认外置 cab，发布的 MSI 必须单文件可装）
        '    <MediaTemplate EmbedCab="yes" />',
        '    <StandardDirectory Id="ProgramFiles6432Folder">',
        '      <Directory Id="INSTALLFOLDER" Name="%s">' % xml_esc(cfg["installDirName"]),
    ]
    lines.extend(out)
    lines.append("      </Directory>")
    lines.append("    </StandardDirectory>")
    lines.append(
        '    <Feature Id="Main" Title="%s %s" Level="1">' % (xml_esc(product_name), ver)
    )
    for cid in refs:
        lines.append('      <ComponentRef Id="%s" />' % cid)
    lines.append("    </Feature>")
    lines.append("  </Package>")
    lines.append("</Wix>")
    lines.append("")

    with open(a.out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines))
    sys.stderr.write(
        "OK wxs=%s files=%d components=%d version=%s\n" % (a.out, len(files), len(refs), ver4)
    )


if __name__ == "__main__":
    main()