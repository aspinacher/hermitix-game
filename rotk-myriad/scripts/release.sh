#!/usr/bin/env bash
# =============================================================================
# 一键发版链 · rotk-myriad
#   门禁四绿 → BUMP 版本 → 导出 → 导出冒烟 --smoke → 便携源固化 → MSI 打包
#   → 便携整包（取固化源）→ 提交推送 → gitee Release 上传双制品
#   → 只保留最新版（删旧 Release + 旧 tag）。
#
# 用法：release.sh <none|patch|minor|major> [--dry-run]
#   BUMP=none           当前 project.godot 版本直接发（首版 0.1.0 用）
#   BUMP=patch|minor|major  按 semver 三段升号后发
#   --dry-run           本地全链（门禁/导出/冒烟/MSI）验证后停止；
#                       不提交、不推送、不创建 Release
#
# 环境（缺必填显式失败，不兜底默认）：
#   GODOT_BIN     Godot mono console 可执行绝对路径（PATH 中无 godot 时必需）
#   SEVENZIP_BIN  7z.exe 可执行路径（便携整包打包；Gitee 附件单文件限 100MB，
#                 exe 105MB 不可直传，故 7z 整包上传）
#   GITEE_TOKEN   gitee 个人访问令牌（Release 创建/上传/删除必需；--dry-run 除外；
#                亦兼容 GITEE_ACCESS_TOKEN）
#
# 纪律：
# - 反硬编码：版本=project.godot config/version 唯一事实源；产品名=config/name；
#   厂商/升级码/平台=data/release.json；gitee owner/repo 从 git remote 解析。
# - 引擎参数一律在 `--` 前，用户参数在 `--` 后。
# - 只有门禁四绿 + 导出冒烟 SMOKE_OK 才进入提交/发布段；失败自动回滚版本改动。
# - 预发布产物（.workbuddy/release/）不入库，随 Release 上传后本地留存备查。
# =============================================================================
set -euo pipefail

ROOT="$(git rev-parse --show-toplevel)"
PROJ="$ROOT/rotk-myriad"
GODOT_CFG="$PROJ/project.godot"
REL_CFG="$PROJ/data/release.json"
EXPORT_CFG="$PROJ/export_presets.cfg"
SLN="$PROJ/RotkMyriad.sln"
STAGE="$ROOT/.workbuddy/release"
LOGS="$ROOT/.workbuddy/release-logs"
PORTABLE_SRC="$ROOT/.workbuddy/release-portable-src"  # 便携整包源固化区（兜底暂存区异常）

log() { echo "[release] $*"; }
die() { echo "[release][ERR] $*" >&2; exit 1; }

# ---- 回滚保护：版本写入后、提交前失败 → 还原 project.godot --------------------
BUMPED=0
COMMITTED=0
rollback() {
  rc=$?
  if [ $rc -ne 0 ]; then
    log "发版链失败 rc=$rc"
    if [ "$BUMPED" = "1" ] && [ "$COMMITTED" = "0" ]; then
      git -C "$ROOT" checkout -- "$GODOT_CFG" 2>/dev/null || true
      log "已回滚 project.godot 版本改动"
    fi
  fi
}
trap rollback EXIT

# ---- 参数 --------------------------------------------------------------------
BUMP=""; DRY=0
for a in "$@"; do
  case "$a" in
    none|patch|minor|major) BUMP="$a" ;;
    --dry-run) DRY=1 ;;
    *) die "未知参数: $a（用法: release.sh <none|patch|minor|major> [--dry-run]）" ;;
  esac
done
[ -n "$BUMP" ] || die "缺少 BUMP 参数（none|patch|minor|major）"

