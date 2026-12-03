#!/usr/bin/env bash
# =============================================================================
# MSI 打包（发版链第二步）：gen_msi_wxs.py 枚举暂存目录生成 WiX .wxs
#                           → wix build 产出 .msi。
#
# 用法：build_msi.sh --staged <dir> --exe <abs exe> --out <msi>
#                     [--version <x.y.z>] [--wxs-out <wxs>] [--config <release.json>]
#
# 纪律：反硬编码——产品名/版本取自 project.godot；厂商/升级码/平台取自 data/release.json；
#       本脚本不内置任何业务数据。架构（-arch）由 release.json msi.platform 决定。
# =============================================================================
set -euo pipefail

PROJ="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PY="$(command -v python || command -v python3)"

STAGED=""; EXE=""; OUT=""; VER=""; CFG="$PROJ/data/release.json"; WXS_OUT=""
while [ $# -gt 0 ]; do
  case "$1" in
    --staged)  STAGED="$2"; shift 2 ;;
    --exe)     EXE="$2"; shift 2 ;;
    --out)     OUT="$2"; shift 2 ;;
    --version) VER="$2"; shift 2 ;;
    --wxs-out) WXS_OUT="$2"; shift 2 ;;
    --config)  CFG="$2"; shift 2 ;;
    *) echo "[msi][ERR] 未知参数: $1" >&2; exit 1 ;;
  esac
done
[ -n "$STAGED" ] && [ -n "$EXE" ] && [ -n "$OUT" ] || {
  echo "用法: build_msi.sh --staged <dir> --exe <abs exe> --out <msi> [--version <x.y.z>] [--wxs-out <wxs>] [--config <json>]" >&2
  exit 1
}
[ -n "$PY" ] || { echo "[msi][ERR] 缺少 python" >&2; exit 1; }
command -v wix >/dev/null 2>&1 || { echo "[msi][ERR] 缺少 wix 工具（dotnet tool install --global wix）" >&2; exit 1; }
[ -f "$CFG" ] || { echo "[msi][ERR] 发版配置不存在: $CFG" >&2; exit 1; }
[ -d "$STAGED" ] || { echo "[msi][ERR] 暂存目录不存在: $STAGED" >&2; exit 1; }
[ -f "$EXE" ] || { echo "[msi][ERR] exe 不存在: $EXE" >&2; exit 1; }

PLAT="$("$PY" -c 'import json,sys;print(json.load(open(sys.argv[1],encoding="utf-8"))["msi"]["platform"])' "$CFG")"
[ -n "$PLAT" ] || { echo "[msi][ERR] release.json 未给出 msi.platform" >&2; exit 1; }
[ -n "$WXS_OUT" ] || WXS_OUT="$(dirname "$OUT")/installer.wxs"

ARGS=(--staged "$STAGED" --exe "$EXE" --config "$CFG" --out "$WXS_OUT")
[ -n "$VER" ] && ARGS+=(--version "$VER")
"$PY" "$PROJ/scripts/gen_msi_wxs.py" "${ARGS[@]}"

wix build -arch "$PLAT" "$WXS_OUT" -o "$OUT"
[ -s "$OUT" ] || { echo "[msi][ERR] MSI 未生成: $OUT" >&2; exit 1; }
echo "[msi] OK $OUT ($(du -h "$OUT" | cut -f1))  wxs=$WXS_OUT"