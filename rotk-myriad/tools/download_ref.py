# -*- coding: utf-8 -*-
"""用 urllib 下载 champyen 参考项目关键文件（避开 raw.githubusercontent 被重置）
并验证简体版 vs 繁体版字库排列差异
"""
import os, urllib.request, base64, json

REF = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "reference"))
os.makedirs(REF, exist_ok=True)

# 从 tree 结果里已知的 blob sha
FILES = {
    "char_list.txt": "2239afb32f9ec4e7dd90a80764fc5f49ba32e15c",
    "large_char_list.txt": "38ab5455d745313d19fce6d12f0d3eb3a06c4e4f",
    "msg_dump.c": "1590b38a27547bfbb0201bacfb3f83cf6b667230",
    "name_dump.c": "5e58d7de9543dbfeab8b7d3dc5edee7e3d04b32b",
    "rom_patch.c": "6ed10408fa8fab7ade01559226a5980c30b928d6",
    "README.md": "7e393bea553df787096f07f5d1da83503272b77f",
    "replace.txt": "e865f50d933853bf98f0d6782cc913a370326edd",
    "font16.bin": "e7a5d4d4447fa781d08e79faed2082ab90c9d20f",
}

def fetch_blob(repo, sha, dest):
    url = f"https://api.github.com/repos/{repo}/git/blobs/{sha}"
    req = urllib.request.Request(url, headers={"User-Agent": "rotk-extract"})
    with urllib.request.urlopen(req, timeout=30) as r:
        j = json.loads(r.read().decode("utf-8"))
    raw = base64.b64decode(j["content"])
    open(dest, "wb").write(raw)
    return len(raw)

for name, sha in FILES.items():
    dest = os.path.join(REF, name)
    try:
        n = fetch_blob("champyen/sango2_tc_patch", sha, dest)
        print(f"OK {name}: {n} bytes")
    except Exception as e:
        print(f"FAIL {name}: {e}")

print("\n=== char_list.txt 首 20 行 ===")
p = os.path.join(REF, "char_list.txt")
if os.path.exists(p):
    for line in open(p, encoding="utf-8").read().splitlines()[:20]:
        print(line)