# ---- 工具链检查（缺必填显式失败）----------------------------------------------
if [ -n "${GODOT_BIN:-}" ]; then GODOT="$GODOT_BIN"
elif command -v godot >/dev/null 2>&1; then GODOT="godot"
else die "GODOT_BIN 未设置且 PATH 中无 godot（需 Godot mono console 可执行）"; fi
"$GODOT" --version >/dev/null 2>&1 || die "GODOT 不可执行: $GODOT"
if [ -n "${SEVENZIP_BIN:-}" ]; then SEVENZIP="$SEVENZIP_BIN"
elif command -v 7z >/dev/null 2>&1; then SEVENZIP="7z"
else die "SEVENZIP_BIN 未设置且 PATH 中无 7z（便携整包打包必需）"; fi
"$SEVENZIP" i >/dev/null 2>&1 || die "SEVENZIP 不可执行: $SEVENZIP"
PY="$(command -v python || command -v python3 || true)"
for t in dotnet curl git wix; do
  command -v "$t" >/dev/null 2>&1 || die "缺少工具: $t"
done
[ -n "$PY" ] || die "缺少 python"
TOKEN="${GITEE_TOKEN:-${GITEE_ACCESS_TOKEN:-}}"
if [ "$DRY" = "0" ] && [ -z "$TOKEN" ]; then
  die "GITEE_TOKEN 未设置（gitee 个人访问令牌；--dry-run 可免）"
fi
[ -f "$REL_CFG" ] || die "发版配置不存在: $REL_CFG"
[ -f "$EXPORT_CFG" ] || die "导出预设不存在: $EXPORT_CFG"

# ---- 工作区清洁检查：tracked 仅允许 project.godot（版本行）待发 ----------------
DIRTY="$(git -C "$ROOT" status --porcelain --untracked-files=no | grep -v 'project\.godot' || true)"
[ -z "$DIRTY" ] || die "存在未提交的 tracked 改动，先提交后再发版:
$DIRTY"

# ---- 版本 ---------------------------------------------------------------------
CUR="$(grep -m1 '^config/version=' "$GODOT_CFG" | sed 's/^config\/version="\(.*\)"$/\1/')"
[ -n "$CUR" ] || die "project.godot 缺 config/version 行（发版链唯一事实源）"
echo "$CUR" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || die "当前版本号非 x.y.z: $CUR"
NEW="$CUR"
case "$BUMP" in
  patch) NEW="$("$PY" -c 'import sys;v=sys.argv[1].split(".");print("%s.%s.%d"%(v[0],v[1],int(v[2])+1))' "$CUR")" ;;
  minor) NEW="$("$PY" -c 'import sys;v=sys.argv[1].split(".");print("%s.%d.0"%(v[0],int(v[1])+1))' "$CUR")" ;;
  major) NEW="$("$PY" -c 'import sys;v=sys.argv[1].split(".");print("%d.0.0"%(int(v[0])+1))' "$CUR")" ;;
esac
log "版本: $CUR → $NEW（BUMP=$BUMP）"
EXE_NAME="rotk-myriad-${NEW}-win64.exe"
MSI_NAME="rotk-myriad-${NEW}-win64.msi"
PORTABLE_NAME="rotk-myriad-${NEW}-win64.7z"
TAG="v${NEW}"

# ---- 元数据（外部事实源）------------------------------------------------------
PRODUCT_NAME="$(grep -m1 '^config/name=' "$GODOT_CFG" | sed 's/^config\/name="\(.*\)"$/\1/')"
PRODUCT_DESC="$("$PY" -c 'import json,sys;print(json.load(open(sys.argv[1],encoding="utf-8"))["productDescription"])' "$REL_CFG")"
UPGRADE_CODE="$("$PY" -c 'import json,sys;print(json.load(open(sys.argv[1],encoding="utf-8"))["msi"]["upgradeCode"])' "$REL_CFG")"
[ -n "$PRODUCT_NAME" ] || die "project.godot 缺 config/name"
[ -n "$PRODUCT_DESC" ] || die "release.json 缺 productDescription"
CHANGELOG_TOP="$(grep -m1 '^## ' "$PROJ/docs/06-变更日志.md" 2>/dev/null || true)"

