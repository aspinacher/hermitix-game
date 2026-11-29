#!/usr/bin/env bash
# 开发命令临时目录防护（禁用 C 盘临时目录）
# 用法 A（子命令模式）：tools/dev_env.sh <任意命令...>   → 以 D 盘 TEMP 运行该命令
# 用法 B（source 模式）：source tools/dev_env.sh          → 当前 shell 导出 D 盘 TEMP
#
# 原理：把 TEMP/TMP/TMPDIR 全部指向工作区内 D 盘临时区（.tmp/，已被 .gitignore 排除），
# 使 dotnet/msbuild/Godot mono 等工具链的内部临时文件全部落在 D 盘，
# 且 C 盘临时目录不可访问时依然可正常运行（回退链见 ensure_tmpdir）。

# --- 解析工作区根（脚本位于 <root>/tools/ 下）---
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
TMPD="$ROOT/.tmp"

ensure_tmpdir() {
    # 首选工作区 .tmp；不可写则回退到同盘 alternate；最后回退到当前目录 .tmp
    if mkdir -p "$TMPD" 2>/dev/null && [ -w "$TMPD" ]; then
        echo "$TMPD"; return 0
    fi
    local alt="${TMPD}-fallback-$$"
    if mkdir -p "$alt" 2>/dev/null && [ -w "$alt" ]; then
        echo "$alt"; return 0
    fi
    local cur="$PWD/.devtmp"
    mkdir -p "$cur" 2>/dev/null && [ -w "$cur" ] && { echo "$cur"; return 0; }
    return 1
}

if ! RESOLVED="$(ensure_tmpdir)"; then
    echo "[dev_env] 无法创建任何可写临时目录，拒绝继续（避免回落 C 盘 TEMP）" >&2
    exit 2
fi

# --- Windows 风格路径（供 .NET/Godot 等 Win 程序读取）---
WIN_TMP="$(cygpath -w "$RESOLVED" 2>/dev/null || echo "$RESOLVED")"

export TMPDIR="$RESOLVED"          # POSIX 工具
export TEMP="$WIN_TMP"             # Windows CRT / MSBuild
export TMP="$WIN_TMP"              # Windows 通用
export GODOT_DISABLE_CRASH_HANDLER=1  # 崩溃转储不写系统临时目录

if [ "${1-}" = "" ]; then
    # source 模式
    echo "[dev_env] TEMP/TMP/TMPDIR -> $RESOLVED"
    return 0 2>/dev/null || exit 0
fi

# --- 子命令模式：以重定向后的 TEMP 执行 ---
"$@"