# ---- 门禁四绿 ------------------------------------------------------------------
mkdir -p "$LOGS"
log "门禁 1/4 build"
( cd "$PROJ" && dotnet build RotkMyriad.csproj -v q ) >"$LOGS/build.log" 2>&1 || { tail -20 "$LOGS/build.log"; die "build 失败"; }
log "门禁 2/4 import"
"$GODOT" --headless --editor --path "$PROJ" --quit >"$LOGS/import.log" 2>&1 || { tail -20 "$LOGS/import.log"; die "import 失败"; }
log "门禁 3/4 selftest"
"$GODOT" --headless --path "$PROJ" -- --selftest >"$LOGS/selftest.log" 2>&1 || { tail -20 "$LOGS/selftest.log"; die "selftest 进程失败"; }
SELFTEST_LINE="$(grep -m1 'SELFTEST PASS=' "$LOGS/selftest.log" || true)"
echo "$SELFTEST_LINE" | grep -q 'FAIL=0' || die "selftest 非全绿: ${SELFTEST_LINE:-无汇总行}"
log "selftest $SELFTEST_LINE"
log "门禁 4/4 doc gate"
( cd "$PROJ" && "$PY" tools/doc_consistency_check.py ) >"$LOGS/docgate.log" 2>&1 || { tail -20 "$LOGS/docgate.log"; die "doc gate 失败"; }
grep -q 'DOC_GATE_OK' "$LOGS/docgate.log" || die "doc gate 未 OK"
log "门禁四绿（build/import/selftest/doc gate）"

# ---- BUMP 版本（失败可回滚）-----------------------------------------------------
if [ "$NEW" != "$CUR" ]; then
  "$PY" - "$GODOT_CFG" "$NEW" <<'PYEOF'
import re, sys
p, v = sys.argv[1], sys.argv[2]
s = open(p, encoding="utf-8", newline="").read()
if not re.search(r'^config/version="[^"]*"', s, re.M):
    sys.exit("ERR project.godot 无 config/version 行")
s = re.sub(r'^config/version="[^"]*"', 'config/version="%s"' % v, s, count=1, flags=re.M)
open(p, "w", encoding="utf-8", newline="").write(s)
PYEOF
  BUMPED=1
  log "已写入 project.godot config/version=$NEW"
fi

# ---- 导出 ----------------------------------------------------------------------
rm -rf "$STAGE"
mkdir -p "$STAGE"
PRESET="$(grep -m1 '^name=' "$EXPORT_CFG" | sed 's/^name="\(.*\)"$/\1/')"
[ -n "$PRESET" ] || die "export_presets.cfg 未解析出预设名"
log "导出（$PRESET）→ $STAGE/$EXE_NAME"
"$GODOT" --headless --path "$PROJ" --export-release "$PRESET" "$STAGE/$EXE_NAME" >"$LOGS/export.log" 2>&1 || { tail -30 "$LOGS/export.log"; die "导出失败"; }
[ -f "$STAGE/$EXE_NAME" ] || die "导出 exe 不存在: $STAGE/$EXE_NAME"
DATA_DIR="$(ls -d "$STAGE"/data_* 2>/dev/null | head -1 || true)"
[ -n "$DATA_DIR" ] && [ -d "$DATA_DIR" ] || die "未发现 data_* 运行时目录"
log "导出完成（exe=$(du -h "$STAGE/$EXE_NAME" | cut -f1)，数据目录 $(basename "$DATA_DIR")）"

# ---- 便携源固化（暂存区曾观测到 exe 在 wix 构建窗口被外部因素删除；固化区兜底）---
rm -rf "$PORTABLE_SRC"; mkdir -p "$PORTABLE_SRC"
PCK_FILE="$(ls "$STAGE"/"${EXE_NAME%.exe}.pck" 2>/dev/null | head -1 || true)"
[ -n "$PCK_FILE" ] && [ -f "$PCK_FILE" ] || die "未发现导出的 .pck 文件"
cp -p "$STAGE/$EXE_NAME" "$PORTABLE_SRC/$EXE_NAME"
cp -p "$PCK_FILE" "$PORTABLE_SRC/"
for d in "$STAGE"/data_*; do
  [ -d "$d" ] && cp -r "$d" "$PORTABLE_SRC/"
done
[ -f "$PORTABLE_SRC/$EXE_NAME" ] || die "便携源固化失败（缺 exe）"
[ -n "$(ls -d "$PORTABLE_SRC"/data_* 2>/dev/null | head -1)" ] || die "便携源固化失败（缺 data_* 目录）"
log "便携源已固化 → $PORTABLE_SRC"

# ---- 导出冒烟（CL-53：编辑器门禁不覆盖导出通道，必须对产物跑 --smoke）------------
log "导出冒烟 --smoke"
"$STAGE/$EXE_NAME" --headless -- --smoke >"$LOGS/smoke.log" 2>&1 || { cat "$LOGS/smoke.log"; die "smoke 进程失败"; }
grep -q 'SMOKE_OK' "$LOGS/smoke.log" || { cat "$LOGS/smoke.log"; die "smoke 未 OK"; }
SMOKE_LINE="$(grep -m1 'SMOKE_SUMMARY' "$LOGS/smoke.log" || true)"
log "冒烟通过：$SMOKE_LINE"

# ---- MSI 打包 -------------------------------------------------------------------
log "MSI 打包 → $MSI_NAME"
bash "$PROJ/scripts/build_msi.sh" --staged "$STAGE" --exe "$STAGE/$EXE_NAME" \
  --out "$STAGE/$MSI_NAME" --version "$NEW" --wxs-out "$LOGS/installer.wxs" \
  >"$LOGS/msi.log" 2>&1 || { tail -30 "$LOGS/msi.log"; die "MSI 打包失败"; }
[ -f "$STAGE/$MSI_NAME" ] || die "MSI 不存在"
log "MSI 完成（$(du -h "$STAGE/$MSI_NAME" | cut -f1)）"

# ---- 便携整包（7z：Gitee 附件单文件 100MB 硬限，exe ~105MB 不可直传）--------------
# MSI 已建（安装布局=暂存根布局）；此处把 exe+pck+数据目录收进单层文件夹再整包，
# 用户解压即得完整可运行目录。源取 PORTABLE_SRC 固化区（非暂存区）：实跑曾观测到
# 暂存 exe 在 wix 构建窗口内被外部因素删除一次（两次受控复现未再现），以固化兜底，
# 若异常复现则留痕（$LOGS/anomaly.txt）供后续定位。
log "打包便携整包 → $PORTABLE_NAME"
PKG_DIR="$STAGE/rotk-myriad-${NEW}-win64"
rm -rf "$PKG_DIR"; mkdir -p "$PKG_DIR"
if [ ! -f "$STAGE/$EXE_NAME" ] && [ -f "$PORTABLE_SRC/$EXE_NAME" ]; then
  log "[WARN] 暂存区 exe 已被删除（stash 兜底；详见 $LOGS/anomaly.txt）"
  echo "$(date '+%F %T') stage-exe-missing at 7z block; stash protected" >> "$LOGS/anomaly.txt"
fi
[ -f "$PORTABLE_SRC/$EXE_NAME" ] || { ls -la "$STAGE" "$PORTABLE_SRC" >&2; die "便携源缺 exe"; }
[ -f "$PORTABLE_SRC/${EXE_NAME%.exe}.pck" ] || { ls -la "$PORTABLE_SRC" >&2; die "便携源缺 pck"; }
cp -p "$PORTABLE_SRC/$EXE_NAME" "$PKG_DIR/"
cp -p "$PORTABLE_SRC/${EXE_NAME%.exe}.pck" "$PKG_DIR/"
for d in "$PORTABLE_SRC"/data_*; do
  [ -d "$d" ] && cp -r "$d" "$PKG_DIR/"
done
( cd "$STAGE" && "$SEVENZIP" a -t7z -mx=7 "$PORTABLE_NAME" "$(basename "$PKG_DIR")" ) \
  >"$LOGS/7z.log" 2>&1 || { tail -20 "$LOGS/7z.log"; die "7z 整包失败"; }
[ -f "$STAGE/$PORTABLE_NAME" ] || die "便携整包不存在"
log "便携整包完成（$(du -h "$STAGE/$PORTABLE_NAME" | cut -f1)）"

# ---- 本地链路终点（--dry-run）----------------------------------------------------
if [ "$DRY" = "1" ]; then
  log "--dry-run：本地全链完成（四门禁/导出/冒烟/固化/MSI/整包），未提交、未推送、未发 Release"
  ls -la "$STAGE"
  exit 0
fi

# ---- 提交推送（版本 + 发版链配置）-------------------------------------------------
log "提交版本与发版链配置"
git -C "$ROOT" add "$GODOT_CFG" >/dev/null
[ -f "$SLN" ] && git -C "$ROOT" add "$SLN" >/dev/null || true
git -C "$ROOT" add "$EXPORT_CFG" >/dev/null
if git -C "$ROOT" diff --cached --quiet; then
  log "版本/配置无变化，跳过提交"
else
  git -C "$ROOT" commit -m "chore(release): v${NEW} 发版链产物（version/exports/sln）" >/dev/null
  log "已提交 $(git -C "$ROOT" rev-parse --short HEAD)"
fi
COMMITTED=1
git -C "$ROOT" push gitee main >/dev/null 2>&1 || die "推送 gitee main 失败（凭据/网络？）"
log "已推送 gitee main（$(git -C "$ROOT" rev-parse --short HEAD)）"

# ---- gitee Release（API v5：access_token + curl + python 编解码 JSON）-----------
API="${GITEE_API:-https://gitee.com/api/v5}"
REMOTE_URL="$(git -C "$ROOT" remote get-url gitee)"
case "$REMOTE_URL" in
  https://gitee.com/*) O_R="${REMOTE_URL#https://gitee.com/}" ;;
  git@gitee.com:*)     O_R="${REMOTE_URL#git@gitee.com:}" ;;
  *) die "无法解析 gitee remote: $REMOTE_URL" ;;
esac
O_R="${O_R%.git}"
OWNER="${O_R%%/*}"
REPO="${O_R##*/}"
[ -n "$OWNER" ] && [ -n "$REPO" ] && [ "$OWNER" != "$O_R" ] || die "gitee remote 解析失败: $REMOTE_URL"

BODY="${PRODUCT_DESC}

版本 ${NEW} · 制品（Windows x64）：
- ${MSI_NAME}（安装包，升级码 ${UPGRADE_CODE}，安装后含开始菜单级程序）
- ${PORTABLE_NAME}（绿色便携整包：exe + pck + 数据目录，解压即玩；Gitee 附件限 100MB，exe 直传超限故 7z 整包）

数据链冒烟：${SMOKE_LINE}
${CHANGELOG_TOP:+最新变更：${CHANGELOG_TOP}}

详见 docs/06-变更日志.md"

log "创建 Release $TAG（$OWNER/$REPO）"
# JSON 请求体由 python 构造（本环境无 jq；python 为链上必带工具）
CREATE_BODY="$(TOKEN="$TOKEN" RTAG="$TAG" RNAME="$TAG" RBODY="$BODY" "$PY" -c '
import json, os
print(json.dumps({
    "access_token": os.environ["TOKEN"],
    "tag_name": os.environ["RTAG"],
    "name": os.environ["RNAME"],
    "body": os.environ["RBODY"],
    "target_commitish": "main",
    "prerelease": False,
}, ensure_ascii=False))')"
CREATE_RESP_FILE="$LOGS/release_create.json"
curl -fsS -X POST "$API/repos/$OWNER/$REPO/releases" \
  -H "Content-Type: application/json" \
  -d "$CREATE_BODY" -o "$CREATE_RESP_FILE" \
  || die "Release 创建失败（tag 是否已存在？网络？详见 $CREATE_RESP_FILE）"
RID="$("$PY" -c 'import json,sys
try:
    print(json.load(open(sys.argv[1],encoding="utf-8")).get("id") or "")
except Exception:
    print("")' "$CREATE_RESP_FILE")"
[ -n "$RID" ] || die "Release 创建响应无 id（详见 $CREATE_RESP_FILE）"

upload_asset() {
  local f="$1"
  log "上传制品 $(basename "$f")（$(du -h "$f" | cut -f1)）"
  # Gitee v5 附件端点=attach_files（非 GitHub 风格 assets）；access_token 作表单字段；
  # 单文件硬限 100MB（超限返回 400「文件大小已超出限制」）
  local sz
  sz="$(stat -c %s "$f" 2>/dev/null || stat -f %z "$f")"
  [ "$sz" -le 104857600 ] || die "制品超 Gitee 单文件 100MB 硬限（$sz 字节）: $f"
  # Gitee v5 附件端点=attach_files（非 GitHub 风格 assets）；access_token 作表单字段
  curl -fsS -X POST "$API/repos/$OWNER/$REPO/releases/$RID/attach_files" \
    -F "access_token=$TOKEN" -F "file=@$f" >/dev/null || die "制品上传失败: $f"
}
upload_asset "$STAGE/$MSI_NAME"
upload_asset "$STAGE/$PORTABLE_NAME"

# ---- 只保留最新版：删旧 Release + 旧 tag -----------------------------------------
log "清理旧 Release（只保留最新版）"
RELEASES_JSON="$LOGS/releases_list.json"
curl -fsS --get "$API/repos/$OWNER/$REPO/releases" \
  --data-urlencode "access_token=$TOKEN" \
  --data-urlencode "per_page=100" \
  -o "$RELEASES_JSON" 2>/dev/null || true
OLD_LIST="$("$PY" -c 'import json,sys
try:
    for r in json.load(open(sys.argv[1],encoding="utf-8")):
        print("%s\t%s" % (r.get("id"), r.get("tag_name")))
except Exception:
    pass' "$RELEASES_JSON" 2>/dev/null || true)"
if [ -n "$OLD_LIST" ]; then
  while IFS=$'\t' read -r rid rtag; do
    [ -n "$rid" ] || continue
    [ "$rid" = "$RID" ] && continue
    curl -fsS -X DELETE "$API/repos/$OWNER/$REPO/releases/$rid?access_token=$TOKEN" >/dev/null 2>&1 \
      && log "已删除旧 Release $rtag (id=$rid)" || log "旧 Release $rtag (id=$rid) 删除失败（忽略）"
    git -C "$ROOT" push gitee ":refs/tags/$rtag" >/dev/null 2>&1 \
      && log "已删除远程 tag $rtag" || true
    git -C "$ROOT" tag -d "$rtag" >/dev/null 2>&1 || true
  done <<<"$OLD_LIST"
fi

# ---- 汇总 -------------------------------------------------------------------------
log "完成 v${NEW}"
cat <<EOF
  Release: https://gitee.com/$OWNER/$REPO/releases/$TAG
  制品：  $MSI_NAME（安装包）/ $PORTABLE_NAME（便携整包）
  暂存：  $STAGE（日志 $LOGS）
  冒烟：  $SMOKE_LINE
  提交：  $(git -C "$ROOT" rev-parse --short HEAD)（已推送 gitee main）
EOF